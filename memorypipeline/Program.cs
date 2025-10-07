// Copyright (c) Microsoft. All rights reserved.

using CopilotChat.Shared;
using Microsoft.KernelMemory;
using Microsoft.KernelMemory.Diagnostics;
using Microsoft.KernelMemory.Service.AspNetCore;

//using RabbitMQ.Client;

// ********************************************************
// ************** SETUP ***********************************
// ********************************************************

var builder = WebApplication.CreateBuilder();

IKernelMemory memory =
    new KernelMemoryBuilder(builder.Services)
        .WithCustomWebScraper<CustomWebScraper>()
        .FromAppSettings()
        .Build();

builder.Services.AddSingleton(memory)
    .AddSwaggerGen();

builder.Services.AddApplicationInsightsTelemetry();

//-----------------------------------------
// Add before building the WebApplication

builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.SetMinimumLevel(LogLevel.Debug);

// Configure specific logging for extraction and pipeline components
builder.Logging.AddFilter("Microsoft.KernelMemory.Handlers.TextExtractionHandler", LogLevel.Debug);
builder.Logging.AddFilter("Microsoft.KernelMemory.Pipeline", LogLevel.Debug);
//----------------------------------------
var app = builder.Build();

app.AddKernelMemoryEndpoints(apiPrefix: "/rag");

DateTimeOffset start = DateTimeOffset.UtcNow;

//// Simple ping endpoint
//app.MapGet("/", () =>
//{
//    var uptime = DateTimeOffset.UtcNow.ToUnixTimeSeconds() - start.ToUnixTimeSeconds();
//    var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
//    var message = $"Memory pipeline is running. Uptime: {uptime} secs.";
//    if (!string.IsNullOrEmpty(environment))
//    {
//        message += $" Environment: {environment}";
//    }

//    return Results.Ok(message);
//});

//// Add this before app.Run()
//app.MapGet("/c", (ILogger<Program> logger) =>
//{
//    try
//    {
//        // Get directory info for checking the processing directories
//        var basePath = Path.GetFullPath("../tmp/cache");
//        if (!Directory.Exists(basePath))
//        {
//            return Results.NotFound(new { Message = "Storage directory not found", Path = basePath });
//        }

//        // Check document directories
//        var indexDirs = Directory.GetDirectories(basePath);
//        var documentCount = indexDirs.Sum(dir => Directory.GetDirectories(dir).Length);

//        // List all handlers (registered in DI)
//        string[] handlerTypes = { "extract", "partition", "gen_embeddings", "save_records" };

//        return Results.Ok(new
//        {
//            Status = "Pipeline Ready",
//            StoragePath = basePath,
//            IndexCount = indexDirs.Length,
//            DocumentCount = documentCount,
//            HandlersPipeline = handlerTypes,
//            RabbitMQConfig = "Configured" // You could add actual connection state if needed
//        });
//    }
//    catch (Exception ex)
//    {
//        logger.LogError(ex, "Failed to get pipeline status");
//        return Results.Problem(ex.Message);
//    }
//});

//// Add this before app.Run()
//app.MapPost("/test-pipeline", async (HttpContext context, IKernelMemory memory, ILogger<Program> logger) =>
//{
//    try
//    {
//        if (!context.Request.HasFormContentType)
//        {
//            return Results.BadRequest("Request must be form data with a file");
//        }

//        var form = await context.Request.ReadFormAsync();
//        var file = form.Files.GetFile("file");

//        if (file == null)
//        {
//            return Results.BadRequest("No file provided in form data");
//        }

//        // Create document ID
//        var documentId = $"pipeline-test-{Guid.NewGuid()}";

//        logger.LogInformation("Pipeline test with document ID {DocumentId}, file: {FileName}, size: {FileSize}",
//            documentId, file.FileName, file.Length);

