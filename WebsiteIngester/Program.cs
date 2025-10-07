// Copyright (c) Microsoft. All rights reserved.

using HtmlAgilityPack;
using Microsoft.Identity.Client;
using System.Text.Json;
using System.Text;

namespace WebsiteIngester;

internal class Program
{
    private static readonly HttpClient s_client = new HttpClient();
    private static readonly HashSet<string> s_visited = new HashSet<string>();
    private static readonly Uri s_baseUri = new Uri("https://mysoftware.dnv.com/download/public/renewables/windfarmer/manuals/latest/");

    private static async Task Main()
    {
        var config = Config.GetConfig();
        if (!Config.Validate(config))
        {
            Console.WriteLine("Error: Failed to read appsettings.json.");
            return;
        }

        Console.WriteLine("Starting crawl...");
        await CrawlAsync(s_baseUri.ToString() + "index.html", config);
    }

    /// <summary>
    /// Recursively crawls the specified URL, visiting and processing all linked pages within the base URI.
    /// Downloads the HTML content, parses it for anchor tags, and follows links that are within the same base URI.
    /// Skips already visited URLs to prevent cycles.
    /// </summary>
    /// <param name="url">The absolute URL to crawl.</param>
    /// <returns>A task representing the asynchronous crawl operation.</returns>
    private static async Task CrawlAsync(string url, Config config)
    {
        if (s_visited.Contains(url))
        {
            return;
        }

        s_visited.Add(url);

        // Call the webpages/import API for this URL
        try
        {
            ImportWebsiteAsync(url, config, Guid.Empty);
            Task.Delay(2000).Wait();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error importing {url}: {ex.Message}");
        }

        // Continue crawling as before
        try
        {
            var response = await s_client.GetAsync(url);
            if (!response.IsSuccessStatusCode)
            {
                return;
            }

            var html = await response.Content.ReadAsStringAsync();
            Console.WriteLine(url);

            var doc = new HtmlDocument();
            doc.LoadHtml(html);

            Uri thisUri = new Uri(url);
            string localBaseUrlString = thisUri.GetLeftPart(UriPartial.Path);
            if (!localBaseUrlString.EndsWith("/"))
            {
                localBaseUrlString = localBaseUrlString.Substring(0, localBaseUrlString.LastIndexOf('/') + 1);
            }

            Uri localBaseUrl = new Uri(localBaseUrlString);

            foreach (var link in doc.DocumentNode.SelectNodes("//a[@href]") ?? new HtmlNodeCollection(null))
            {
                var href = link.GetAttributeValue("href", string.Empty);
                if (string.IsNullOrWhiteSpace(href) || href.Contains('#'))
                {
                    continue;
                }

                var fullUrl = new Uri(localBaseUrl, href).ToString();
                if (fullUrl.StartsWith(s_baseUri.ToString()))
                {
                    await CrawlAsync(fullUrl, config);
                }
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error crawling {url}: {ex.Message}");
        }
    }

    /// <summary>
    /// Acquires a user account from Azure AD.
    /// </summary>
    /// <param name="config">The App configuration.</param>
    /// <param name="setAccessToken">Sets the access token to the first account found.</param>
    /// <returns>True if the user account was acquired.</returns>
    private static async Task<bool> AcquireTokenAsync(
        Config config,
        Action<string> setAccessToken)
    {
        Console.WriteLine("Attempting to authenticate user...");

        var webApiScope = $"api://{config.BackendClientId}/{config.Scopes}";
        string[] scopes = { webApiScope };
        try
        {
            var app = PublicClientApplicationBuilder.Create(config.ClientId)
                .WithRedirectUri(config.RedirectUri)
                .WithAuthority(config.Instance, config.TenantId)
                .Build();
            var result = await app.AcquireTokenInteractive(scopes).ExecuteAsync();
            setAccessToken(result.AccessToken);
            return true;
        }
        catch (Exception ex) when (ex is MsalServiceException or MsalClientException)
        {
            Console.WriteLine($"Error: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// Conditionally imports a list of files to the Document Store.
    /// </summary>
    /// <param name="files">A list of files to import.</param>
    /// <param name="config">Configuration.</param>
    /// <param name="chatCollectionId">Save the extracted context to an isolated chat collection.</param>
    private static async Task ImportWebsiteAsync(string url, Config config, Guid chatCollectionId)
    {
        //validate url?

        string? accessToken = null;
        if (config.AuthenticationType == "AzureAd")
        {
            if (await AcquireTokenAsync(config, v => { accessToken = v; }) == false)
            {
                Console.WriteLine("Error: Failed to acquire access token.");
                return;
            }

            Console.WriteLine("Successfully acquired access token. Continuing...");
        }

        var importPayload = new { url = url };
        var importContent = new StringContent(JsonSerializer.Serialize(importPayload), Encoding.UTF8, "application/json");

        if (chatCollectionId != Guid.Empty)
        {
            Console.WriteLine($"Uploading and parsing file to chat {chatCollectionId}...");

            await UploadAsync(chatCollectionId);
        }
        else
        {
            Console.WriteLine("Uploading and parsing file to global collection...");

            await UploadAsync();
        }

        async Task UploadAsync(Guid? chatId = null)
        {
            // Create a HttpClient instance and set the timeout to infinite since
            // large documents will take a while to parse.
            using HttpClientHandler clientHandler = new()
            {
                CheckCertificateRevocationList = true
            };
            using HttpClient httpClient = new(clientHandler)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };

            if (config.AuthenticationType == "AzureAd")
            {
                // Add required properties to the request header.
                httpClient.DefaultRequestHeaders.Add("Authorization", $"Bearer {accessToken!}");
            }

            string uriPath = "webpages/import";
                //chatId.HasValue ? $"chats/{chatId}/documents" : "documents";

            try
            {
                using HttpResponseMessage response = await httpClient.PostAsync(
                    new Uri(new Uri(config.ServiceUri), uriPath),
                    importContent);

                if (!response.IsSuccessStatusCode)
                {
                    Console.WriteLine($"Error: {response.StatusCode} {response.ReasonPhrase}");
                    Console.WriteLine(await response.Content.ReadAsStringAsync());
                    return;
                }

                Console.WriteLine("Uploading and parsing successful.");
            }
            catch (HttpRequestException ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
        }
    }
}
