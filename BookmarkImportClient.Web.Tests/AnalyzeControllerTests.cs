using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using BookmarkImportClient.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class AnalyzeControllerTests
    {
        private const string UploadKey = "test-upload";

        private const string BookmarksWithDuplicatesHtml = """
            <!DOCTYPE NETSCAPE-Bookmark-file-1>
            <META HTTP-EQUIV="Content-Type" CONTENT="text/html; charset=UTF-8">
            <TITLE>Bookmarks</TITLE>
            <H1>Bookmarks</H1>
            <DL><p>
                <DT><A HREF="https://example.com/dup" ADD_DATE="1600000000">First</A>
                <DT><A HREF="https://example.com/dup?utm_source=x" ADD_DATE="1600000100">Second</A>
                <DT><A HREF="https://example.com/unique" ADD_DATE="1600000200">Unique</A>
            </DL><p>
            """;

        private MemoryCache _cache = null!;
        private UploadedBookmarkStore _store = null!;

        [SetUp]
        public void SetUp()
        {
            _cache = new MemoryCache(new MemoryCacheOptions());
            _store = new UploadedBookmarkStore(_cache);
        }

        [TearDown]
        public void TearDown() => _cache.Dispose();

        private AnalyzeController CreateController(string sessionUploadKey)
        {
            var session = new TestSession();
            if (sessionUploadKey != null)
            {
                session.SetString(UploadedBookmarkStore.SessionKey, sessionUploadKey);
            }

            return new AnalyzeController(_store, new BookmarkAnalysisService())
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { Session = session }
                }
            };
        }

        private static UploadedBookmarkData CreateUpload(string html)
        {
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(html));
            return new UploadedBookmarkData
            {
                FileNames = "bookmarks.html",
                FileSize = 1234,
                UploadedAtUtc = new DateTimeOffset(2026, 12, 18, 12, 0, 0, TimeSpan.Zero),
                BookmarkFiles = new[] { new NetscapeBookmarkFileLoader().Load(stream) }
            };
        }

        private static AnalyzeViewModel ModelOf(IActionResult result)
        {
            Assert.That(result, Is.TypeOf<ViewResult>());
            return (AnalyzeViewModel)((ViewResult)result).Model;
        }

        [Test]
        public async Task Index_NoSessionUploadKey_ReturnsEmptyModel()
        {
            var model = ModelOf(await CreateController(null).Index());

            Assert.That(model.HasUpload, Is.False);
            Assert.That(model.DuplicateGroups, Is.Empty);
        }

        [Test]
        public async Task Index_UploadMissingFromStore_ReturnsEmptyModel()
        {
            // Session has a key but the store has no entry (for example, expired).
            var model = ModelOf(await CreateController("expired-key").Index());

            Assert.That(model.HasUpload, Is.False);
            Assert.That(model.LinkCount, Is.EqualTo(0));
        }

        [Test]
        public async Task Index_WithUpload_PopulatesUploadDetails()
        {
            var upload = CreateUpload(BookmarksWithDuplicatesHtml);
            await _store.SaveAsync(UploadKey, upload);

            var model = ModelOf(await CreateController(UploadKey).Index());

            Assert.That(model.HasUpload, Is.True);
            Assert.That(model.FileNames, Is.EqualTo(upload.FileNames));
            Assert.That(model.FileSize, Is.EqualTo(upload.FileSize));
            Assert.That(model.UploadedAtUtc, Is.EqualTo(upload.UploadedAtUtc));
        }

        [Test]
        public async Task Index_WithUpload_ComputesAnalysisFromStoredBookmarks()
        {
            await _store.SaveAsync(UploadKey, CreateUpload(BookmarksWithDuplicatesHtml));

            var model = ModelOf(await CreateController(UploadKey).Index());

            Assert.That(model.LinkCount, Is.EqualTo(3));
            Assert.That(model.EarliestBookmarkDate, Is.Not.Null);
            Assert.That(model.LatestBookmarkDate, Is.Not.Null);
            Assert.That(model.EarliestBookmarkDate, Is.LessThan(model.LatestBookmarkDate));
        }

        [Test]
        public async Task Index_WithDuplicates_ReturnsGroupsAndCount()
        {
            await _store.SaveAsync(UploadKey, CreateUpload(BookmarksWithDuplicatesHtml));

            var model = ModelOf(await CreateController(UploadKey).Index());

            Assert.That(model.DuplicateGroups, Has.Count.EqualTo(1));
            Assert.That(model.DuplicateGroups[0].Count, Is.EqualTo(2));
            Assert.That(model.DuplicateCount, Is.EqualTo(1));
        }

        [Test]
        public async Task Index_WithoutDuplicates_ReturnsNoGroups()
        {
            var html = BookmarksWithDuplicatesHtml.Replace("/dup?utm_source=x", "/different");
            await _store.SaveAsync(UploadKey, CreateUpload(html));

            var model = ModelOf(await CreateController(UploadKey).Index());

            Assert.That(model.DuplicateGroups, Is.Empty);
            Assert.That(model.DuplicateCount, Is.EqualTo(0));
        }

        [Test]
        public async Task Index_RecomputesAnalysisOnEveryRequest()
        {
            await _store.SaveAsync(UploadKey, CreateUpload(BookmarksWithDuplicatesHtml));
            var first = ModelOf(await CreateController(UploadKey).Index());
            Assert.That(first.DuplicateGroups, Has.Count.EqualTo(1));

            // Replace the stored bookmarks; the next request must reflect the new data.
            var withoutDuplicates = BookmarksWithDuplicatesHtml.Replace("/dup?utm_source=x", "/different");
            await _store.SaveAsync(UploadKey, CreateUpload(withoutDuplicates));
            var second = ModelOf(await CreateController(UploadKey).Index());

            Assert.That(second.DuplicateGroups, Is.Empty);
        }

        [Test]
        public void UploadedBookmarkData_DoesNotCarryAnalysisResults()
        {
            // Analysis is derived on demand and must never be stored with the upload.
            var propertyNames = typeof(UploadedBookmarkData).GetProperties().Select(p => p.Name).ToList();

            Assert.That(propertyNames, Does.Not.Contain("Analysis"));
            Assert.That(propertyNames, Does.Not.Contain("DuplicateGroups"));
            Assert.That(propertyNames, Does.Not.Contain("LinkCount"));
        }

        private sealed class TestSession : ISession
        {
            private readonly Dictionary<string, byte[]> _values = new();

            public string Id { get; } = "test-session";
            public bool IsAvailable => true;
            public IEnumerable<string> Keys => _values.Keys;

            public void Clear() => _values.Clear();
            public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public void Remove(string key) => _values.Remove(key);
            public void Set(string key, byte[] value) => _values[key] = value;
            public bool TryGetValue(string key, out byte[] value) => _values.TryGetValue(key, out value);
        }
    }
}
