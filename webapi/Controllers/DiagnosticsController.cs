using System.Globalization;
using CopilotChat.WebApi.Auth;
using CopilotChat.WebApi.Extensions;
using CopilotChat.WebApi.Hubs;
using CopilotChat.WebApi.Models.Request;
using CopilotChat.WebApi.Models.Response;
using CopilotChat.WebApi.Models.Storage;
using CopilotChat.WebApi.Options;
using CopilotChat.WebApi.Services;
using CopilotChat.WebApi.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Options;
using Microsoft.KernelMemory;

namespace CopilotChat.WebApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class DiagnosticsController : ControllerBase
{
    private readonly IKernelMemory _memory;
    private readonly ILogger<DiagnosticsController> _logger;

    public DiagnosticsController(IKernelMemory memory, ILogger<DiagnosticsController> logger)
    {
        this._memory = memory;
        this._logger = logger;
    }

    [HttpGet("memory-status")]
    public async Task<IActionResult> TestKernelMemoryConnection()
    {
        try
        {
            // Create a simple test document
            var testDocId = $"test-{Guid.NewGuid()}";
            var testContent = "This is a test document for connection verification.";
            
            // Try to upload a small document
            await this._memory.ImportTextAsync(
                text: testContent,
                documentId: testDocId,
                index: "diagnostics");
            
            // Try to search for content in the test document
            var searchResult = await this._memory.SearchAsync(
                query: "test document", 
                index: "diagnostics",
                limit: 1);
            
            // Try to delete the test document
            await this._memory.DeleteDocumentAsync(documentId: testDocId, index: "diagnostics");
            
            return this.Ok(new {
                status = "Connected",
                message = "Successfully connected to Kernel Memory",
                searchResult = searchResult
            });
        }
        catch (Exception ex)
        {
            this._logger.LogError(ex, "Failed to connect to Kernel Memory");
            return this.StatusCode(500, new {
                status = "Failed",
                message = $"Failed to connect to Kernel Memory: {ex.Message}",
                details = ex.ToString()
            });
        }
    }

    ///// <summary>
    ///// Tests extraction by uploading a file and checking for processed content
    ///// </summary>
    //[HttpPost("test-file-extraction")]
    //public async Task<IActionResult> TestFileExtraction(IFormFile file)
    //{
    //    if (file == null || file.Length == 0)
    //    {
    //        return this.BadRequest("No file uploaded");
    //    }

    //    try
    //    {
    //        // Create a unique ID for this test
    //        var testDocId = $"file-extraction-{Guid.NewGuid()}";
            
    //        // Read the file content
    //        using var memoryStream = new MemoryStream();
    //        await file.CopyToAsync(memoryStream);
    //        memoryStream.Position = 0;
            
    //        this._logger.LogInformation("Testing file extraction with document ID {DocumentId}, file: {FileName}, size: {FileSize}",
    //            testDocId, file.FileName, file.Length);
            
    //        // Upload the file
    //        await this._memory.ImportDocumentAsync(
    //            documentId: testDocId,
    //            filePath: file.FileName,
    //            fileContent: memoryStream,
    //            index: "diagnostics",
    //            tags: new TagCollection { { "test", "file-extraction" } });
            
    //        // Wait for some time to allow extraction to begin
    //        this._logger.LogInformation("Waiting for extraction processing...");
    //        await Task.Delay(5000);
            
    //        // Check document status
    //        var isReady = await this._memory.IsDocumentReadyAsync(testDocId, "diagnostics");
            
    //        // Search with a generic query that should match most content
    //        var searchResult = await this._memory.SearchAsync(
    //            query: "content from uploaded file", 
    //            index: "diagnostics",
    //            filters: new MemoryFilter().ByTag("test", "file-extraction"),
    //            limit: 5);
            
    //        // Use AskAsync to check if content was extracted
    //        var askResult = await this._memory.AskAsync(
    //            question: "What is the main content of this document?",
    //            documentId: testDocId,
    //            index: "diagnostics");
            
    //        return this.Ok(new {
    //            DocumentId = testDocId,
    //            FileName = file.FileName,
    //            FileSize = file.Length,
    //            DocumentStatus = isReady ? "Processing Complete" : "Still Processing",
    //            SearchResultCount = searchResult.Results.Count,
    //            SearchResults = searchResult.Results.Select(r => new {
    //                Snippet = r.PartitionText.Length > 100 
    //                    ? r.PartitionText.Substring(0, 100) + "..." 
    //                    : r.PartitionText
    //            }).ToList(),
    //            ExtractionSummary = askResult.Result,
    //            ExtractedContentAvailable = !string.IsNullOrEmpty(askResult.Result) && 
    //                                      !askResult.Result.Contains("don't know", StringComparison.OrdinalIgnoreCase) &&
    //                                      !askResult.Result.Contains("no information", StringComparison.OrdinalIgnoreCase)
    //        });
    //    }
    //    catch (Exception ex)
    //    {
    //        this._logger.LogError(ex, "File extraction test failed");
    //        return this.StatusCode(500, new {
    //            Status = "Failed",
    //            Error = ex.Message,
    //            StackTrace = ex.ToString()
    //        });
    //    }
    //}
}
