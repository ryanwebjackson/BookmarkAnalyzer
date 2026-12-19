using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class UploadFilesControllerTests
    {
        private const string FlatBookmarksHtml = """
            <!DOCTYPE NETSCAPE-Bookmark-file-1>
            <META HTTP-EQUIV="Content-Type" CONTENT="text/html; charset=UTF-8">
            <TITLE>Bookmarks</TITLE>
            <H1>Bookmarks</H1>
            <DL><p>
                <DT><A HREF="https://example.com/one" ADD_DATE="1600000000">Example One</A>
                <DT><A HREF="https://example.com/two" ADD_DATE="1600000001">Example Two</A>
                <DT><A HREF="https://example.com/three" ADD_DATE="1600000002">Example Three</A>
            </DL><p>
            """;

        private const string NestedBookmarksHtml = """
            <!DOCTYPE NETSCAPE-Bookmark-file-1>
            <META HTTP-EQUIV="Content-Type" CONTENT="text/html; charset=UTF-8">
            <TITLE>Bookmarks</TITLE>
            <H1>Bookmarks</H1>
            <DL><p>
                <DT><A HREF="https://example.com/top" ADD_DATE="1600000000">Top Level Link</A>
                <DT><H3 ADD_DATE="1600000001">Reading List</H3>
                <DL><p>
                    <DT><A HREF="https://example.com/a" ADD_DATE="1600000002">Article A</A>
                    <DT><A HREF="https://example.com/b" ADD_DATE="1600000003">Article B</A>
                </DL><p>
            </DL><p>
            """;

        private static IFormFile CreateFormFile(string content, string fileName)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "files", fileName);
        }

        private static async Task<(
            IActionResult Result,
            BookmarkImportClient.Web.Models.UploadedBookmarkData Data)> PostAsync(params IFormFile[] files)
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.UploadedBookmarkStore(cache);
            var session = new TestSession();
            var controller = new UploadFilesController(
                new NetscapeBookmarkFileLoader(),
                store)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { Session = session }
                }
            };
            var result = await controller.Post(files.ToList());
            var data = await store.GetAsync(
                session.GetString(BookmarkImportClient.Web.Services.UploadedBookmarkStore.SessionKey) ?? string.Empty);
            return (result, data);
        }

        [Test]
        public async Task Post_SingleValidFile_ReturnsOkWithSizeAndRecordCount()
        {
            var file = CreateFormFile(FlatBookmarksHtml, "bookmarks.html");

            var (result, data) = await PostAsync(file);

            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            Assert.That(data.FileSize, Is.EqualTo(file.Length));
            Assert.That(new BookmarkAnalysisService().Analyze(data.BookmarkFiles).LinkCount, Is.EqualTo(3));
        }

        [Test]
        public async Task Post_MultipleFiles_ReportsCombinedSizeAndAnalyzesAllLinks()
        {
            var flat = CreateFormFile(FlatBookmarksHtml, "flat.html");
            var nested = CreateFormFile(NestedBookmarksHtml, "nested.html");

            var (result, data) = await PostAsync(flat, nested);

            Assert.That(result, Is.TypeOf<RedirectToActionResult>());
            Assert.That(data.FileSize, Is.EqualTo(flat.Length + nested.Length));
            Assert.That(new BookmarkAnalysisService().Analyze(data.BookmarkFiles).LinkCount, Is.EqualTo(6));
        }

        [Test]
        public void Post_IsRoutedAsHttpPostToUploadFiles()
        {
            var method = typeof(UploadFilesController).GetMethod("Post");
            Assert.That(method, Is.Not.Null);

            var attribute = method.GetCustomAttributes(typeof(HttpPostAttribute), false)
                .Cast<HttpPostAttribute>()
                .Single();

            Assert.That(attribute.Template, Is.EqualTo("UploadFiles"));
        }

        [Test]
        public async Task Post_NoFilesUploaded_ReturnsBadRequest()
        {
            var (result, _) = await PostAsync();

            Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
        }

        [Test]
        public async Task Post_OnlyEmptyFiles_ReturnsBadRequest()
        {
            var (result, _) = await PostAsync(CreateFormFile(string.Empty, "empty.html"));

            Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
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
