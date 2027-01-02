using System.Collections.Generic;
using System.IO;
using BookmarkImportClient.Web.Models;
using BookmarksManager;

namespace BookmarkImportClient.Web.Mappers;

public interface IBookmarkDataMapper
{
    List<BookmarkFolder> MapBooksmarksDataToFolders(UploadedBookmarkData bookmarksData);
    UploadedBookmarkData MapBooksmarksFolderToData(BookmarkFolder bookmarksFolder, FileInfo fileInfo);
}

public class BookmarkDataMapper : IBookmarkDataMapper
{

    public UploadedBookmarkData MapBooksmarksFolderToData(
        BookmarkFolder bookmarksFolder,
        FileInfo fileInfo
    )
    {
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

    public List<BookmarkFolder> MapBooksmarksDataToFolders(UploadedBookmarkData bookmarksData)
    {
        return new List<BookmarkFolder>(bookmarksData.BookmarkFiles);
    }

}
