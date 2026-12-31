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
        EnsureDirectoryExists(_filePathPrefix);
    }

    public FileUploadedBookmarkStore()
    {
        var filePathPrefix = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "BookmarkAnalyzer",
            "UploadedBookmarks"
        );
        _filePathPrefix = filePathPrefix;
        EnsureDirectoryExists(_filePathPrefix);
    }

    #endregion

    private void EnsureDirectoryExists(string filePathPrefix)
    {
        if (OperatingSystem.IsWindows())
        {
             // inherits per-user ACLs from LocalApplicationData
            Directory.CreateDirectory(filePathPrefix);
        }
        else
        {
            Directory.CreateDirectory(
                filePathPrefix,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
            );
        }
    }

    public Task DeleteAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        throw new NotImplementedException();
    }

    private string GetFullFilePath(string filePathPrefix, string uploadId)
    {
        return Path.Combine(filePathPrefix, $"{uploadId}.html");
    }

    public Task<bool> ExistsAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(File.Exists(this.GetFullFilePath(this._filePathPrefix, uploadId)));
    }

    public Task<UploadedBookmarkData> GetAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    ) {
        var fullFilePath = this.GetFullFilePath(this._filePathPrefix, uploadId);
        if (!File.Exists(fullFilePath))
        {
            return Task.FromResult<UploadedBookmarkData>(null);
        }

        var html = File.ReadAllText(fullFilePath);
        var bookmarks = new NetscapeBookmarkFileLoader().Load(
            new MemoryStream(System.Text.Encoding.UTF8.GetBytes(html))
        );
        var uploadedBookmarkData = this.MapBooksmarksFolderToData(bookmarks);
        return Task.FromResult<UploadedBookmarkData>(uploadedBookmarkData);
    }

    private UploadedBookmarkData MapBooksmarksFolderToData(BookmarkFolder bookmarksFolder)
    {
        throw new NotImplementedException();
    }

    private BookmarkFolder MapBooksmarksDataToFolder(UploadedBookmarkData bookmarksData)
    {
        throw new NotImplementedException();
    }

    public Task SaveAsync(
        string uploadId,
        UploadedBookmarkData data,
        CancellationToken cancellationToken = default
    ) {
        var bookmarksFolder = this.MapBooksmarksDataToFolder(data);
        bool result = new NetscapeBookmarkFileUnloader().Unload(bookmarksFolder, uploadId);
        return Task.FromResult(result);
    }

}