//        // Upload file
//        using var stream = file.OpenReadStream();
//        var document = new DocumentUploadRequest
//        {
//            DocumentId = documentId,
//            Index = "pipeline-test"
//        };
//        document.Files.Add(new DocumentUploadRequest.UploadedFile
//        {
//            FileName = file.FileName,
//            FileContent = stream
//        });
//        await memory.ImportDocumentAsync(document);

//        logger.LogInformation("Document uploaded to pipeline, waiting for processing to begin");

//        // Verify processing has started but don't wait for completion
//        await Task.Delay(3000);

//        // Check status - no need to wait for completion
//        var isProcessing = await memory.IsDocumentReadyAsync(documentId, "pipeline-test");

//        return Results.Ok(new
//        {
//            DocumentId = documentId,
//            FileName = file.FileName,
//            FileSize = file.Length,
//            ProcessingStatus = isProcessing ? "Completed quickly" : "In progress",
//            Message = "Document uploaded to pipeline for processing",
//            Timestamp = DateTimeOffset.UtcNow
//        });
//    }
//    catch (Exception ex)
//    {
//        logger.LogError(ex, "Pipeline test failed");
//        return Results.Problem(ex.Message);
//    }
//});

////---------------------------------------
//// Add this before app.Run()
//app.MapGet("/handlers-status", (IServiceProvider services, ILogger<Program> logger) =>
//{
//    try
//    {
//        // Get all registered handlers from service provider
//        var handlers = services.GetServices<Microsoft.KernelMemory.Pipeline.IPipelineStepHandler>().ToList();

//        // Check for the extraction handler specifically
//        var extractHandler = handlers.FirstOrDefault(h => h.GetType().Name.Contains("TextExtractionHandler"));

//        // Get the handler names
//        var handlerNames = handlers.Select(h => new
//        {
//            HandlerType = h.GetType().Name,
//            StepName = h.GetType().GetProperty("StepName")?.GetValue(h)?.ToString() ?? "Unknown"
//        }).ToList();

//        return Results.Ok(new
//        {
//            RegisteredHandlersCount = handlers.Count,
//            Handlers = handlerNames,
//            ExtractHandlerPresent = extractHandler != null,
//            Message = extractHandler != null
//                ? "Text extraction handler is registered properly"
//                : "WARNING: Text extraction handler not found among registered handlers!"
//        });
//    }
//    catch (Exception ex)
//    {
//        logger.LogError(ex, "Failed to get handler information");
//        return Results.Problem(ex.Message);
//    }
//});
////---------------------------------------
//// Add before app.Run()
//app.MapPost("/test-extraction", async (IKernelMemory memory, ILogger<Program> logger) =>
//{
//    try
//    {
//        // Create a test document ID
//        var testDocId = $"extract-test-{Guid.NewGuid()}";

//        // Create test text with markers to verify extraction
//        string testContent =
//            $"EXTRACTION_TEST_MARKER_{DateTimeOffset.UtcNow.Ticks}\n" +
//            "This is a test document to verify the extraction pipeline step is working correctly.\n" +
//            $"Generated at {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm:ss}";

//        logger.LogInformation("Starting extraction test with document ID: {DocumentId}", testDocId);

//        // Import text directly
//        var uploadRequest = new DocumentUploadRequest
//        {
//            DocumentId = testDocId,
//            Index = "extract-tests"
//        };

//        // Add the file as a memory stream
//        var bytes = System.Text.Encoding.UTF8.GetBytes(testContent);
//        using var stream = new MemoryStream(bytes);

//        uploadRequest.Files.Add(new DocumentUploadRequest.UploadedFile
//        {
//            FileName = "test-extraction.txt",
//            FileContent = stream
//        });

//        // Upload the document
//        await memory.ImportDocumentAsync(uploadRequest);

//        logger.LogInformation("Test document uploaded, checking processing status");

//        // Wait for processing to complete (or timeout)
//        bool isReady = false;
//        for (int i = 0; i < 10; i++)
//        {
//            isReady = await memory.IsDocumentReadyAsync(index: "extract-tests", documentId: testDocId);
//            if (isReady)
//            {
//                break;
//            }

