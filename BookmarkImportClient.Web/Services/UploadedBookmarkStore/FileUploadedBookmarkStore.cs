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

    //TODO: We can only take the filePath prefix here... it could be defaulted to, if allowing for an empty/default constructor.
    // But it can't be the full path, because the uploadKey is needed to create the full path to the file. So we need to pass in the uploadKey to the Unload method below.
    // and uploadKey needs to be passed to the Get and Save/Unload methods.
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

    public Task SaveUploadedBookmarksAsync(
        BookmarkFolder bookmarks,
        CancellationToken cancellationToken
    ) {
        //TODO: If filepath is managed by the Store, it needs to be passed in to the FileUnloader below:
        bool result = new NetscapeBookmarkFileUnloader().Unload(bookmarks, uploadKey);
        return Task.FromResult(result);
    }
}
