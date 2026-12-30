using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarksManager;

namespace BookmarkImportClient.Web.Services.UploadedBookmarkStore;

public class FileUploadedBookmarkStore : IUploadedBookmarkStore
{
    private readonly string _filePath;

    public FileUploadedBookmarkStore(string filePath)
    {
        _filePath = filePath ?? throw new ArgumentNullException(nameof(filePath));
    }

    public Task<BookmarkFolder> GetUploadedBookmarksAsync(CancellationToken cancellationToken)
    {
        if (!File.Exists(_filePath))
        {
            return Task.FromResult<BookmarkFolder>(null);
        }

        var html = File.ReadAllText(_filePath);
        var bookmarks = new NetscapeBookmarkFileLoader().Load(
            new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html))
        );
        return Task.FromResult<BookmarkFolder>(bookmarks);
    }

    public Task SaveUploadedBookmarksAsync(BookmarkFolder bookmarks, CancellationToken cancellationToken)
    {
        var html = new NetscapeBookmarkFileUnloader().Unload(bookmarks, uploadKey);
        File.WriteAllText(_filePath, html);
        return Task.CompletedTask;
    }
}