//            await Task.Delay(1000);
//            logger.LogInformation("Waiting for document processing... {Seconds}s", i + 1);
//        }

//        // Check the document status
//        var statusMessage = isReady ? "Document processed successfully" : "Document still processing";

//        return Results.Ok(new
//        {
//            DocumentId = testDocId,
//            ProcessingStatus = statusMessage,
//            IsProcessed = isReady,
//            TestDetails = "Document should contain EXTRACTION_TEST_MARKER text if extraction worked",
//            Instructions = "Check logs for extraction handler activity"
//        });
//    }
//    catch (Exception ex)
//    {
//        logger.LogError(ex, "Extraction test failed");
//        return Results.Problem(ex.Message);
//    }
//});

////----------------------------------------
//// Add before app.Run()
//app.MapGet("/queue-status", async (ILogger<Program> logger) =>
//{
//    try
//    {
//        // Get RabbitMQ configuration
//        var rabbitConfig = app.Configuration.GetSection("KernelMemory:Services:RabbitMQ")
//            .Get<Dictionary<string, string>>();

//        if (rabbitConfig == null)
//        {
//            return Results.Problem("RabbitMQ configuration not found");
//        }

//        var host = rabbitConfig.GetValueOrDefault("Host", "127.0.0.1");
//        var port = int.Parse(rabbitConfig.GetValueOrDefault("Port", "5672"));
//        var vhost = rabbitConfig.GetValueOrDefault("VirtualHost", "/");
//        var user = rabbitConfig.GetValueOrDefault("Username", "guest");
//        var pass = rabbitConfig.GetValueOrDefault("Password", "guest");

//        try
//        {
//            // Try to connect to RabbitMQ
//            var factory = new ConnectionFactory
//            {
//                HostName = host,
//                Port = port,
//                VirtualHost = vhost,
//                UserName = user,
//                Password = pass
//            };

//            using var connection = factory.CreateConnection();
//            using var channel = connection.CreateModel();

//            // Get queue information
//            var queues = new List<string>
//            {
//                "extract", "partition", "gen_embeddings",
//                "save_records", "summarize"
//            };

//            var queueInfo = new List<object>();
//            foreach (var queue in queues)
//            {
//                try
//                {
//                    var queueDeclareOk = channel.QueueDeclarePassive(queue);
//                    queueInfo.Add(new
//                    {
//                        QueueName = queue,
//                        MessageCount = queueDeclareOk.MessageCount,
//                        ConsumerCount = queueDeclareOk.ConsumerCount
//                    });
//                }
//                catch
//                {
//                    queueInfo.Add(new
//                    {
//                        QueueName = queue,
//                        Error = "Queue not found or cannot be accessed"
//                    });
//                }
//            }

//            return Results.Ok(new
//            {
//                Status = "Connected to RabbitMQ",
//                Host = host,
//                Port = port,
//                VirtualHost = vhost,
//                Queues = queueInfo
//            });
//        }
//        catch (Exception ex)
//        {
//            return Results.Problem($"Failed to connect to RabbitMQ: {ex.Message}");
//        }
//    }
//    catch (Exception ex)
//    {
//        logger.LogError(ex, "Failed to get queue status");
//        return Results.Problem(ex.Message);
//    }
//});
////----------------------------------------

// ********************************************************
// ************** START ***********************************
// ********************************************************

app.Logger.LogInformation(
    "Starting Chat Copilot Memory pipeline service, .NET Env: {0}, Log Level: {1}",
    Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"),
    app.Logger.GetLogLevelName());

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    // Redirect root URL to Swagger UI URL
    app.MapWhen(
        context => context.Request.Path == "/",
        appBuilder =>
            appBuilder.Run(async context => await Task.Run(() => context.Response.Redirect("/swagger"))));
}

app.Run();

