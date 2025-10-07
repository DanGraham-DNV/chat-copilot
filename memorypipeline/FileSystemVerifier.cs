
// This could be a separate project or method you call

public static class FileSystemVerifier
{
    public static void VerifyDocumentUploads(string basePath = "../tmp/cache")
    {
        Console.WriteLine($"Checking document storage at {Path.GetFullPath(basePath)}");

        if (!Directory.Exists(basePath))
        {
            Console.WriteLine("❌ Storage directory not found!");
            return;
        }

        var indexes = Directory.GetDirectories(basePath);
        Console.WriteLine($"Found {indexes.Length} indexes:");

        foreach (var indexPath in indexes)
        {
            var indexName = Path.GetFileName(indexPath);
            var documents = Directory.GetDirectories(indexPath);
            Console.WriteLine($"  Index '{indexName}': {documents.Length} documents");

            foreach (var docPath in documents.Take(5)) // Show first 5 docs only
            {
                var docId = Path.GetFileName(docPath);
                var files = Directory.GetFiles(docPath);
                Console.WriteLine($"    - Document '{docId}': {files.Length} files");

                // Look for pipeline status file
                var statusFile = files.FirstOrDefault(f => Path.GetFileName(f).Contains("status"));
                if (statusFile != null)
                {
                    var status = File.ReadAllText(statusFile);
                    bool isComplete = status.Contains("\"Complete\":true");
                    Console.WriteLine($"      Status: {(isComplete ? "✅ Complete" : "⏳ Processing")}");
                }
            }
        }
    }
}
