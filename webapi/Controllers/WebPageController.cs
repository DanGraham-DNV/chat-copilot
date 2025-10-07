using System.Security.Cryptography;
using System.Text;
using CopilotChat.WebApi.Auth;
using CopilotChat.WebApi.Extensions;
using CopilotChat.WebApi.Models.Request;
using CopilotChat.WebApi.Models.Response;
using CopilotChat.WebApi.Models.Storage;
using CopilotChat.WebApi.Options;
using CopilotChat.WebApi.Services;
using CopilotChat.WebApi.Storage;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.KernelMemory;

namespace CopilotChat.WebApi.Controllers
{
    [ApiController]
    [Route("webpages")]
    public class WebPageController : ControllerBase
    {
        //private const string GlobalDocumentUploadedClientCall = "GlobalDocumentUploaded";
        //private const string ReceiveMessageClientCall = "ReceiveMessage";

        private readonly ILogger<WebPageController> _logger;
        private readonly PromptsOptions _promptOptions;
        private readonly DocumentMemoryOptions _options;
        private readonly ContentSafetyOptions _contentSafetyOptions;
        private readonly ChatSessionRepository _sessionRepository;
        private readonly ChatMemorySourceRepository _sourceRepository;
        private readonly ChatMessageRepository _messageRepository;
        private readonly ChatParticipantRepository _participantRepository;
        private readonly DocumentTypeProvider _documentTypeProvider;
        private readonly IAuthInfo _authInfo;
        private readonly IContentSafetyService _contentSafetyService;

        public WebPageController(
            ILogger<WebPageController> logger,
            IAuthInfo authInfo,
            IOptions<DocumentMemoryOptions> documentMemoryOptions,
            IOptions<PromptsOptions> promptOptions,
            IOptions<ContentSafetyOptions> contentSafetyOptions,
            ChatSessionRepository sessionRepository,
            ChatMemorySourceRepository sourceRepository,
            ChatMessageRepository messageRepository,
            ChatParticipantRepository participantRepository,
            DocumentTypeProvider documentTypeProvider,
            IContentSafetyService contentSafetyService)
        {
            this._logger = logger;
            this._options = documentMemoryOptions.Value;
            this._promptOptions = promptOptions.Value;
            this._contentSafetyOptions = contentSafetyOptions.Value;
            this._sessionRepository = sessionRepository;
            this._sourceRepository = sourceRepository;
            this._messageRepository = messageRepository;
            this._participantRepository = participantRepository;
            this._documentTypeProvider = documentTypeProvider;
            this._authInfo = authInfo;
            this._contentSafetyService = contentSafetyService;
        }

