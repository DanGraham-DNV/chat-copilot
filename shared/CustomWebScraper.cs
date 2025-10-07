// adapted from Microsoft.KernelMemory.DataFormats.WebPages.WebScraper

// using System;
// using System.Collections.Generic;
// using System.Diagnostics.CodeAnalysis;
// using System.Linq;

using System.Net;
//using System.Net.Http;
using System.Net.Mime;
//using System.Threading;
//using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.KernelMemory.DataFormats.WebPages;
using Microsoft.KernelMemory.Diagnostics;
//using Microsoft.KernelMemory.FileSystem.DevTools;
using Microsoft.KernelMemory.Pipeline;
using Polly;

//using HtmlAgilityPack;
//using Microsoft.KernelMemory.DataFormats.WebScraper;

namespace CopilotChat.Shared;

public sealed class CustomWebScraper : IWebScraper, IDisposable
{
    private readonly HttpClient _httpClient;
    private readonly ILogger _log;

    public CustomWebScraper(
        HttpClient? httpClient = null,
        ILoggerFactory? loggerFactory = null)
    {
        this._httpClient = httpClient ?? new HttpClient();
        this._httpClient.DefaultRequestHeaders.UserAgent.ParseAdd(Telemetry.HttpUserAgent);

        this._log = (loggerFactory ?? DefaultLogger.Factory).CreateLogger<CustomWebScraper>();
    }

    public async Task<WebScraperResult> GetContentAsync(string url, CancellationToken cancellationToken = default)
    {
        // // TODO: Add your custom parsing/cleaning logic here
        // // Sample code
        // Console.WriteLine($"Processing page {url} with {nameof(CustomWebScraper)}...");

        // using var httpClient = new HttpClient();
        // var html = await httpClient.GetStringAsync(url, cancellationToken);

        // // Your logic here
        // var content = new BinaryData("...content page here...");

        // // recommended: leave encoding out, include just the MIME/media type
        // var contentType = "text/html";

        // return Task.FromResult(new WebScraperResult
        // {
        //     Content = content,
        //     ContentType = contentType,
        //     Success = true,
        //     Error = string.Empty
        // });
        return await this.GetAsync(new Uri(url), cancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        this._httpClient.Dispose();
    }

    private async Task<WebScraperResult> GetAsync(Uri url, CancellationToken cancellationToken = default)
    {
        var scheme = url.Scheme.ToUpperInvariant();
        if (scheme is not "HTTP" and not "HTTPS")
        {
            return new WebScraperResult { Success = false, Error = $"Unknown URL protocol: {url.Scheme}" };
        }

        HttpResponseMessage? response = await RetryLogic()
            .ExecuteAsync(async _ => await this._httpClient.GetAsync(url, cancellationToken).ConfigureAwait(false), cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            this._log.LogError("Error while fetching page {0}, status code: {1}", url.AbsoluteUri, response.StatusCode);
            return new WebScraperResult
            {
                Success = false,
                Error = $"Failed to fetch content from {url}. Status code: {response.StatusCode}"
            };
        }

        var contentType = response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream";
        if (string.IsNullOrEmpty(contentType))
        {
            return new WebScraperResult { Success = false, Error = "No content type available" };
        }

        contentType = FixContentType(contentType, url);
        this._log.LogDebug("URL '{0}' fetched, content type: {1}", url.AbsoluteUri, contentType);

        // Only parse HTML files
        if (contentType.Equals("text/html", StringComparison.OrdinalIgnoreCase))
        {
            var html = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var doc = new HtmlAgilityPack.HtmlDocument();
            doc.LoadHtml(html);

            var articleNode = doc.DocumentNode.SelectSingleNode("//article");
            string contentToUse;
            if (articleNode != null)
            {
                // Use the inner HTML or inner text of the <article> tag
                contentToUse = articleNode.InnerHtml;
            }
            else
            {
                // Fallback: use the whole HTML content
                contentToUse = html;
            }

            return new WebScraperResult
            {
                Success = true,
                Content = new BinaryData(contentToUse),
                ContentType = contentType
            };
        }
        else
        {
            // Non-HTML: just return the bytes as before
            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
            return new WebScraperResult
            {
                Success = true,
                Content = new BinaryData(bytes),
                ContentType = contentType
            };
        }
    }

    private static string FixContentType(string contentType, Uri url)
    {
        // Change type to Markdown if necessary. Most web servers, e.g. GitHub, return "text/plain" also for markdown files
        if (contentType.Contains(MimeTypes.PlainText, StringComparison.OrdinalIgnoreCase)
            && url.AbsolutePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            return MimeTypes.MarkDown;
        }

        // Use new Markdown type
        if (contentType.Contains(MimeTypes.MarkDownOld1, StringComparison.OrdinalIgnoreCase)
            || contentType.Contains(MimeTypes.MarkDownOld2, StringComparison.OrdinalIgnoreCase))
        {
            return MimeTypes.MarkDown;
        }

        // Use proper XML type
        if (contentType.Contains(MimeTypes.XML2, StringComparison.OrdinalIgnoreCase))
        {
            return MimeTypes.XML;
        }

        // Return only the first part, e.g. leaving out encoding
        return new ContentType(contentType).MediaType;
    }

    private static ResiliencePipeline<HttpResponseMessage> RetryLogic()
    {
        var retriableErrors = new[]
        {
            HttpStatusCode.RequestTimeout, // 408
            HttpStatusCode.InternalServerError, // 500
            HttpStatusCode.BadGateway, // 502
            HttpStatusCode.GatewayTimeout, // 504
        };

        const int MaxDelay = 5;
        var delays = new List<int> { 1, 1, 1, 2, 2, 3, 4, MaxDelay };

        return new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddRetry(new()
            {
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .HandleResult(resp => retriableErrors.Contains(resp.StatusCode)),
                MaxRetryAttempts = 10,
                DelayGenerator = args =>
                {
                    double secs = (args.AttemptNumber < delays.Count) ? delays[args.AttemptNumber] : MaxDelay;
                    return ValueTask.FromResult<TimeSpan?>(TimeSpan.FromSeconds(secs));
                }
            })
            .Build();
    }
}
