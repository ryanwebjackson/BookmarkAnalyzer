using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Models;
using BookmarksManager;

namespace BookmarkImportClient.Web.Services.UploadedBookmarkStore;

public class FileUploadedBookmarkStore : IUploadedBookmarkStore
{
    private readonly string _filePathPrefix;

    #region Constructors

    public FileUploadedBookmarkStore(string filePathPrefix)
    {
        _filePathPrefix = filePathPrefix;
    }

    public FileUploadedBookmarkStore()
    {
        _filePathPrefix = Path.GetTempPath();
    }

    #endregion

    public Task DeleteAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    private string GetFullFilePath(string filePathPrefix, string uploadId)
    {
        throw new NotImplementedException();
    }

    public Task<bool> ExistsAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(File.Exists(this.GetFullFilePath(this._filePathPrefix, uploadId)));
    }

    public Task<UploadedBookmarkData> GetAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    ) {
        if (!File.Exists(_filePathPrefix))
        {
            return Task.FromResult<BookmarkFolder>(null);
        }

        var html = File.ReadAllText(_filePathPrefix);
        var bookmarks = new NetscapeBookmarkFileLoader().Load(
            new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html))
        );
        return Task.FromResult<BookmarkFolder>(bookmarks);
    }

    public Task SaveAsync(
        string uploadId,
        UploadedBookmarkData data,
        CancellationToken cancellationToken = default
    ) {
        //TODO: If filepath is managed by the Store,
        // it needs to be passed in to the FileUnloader below:
        bool result = new NetscapeBookmarkFileUnloader().Unload(bookmarks, uploadKey);
        return Task.FromResult(result);
    }

}
