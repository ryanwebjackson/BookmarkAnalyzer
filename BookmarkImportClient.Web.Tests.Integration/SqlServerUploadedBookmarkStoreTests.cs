using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.Data.SqlClient;
using NUnit.Framework;
using Testcontainers.MsSql;

namespace BookmarkImportClient.Web.Tests
{
    /// <summary>
    /// Integration tests for <see cref="SqlServerUploadedBookmarkStore"/> against a real
    /// SQL Server container. No mocks — verifies the MERGE / SELECT SQL, JSON
    /// serialization, and expiry cleanup actually work together.
    ///
    /// Requires Docker. Marked Explicit so it doesn't run on plain `dotnet test`.
    /// </summary>
    [TestFixture]
    [Explicit("Requires Docker / Testcontainers")]
    public class SqlServerUploadedBookmarkStoreTests
    {
        private MsSqlContainer _container = null!;
        private SqlServerUploadedBookmarkStore _store = null!;

        private const string CreateTableSql = """
            CREATE TABLE dbo.BookmarkUploadData (
                UploadId NVARCHAR(64) NOT NULL PRIMARY KEY,
                FileNames NVARCHAR(MAX) NOT NULL,
                FileSize BIGINT NOT NULL,
                UploadedAtUtc DATETIMEOFFSET NOT NULL,
                BookmarkFilesJson NVARCHAR(MAX) NOT NULL,
                ExpiresAtUtc DATETIMEOFFSET NOT NULL
            );
            """;

