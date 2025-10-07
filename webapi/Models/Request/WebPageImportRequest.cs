namespace CopilotChat.WebApi.Models.Request
{
    /// <summary>
    /// Represents a request to import content from a web page.
    /// </summary>
    /// <remarks>This class is used to specify the details of a web page import operation, including the URL
    /// of the page  and an optional identifier to associate the import with a specific chat.</remarks>
    public class WebPageImportRequest
    {
        public string Url { get; set; } = string.Empty;
        public Guid? ChatId { get; set; } // Optional: associate with a chat
    }
}
