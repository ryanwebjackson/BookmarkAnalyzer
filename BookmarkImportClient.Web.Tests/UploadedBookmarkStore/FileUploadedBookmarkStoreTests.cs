using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Mappers;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services.UploadedBookmarkStore;
using BookmarksManager;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests.UploadedBookmarkStore;

[TestFixture]
public class FileUploadedBookmarkStoreTests
{
    private BookmarkDataMapper _bookmarkDataMapper;
    private string _tempDir = null;
    private FileUploadedBookmarkStore _store = null;

    private const string ValidNetscapeHtml = """
        <!DOCTYPE NETSCAPE-Bookmark-file-1>
        <!-- This is an automatically generated file.
             It will be read and overwritten.
             DO NOT EDIT! -->
        <META HTTP-EQUIV="Content-Type" CONTENT="text/html; charset=UTF-8">
        <TITLE>Bookmarks</TITLE>
        <H1>Bookmarks Menu</H1>
        <DL><p>
            <DT><H3 ADD_DATE="1700000000" LAST_MODIFIED="1700000000">My Folder</H3>
            <DL><p>
                <DT><A HREF="https://example.com" ADD_DATE="1700000000">Example</A>
                <DT><A HREF="https://example.org" ADD_DATE="1700000001">Example Org</A>
            </DL><p>
            <DT><A HREF="https://example.net" ADD_DATE="1700000002">Top Level Bookmark</A>
        </DL><p>
        """;

    [SetUp]
    public void SetUp()
    {
        _bookmarkDataMapper = new BookmarkDataMapper();
        _tempDir = Path.Combine(Path.GetTempPath(), $"BookmarkStoreTests_{Guid.NewGuid():N}");
        _store = new FileUploadedBookmarkStore(_bookmarkDataMapper, _tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private string WriteBookmarkFile(string uploadId, string content = ValidNetscapeHtml)
    {
        var path = Path.Combine(_tempDir, $"{uploadId}.html");
        File.WriteAllText(path, content);
        return path;
    }

    #region Constructors

    [Test]
    public void Constructor_WithPrefix_CreatesDirectory()
    {
        // Arrange
        var dir = Path.Combine(Path.GetTempPath(), $"BookmarkStoreCtor_{Guid.NewGuid():N}");

        try
        {
            // Act
            _ = new FileUploadedBookmarkStore(_bookmarkDataMapper, dir);

            // Assert
            Assert.That(Directory.Exists(dir), Is.True);
        }
        finally
        {
            if (Directory.Exists(dir)) {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Test]
    public void Constructor_WithPrefix_DoesNotThrow_WhenDirectoryAlreadyExists()
    {
        // Act / Assert - SetUp already created _tempDir
        Assert.DoesNotThrow(() => new FileUploadedBookmarkStore(_bookmarkDataMapper, _tempDir));
    }

    #endregion

    #region ExistsAsync

    [Test]
    public async Task ExistsAsync_ReturnsFalse_WhenFileDoesNotExist()
    {
        // Act
        var exists = await _store.ExistsAsync("missing-id");

        // Assert
        Assert.That(exists, Is.False);
    }

    [Test]
    public async Task ExistsAsync_ReturnsTrue_WhenFileExists()
    {
        // Arrange
        WriteBookmarkFile("abc123");

        // Act
        var exists = await _store.ExistsAsync("abc123");

        // Assert
        Assert.That(exists, Is.True);
    }

    [Test]
    public void ExistsAsync_Throws_WhenCancelled()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act / Assert
        Assert.ThrowsAsync<OperationCanceledException>(
            () => _store.ExistsAsync("abc123", cts.Token));
    }

    #endregion

    #region GetAsync

    [Test]
    public async Task GetAsync_ReturnsNull_WhenFileDoesNotExist()
    {
        // Act
        var result = await _store.GetAsync("missing-id");

        // Assert
        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task GetAsync_ReturnsMetadata_FromFileInfo()
    {
        // Arrange
        var path = WriteBookmarkFile("upload-1");
        var expectedSize = new FileInfo(path).Length;

        // Act
        var result = await _store.GetAsync("upload-1");

        // Assert
        Assert.That(result, Is.Not.Null);
        Assert.That(result.FileNames, Is.EqualTo("upload-1.html"));
        Assert.That(result.FileSize, Is.EqualTo(expectedSize));
        Assert.That(result.UploadedAtUtc, Is.Not.EqualTo(default(DateTime)));
        Assert.That(result.LastWriteTimeUtc, Is.Not.EqualTo(default(DateTime)));
    }

    [Test]
    public async Task GetAsync_ReturnsParsedBookmarks_InBookmarkFiles()
    {
        // Arrange
        WriteBookmarkFile("upload-1");

        // Act
        var result = await _store.GetAsync("upload-1");

        // Assert
        Assert.That(result, Is.Not.Null);
        Assert.That(result.BookmarkFiles, Is.Not.Null);
        Assert.That(result.BookmarkFiles, Has.Count.EqualTo(1));

        // Root folder should contain the parsed bookmarks.
        // Adjust based on your BookmarksManager model:
        // e.g. result.BookmarkFiles[0].Title, .Bookmarks, .SubFolders, etc.
        var root = result.BookmarkFiles[0];
        Assert.That(root, Is.Not.Null);
    }

    [Test]
    public void GetAsync_Throws_WhenCancelled()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act / Assert
        Assert.ThrowsAsync<OperationCanceledException>(
            () => _store.GetAsync("abc123", cts.Token));
    }

    [Test]
    public void GetAsync_Throws_WhenFileIsNotValidNetscapeFormat()
    {
        // Arrange
        WriteBookmarkFile("bad-file", "this is not a bookmark file");

        // Act / Assert - exact exception depends on NetscapeBookmarkFileLoader
        Assert.ThrowsAsync<InvalidOperationException>(() => _store.GetAsync("bad-file"));
    }

    #endregion

    #region DeleteAsync

    [Test]
    public async Task DeleteAsync_DeletesExistingFile()
    {
        // Arrange
        WriteBookmarkFile("to-delete");
        Assert.That(await _store.ExistsAsync("to-delete"), Is.True);

        // Act
        await _store.DeleteAsync("to-delete");

        // Assert
        Assert.That(await _store.ExistsAsync("to-delete"), Is.False);
    }

    [Test]
    public void DeleteAsync_DoesNotThrow_WhenFileDoesNotExist()
    {
        // Act / Assert - should be idempotent
        Assert.DoesNotThrowAsync(() => _store.DeleteAsync("missing-id"));
    }

    [Test]
    public void DeleteAsync_Throws_WhenCancelled()
    {
        // Arrange
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act / Assert
        Assert.ThrowsAsync<OperationCanceledException>(
            () => _store.DeleteAsync("abc123", cts.Token));
    }

    #endregion

    #region SaveAsync

    [Test]
    public async Task SaveAsync_Completes_WhenBookmarkFilesIsEmpty()
    {
        // Arrange
        var data = new UploadedBookmarkData
        {
            FileNames = "test.html",
            BookmarkFiles = new List<BookmarkFolder>()
        };

        // Act / Assert
        await Assert.DoesNotThrowAsync(() => _store.SaveAsync("upload-1", data));
        await _store.SaveAsync("upload-1", data);
    }

    [Test]
    public void SaveAsync_Throws_WhenCancelled()
    {
        // Arrange
        var data = new UploadedBookmarkData
        {
            BookmarkFiles = new List<BookmarkFolder>()
        };
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // Act / Assert
        Assert.ThrowsAsync<OperationCanceledException>(
            () => _store.SaveAsync("upload-1", data, cts.Token));
    }

    #endregion
}