        [OneTimeSetUp]
        public async Task OneTimeSetUp()
        {
            _container = new MsSqlBuilder()
                .WithImage("mcr.microsoft.com/mssql/server:2022-latest")
                .Build();

            await _container.StartAsync();
            _store = new SqlServerUploadedBookmarkStore(_container.GetConnectionString());

            await using var connection = new SqlConnection(_container.GetConnectionString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = CreateTableSql;
            await command.ExecuteNonQueryAsync();
        }

        [OneTimeTearDown]
        public async Task OneTimeTearDown()
        {
            await _container.DisposeAsync();
        }

        [SetUp]
        public async Task SetUp()
        {
            // Isolation: clear table between tests.
            await using var connection = new SqlConnection(_container.GetConnectionString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM dbo.BookmarkUploadData;";
            await command.ExecuteNonQueryAsync();
        }

        [Test]
        public async Task SaveAsync_ThenGetAsync_ReturnsSameData()
        {
            var data = CreateData("bookmarks.html", 1234);

            await _store.SaveAsync("upload-1", data);
            var result = await _store.GetAsync("upload-1");

            Assert.That(result, Is.Not.Null);
            Assert.That(result!.FileNames, Is.EqualTo("bookmarks.html"));
            Assert.That(result.FileSize, Is.EqualTo(1234));
            Assert.That(result.UploadedAtUtc, Is.EqualTo(data.UploadedAtUtc));
            Assert.That(result.BookmarkFiles, Has.Length.EqualTo(0));
        }

        [Test]
        public async Task SaveAsync_WithBookmarkContent_RoundTripsBookmarks()
        {
            var folder = new BookmarkFolder("Bookmarks Menu");
            var data = CreateData("bookmarks.html", 999, folder);

            await _store.SaveAsync("upload-1", data);
            var result = await _store.GetAsync("upload-1");

            Assert.That(result, Is.Not.Null);
            Assert.That(result!.BookmarkFiles, Has.Length.EqualTo(1));
            Assert.That(result.BookmarkFiles[0].Title, Is.EqualTo("Bookmarks Menu"));

            // Stronger check: serialize both sides back to HTML and compare —
            // avoids depending on BookmarkFolder equality semantics.
            Assert.That(ToHtml(result.BookmarkFiles[0]), Is.EqualTo(ToHtml(folder)));
        }

        [Test]
        public async Task GetAsync_WhenNothingSaved_ReturnsNull()
        {
            var result = await _store.GetAsync("missing-id");

            Assert.That(result, Is.Null);
        }

        [Test]
        public async Task SaveAsync_WithDifferentUploadIds_KeepsEntriesIsolated()
        {
            await _store.SaveAsync("id-1", CreateData("a.html", 1));
            await _store.SaveAsync("id-2", CreateData("b.html", 2));

            Assert.That((await _store.GetAsync("id-1"))!.FileNames, Is.EqualTo("a.html"));
            Assert.That((await _store.GetAsync("id-2"))!.FileNames, Is.EqualTo("b.html"));
        }

        [Test]
        public async Task SaveAsync_WhenCalledTwiceForSameId_OverwritesPrevious()
        {
            await _store.SaveAsync("id-1", CreateData("first.html", 1));
            await _store.SaveAsync("id-1", CreateData("second.html", 2));

            var result = await _store.GetAsync("id-1");

            Assert.That(result!.FileNames, Is.EqualTo("second.html"));
            Assert.That(result.FileSize, Is.EqualTo(2));
        }

        [Test]
        public async Task GetAsync_WhenRowExpired_ReturnsNullAndDeletesRow()
        {
            await _store.SaveAsync("id-1", CreateData("a.html", 1));
            await ExpireRowAsync("id-1");

            var result = await _store.GetAsync("id-1");

            Assert.That(result, Is.Null);
            Assert.That(await RowCountAsync(), Is.EqualTo(0));
        }

        [Test]
        public async Task SaveAsync_DeletesAlreadyExpiredRows()
        {
            await _store.SaveAsync("old-id", CreateData("old.html", 1));
            await ExpireRowAsync("old-id");

            // This Save triggers the DELETE ... WHERE ExpiresAtUtc <= ... in SaveAsync
            await _store.SaveAsync("new-id", CreateData("new.html", 2));

            Assert.That(await RowExistsAsync("old-id"), Is.False);
            Assert.That(await RowExistsAsync("new-id"), Is.True);
        }

        [Test]
        public void Constructor_WithBlankConnectionString_ThrowsArgumentException()
        {
            Assert.Throws<ArgumentException>(() => new SqlServerUploadedBookmarkStore("   "));
        }

        [Test]
        public void SaveAsync_WithBlankUploadId_ThrowsArgumentException()
        {
            Assert.ThrowsAsync<ArgumentException>(() =>
                _store.SaveAsync("  ", CreateData("a.html", 1)));
        }

        [Test]
        public void SaveAsync_WithNullData_ThrowsArgumentNullException()
        {
            Assert.ThrowsAsync<ArgumentNullException>(() =>
                _store.SaveAsync("id-1", null!));
        }

        [Test]
        public void SaveAsync_WhenCancellationRequested_ThrowsOperationCanceledException()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.ThrowsAsync<OperationCanceledException>(() =>
                _store.SaveAsync("id-1", CreateData("a.html", 1), cts.Token));
        }

        // --- Helpers ---

        private static UploadedBookmarkData CreateData(
            string fileNames,
            long fileSize,
            params BookmarkFolder[] folders)
        {
            return new UploadedBookmarkData
            {
                FileNames = fileNames,
                FileSize = fileSize,
                UploadedAtUtc = DateTimeOffset.UtcNow,
                BookmarkFiles = folders
            };
        }

        private static string ToHtml(BookmarkFolder folder)
        {
            using var stream = new System.IO.MemoryStream();
            new NetscapeBookmarksWriter(folder).Write(stream);
            return Encoding.UTF8.GetString(stream.ToArray());
        }

        private async Task ExpireRowAsync(string uploadId)
        {
            await using var connection = new SqlConnection(_container.GetConnectionString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE dbo.BookmarkUploadData
                SET ExpiresAtUtc = DATEADD(MINUTE, -1, SYSUTCDATETIME())
                WHERE UploadId = @UploadId;
                """;
            command.Parameters.AddWithValue("@UploadId", uploadId);
            await command.ExecuteNonQueryAsync();
        }

        private async Task<int> RowCountAsync()
        {
            await using var connection = new SqlConnection(_container.GetConnectionString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM dbo.BookmarkUploadData;";
            return (int)await command.ExecuteScalarAsync()!;
        }

        private async Task<bool> RowExistsAsync(string uploadId)
        {
            await using var connection = new SqlConnection(_container.GetConnectionString());
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT COUNT(*) FROM dbo.BookmarkUploadData WHERE UploadId = @UploadId;";
            command.Parameters.AddWithValue("@UploadId", uploadId);
            return (int)await command.ExecuteScalarAsync()! > 0;
        }
    }
}