        [HttpPost("import")]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status400BadRequest)]
        public Task<IActionResult> WebPageImportAsync(
            [FromServices] IKernelMemory memoryClient,
            [FromBody] WebPageImportRequest request)
        {
            return this.WebPageImportAsync(
                memoryClient,
                //messageRelayHubContext,
                DocumentScopes.Global,
                DocumentMemoryOptions.GlobalDocumentChatId,
                request
            );
        }

        private async Task<IActionResult> WebPageImportAsync(
            IKernelMemory memoryClient,
            //IHubContext<MessageRelayHub> messageRelayHubContext,
            DocumentScopes documentScope,
            Guid chatId,
            WebPageImportRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Url))
            {
                return this.BadRequest("URL is required.");
            }

            DocumentMessageContent documentMessageContent = new();

            var importResult = await this.ImportWebPageAsync(request.Url, memoryClient, chatId);

            if (importResult != null)
            {
                documentMessageContent.AddDocument(
                    request.Url,
                    "-",
                    importResult.IsSuccessful);
            }

            var chatMessage = await this.TryCreateDocumentUploadMessageAsync(chatId, documentMessageContent);

            if (chatMessage == null)
            {
                this._logger.LogWarning("Failed to create document upload message - {Content}", documentMessageContent.ToString());
                return this.BadRequest();
            }

            this._logger.LogInformation("Global upload chat message: {0}", chatMessage.ToString());

            return this.Ok(chatMessage);
        }

        private async Task<ImportResult> ImportWebPageAsync(string url, IKernelMemory memoryClient, Guid chatId)
        {
            this._logger.LogInformation("Importing web page {0}", url);

            // Create memory source
            MemorySource memorySource = new(
                chatId.ToString(),
                url,
                this._authInfo.UserId,
                MemorySourceType.File,
                size: 0,
                hyperlink: new Uri(url)
            );

            if (!(await this.TryUpsertMemorySourceAsync(memorySource)))
            {
                this._logger.LogDebug("Failed to upsert memory source for file {0}.", url);

                return ImportResult.Fail;
            }

            if (!(await TryStoreMemoryAsync()))
            {
                await this.TryRemoveMemoryAsync(memorySource);
            }

            return new ImportResult(memorySource.Id);

            async Task<bool> TryStoreMemoryAsync()
            {
                try
                {
                    await memoryClient.StoreWebPageAsync(
                        indexName: this._promptOptions.MemoryIndexName,
                        documentId: memorySource.Id,
                        chatId: chatId.ToString(),
                        this._promptOptions.DocumentMemoryName,
                        url: url
                    );

                    return true;
                }
                catch (Exception ex) when (ex is not SystemException)
                {
                    return false;
                }
            }
        }

        private static string GetUrlId(string url)
        {
            return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(url))).ToUpperInvariant();
        }

        /// <summary>
        /// A class to store a document import results.
        /// </summary>
        private sealed class ImportResult
        {
            /// <summary>
            /// A boolean indicating whether the import is successful.
            /// </summary>
            public bool IsSuccessful => !string.IsNullOrWhiteSpace(this.CollectionName);

            /// <summary>
            /// The name of the collection that the document is inserted to.
            /// </summary>
            public string CollectionName { get; set; }

            /// <summary>
            /// Create a new instance of the <see cref="ImportResult"/> class.
            /// </summary>
            /// <param name="collectionName">The name of the collection that the document is inserted to.</param>
            public ImportResult(string collectionName)
            {
                this.CollectionName = collectionName;
            }

            /// <summary>
            /// Create a new instance of the <see cref="ImportResult"/> class representing a failed import.
            /// </summary>
            public static ImportResult Fail { get; } = new(string.Empty);
        }

        /// <summary>
        /// Try to upsert a memory source.
        /// </summary>
        /// <param name="memorySource">The memory source to be uploaded</param>
        /// <returns>True if upsert is successful. False otherwise.</returns>
        private async Task<bool> TryUpsertMemorySourceAsync(MemorySource memorySource)
        {
            try
            {
                await this._sourceRepository.UpsertAsync(memorySource);
                return true;
            }
            catch (Exception ex) when (ex is not SystemException)
            {
                return false;
            }
        }

        /// <summary>
        /// Try to upsert a memory source.
        /// </summary>
        /// <param name="memorySource">The memory source to be uploaded</param>
        /// <returns>True if upsert is successful. False otherwise.</returns>
        private async Task<bool> TryRemoveMemoryAsync(MemorySource memorySource)
        {
            try
            {
                await this._sourceRepository.DeleteAsync(memorySource);
                return true;
            }
            catch (Exception ex) when (ex is ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        /// <summary>
        /// Try to create a chat message that represents document upload.
        /// </summary>
        /// <param name="chatId">The target chat-id</param>
        /// <param name="messageContent">The document message content</param>
        /// <returns>A ChatMessage object if successful, null otherwise</returns>
        private async Task<CopilotChatMessage?> TryCreateDocumentUploadMessageAsync(
            Guid chatId,
            DocumentMessageContent messageContent)
        {
            var chatMessage = CopilotChatMessage.CreateDocumentMessage(
                this._authInfo.UserId,
                this._authInfo.Name, // User name
                chatId.ToString(),
                messageContent);

            try
            {
                await this._messageRepository.CreateAsync(chatMessage);
                return chatMessage;
            }
            catch (Exception ex) when (ex is ArgumentOutOfRangeException)
            {
                return null;
            }
        }
    }
}
