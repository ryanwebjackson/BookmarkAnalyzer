using System;
using System.IO;
using BookmarksManager;

namespace BookmarkDataProcessor
{
    // Note: I don't love this name,
    // but using it for consistency with NetscapeBookmarkFileLoader. 30 Dec 2026, RWJ
    public sealed class NetscapeBookmarkFileUnloader
    {
        public bool Unload(BookmarkFolder input, string uploadKey)
        {
            var result = false;
            ArgumentNullException.ThrowIfNull(input);
            ArgumentNullException.ThrowIfNull(uploadKey);
            try
            {
                var txtSourcePath = Path.Combine(Path.GetTempPath(), $"{uploadKey}.html");
                NetscapeBookmarksWriter writer = new NetscapeBookmarksWriter(input);
                FileStream fileStream = new FileStream(
                    txtSourcePath,
                    FileMode.OpenOrCreate,
                    FileAccess.Write
                );
                // NetscapeBookmarksWriter.Write method automatically closes the stream.
                writer.Write(fileStream);
                result = true;
            }
            catch (Exception ex)
            {
                System.Console.Error.WriteLine($"Error unloading bookmarks to file: {ex.Message}");
            }
            return result;
        }
    }
}
