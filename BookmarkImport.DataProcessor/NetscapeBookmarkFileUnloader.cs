using System;
using System.IO;
using BookmarksManager;

namespace BookmarkDataProcessor
{
    // Note: I don't love this name,
    // but using it for consistency with NetscapeBookmarkFileLoader.
    public sealed class NetscapeBookmarkFileUnloader
    {
        public void Unload(BookmarkFolder input, string uploadKey)
        {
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
            }
            catch (Exception ex)
            {
                System.Console.Error.WriteLine($"Error unloading bookmarks to file: {ex.Message}");
            }
        }
    }
}
