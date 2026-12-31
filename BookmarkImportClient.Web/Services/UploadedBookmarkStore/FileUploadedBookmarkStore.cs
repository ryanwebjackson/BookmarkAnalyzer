using System;
using System.Collections.Generic;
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

    // Consider moving this out to a shared Helper class. [Refactoring note]
    private static void EnsureDirectoryExists(string filePathPrefix)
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

    //TODO: Add this method signature to the interface IUploadedBookmarkStore. [Refactoring note]
    public Task DeleteAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var fullFilePath = GetFullFilePath(this._filePathPrefix, uploadId);
        if (File.Exists(fullFilePath))
        {
            File.Delete(fullFilePath);
        }
        return Task.CompletedTask;
    }

    private static string GetFullFilePath(string filePathPrefix, string uploadId)
    {
        return Path.Combine(filePathPrefix, $"{uploadId}.html");
    }

    public Task<bool> ExistsAsync(string uploadId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(File.Exists(GetFullFilePath(this._filePathPrefix, uploadId)));
    }

    public Task<UploadedBookmarkData> GetAsync(
        string uploadId,
        CancellationToken cancellationToken = default
    ) {
        cancellationToken.ThrowIfCancellationRequested();
        var fullFilePath = GetFullFilePath(this._filePathPrefix, uploadId);
        if (!File.Exists(fullFilePath))
        {
            return Task.FromResult<UploadedBookmarkData>(null);
        }
        var fileInfo = new FileInfo(fullFilePath);
        using var stream = fileInfo.OpenRead();
        var bookmarks = new NetscapeBookmarkFileLoader().Load(stream);
        var uploadedBookmarkData = this.MapBooksmarksFolderToData(bookmarks, fileInfo);
        return Task.FromResult<UploadedBookmarkData>(uploadedBookmarkData);
    }

    #region Mapping Methods

    //TODO: Move this logic into a Mapper class, because it is re-usable. [Refactoring note]
    private UploadedBookmarkData MapBooksmarksFolderToData(
        BookmarkFolder bookmarksFolder,
        FileInfo fileInfo
    ){
        var uploadedBookmarkData = new UploadedBookmarkData
        {
            FileNames = fileInfo.Name,
            FileSize = fileInfo.Length,
            UploadedAtUtc = fileInfo.CreationTimeUtc,
            LastWriteTimeUtc = fileInfo.LastWriteTimeUtc,
            BookmarkFiles = new List<BookmarkFolder> { bookmarksFolder }
        };
        return uploadedBookmarkData;
    }

    private List<BookmarkFolder> MapBooksmarksDataToFolders(UploadedBookmarkData bookmarksData)
    {
        return new List<BookmarkFolder>(bookmarksData.BookmarkFiles);
    }

    #endregion

    public Task SaveAsync(
        string uploadId,
        UploadedBookmarkData data,
        CancellationToken cancellationToken = default
    ) {
        cancellationToken.ThrowIfCancellationRequested();
        var bookmarksFolders = this.MapBooksmarksDataToFolders(data);
        List<bool> results = [];
        foreach (var bookmarksFolder in bookmarksFolders)
        {
            bool result = new NetscapeBookmarkFileUnloader().Unload(bookmarksFolder, uploadId);
            results.Add(result);
            if (!result)
            {
                System.Console.Error.WriteLine($"Failed to unload/write bookmarks folder {bookmarksFolder.Title} for uploadId {uploadId}");
            }
        }
        return Task.FromResult(results);
    }

}
