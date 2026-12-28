using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Controllers;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class ExportControllerTests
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

        private static BookmarkFolder Load(string html) =>
            new NetscapeBookmarkFileLoader().Load(
                new MemoryStream(Encoding.UTF8.GetBytes(html)));

        private static (ExportController Controller, TestSession Session,
            CacheUploadedBookmarkStore Store, MemoryCache Cache)
            CreateController()
        {
            var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new CacheUploadedBookmarkStore(cache);
            var session = new TestSession();
            var controller = new ExportController(store)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        Session = session,
                        User = TestUserHelper.CreateUser()
                    }
                }
            };
            return (controller, session, store, cache);
        }

        private static async Task SeedAsync(
            TestSession session,
            CacheUploadedBookmarkStore store,
            string uploadKey = TestUserHelper.TestUserId,
            params BookmarkFolder[] bookmarkFiles)
        {
            string uploadId = uploadKey;
            session.SetString(Constants.SessionKey, uploadId);
            await store.SaveAsync(uploadId, new UploadedBookmarkData
            {
                FileNames = "bookmarks.html",
                FileSize = 1234,
                UploadedAtUtc = DateTimeOffset.UtcNow,
                BookmarkFiles = bookmarkFiles.ToList()
            });
        }

        private static int CountLinks(BookmarkFolder folder)
        {
            var count = 0;
            foreach (var item in folder)
            {
                if (item is BookmarkLink)
                    count++;
                else if (item is BookmarkFolder inner)
                    count += CountLinks(inner);
            }
            return count;
        }

        [Test]
        public async Task Get_NoUploadInSession_RedirectsToHome()
        {
            var (controller, _, _, cache) = CreateController();
            using (cache)
            {
                var result = await controller.Get();

                Assert.That(result, Is.TypeOf<RedirectToActionResult>());
                Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
                Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
            }
        }

        [Test]
        public async Task Get_SessionKeyExistsButStoreEmpty_RedirectsToHome()
        {
            var (controller, session, _, cache) = CreateController();
            using (cache)
            {
                session.SetString(Constants.SessionKey, "missing-upload-id");

                var result = await controller.Get();

                Assert.That(result, Is.TypeOf<RedirectToActionResult>());
                Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
            }
        }

        [Test]
        public async Task Get_SingleFile_ReturnsBookmarksHtmlDownload()
        {
            var (controller, session, store, cache) = CreateController();
            using (cache)
            {
                await SeedAsync(
                    session,
                    store,
                    controller.HttpContext.User.GetUploadKey(),
                    Load(FlatBookmarksHtml)
                );

                var result = await controller.Get();

                Assert.That(result, Is.TypeOf<FileContentResult>());
                var file = (FileContentResult)result;
                Assert.That(file.ContentType, Is.EqualTo("text/html"));
                Assert.That(file.FileDownloadName, Is.EqualTo("bookmarks.html"));

                var html = Encoding.UTF8.GetString(file.FileContents);
                Assert.That(html, Does.Contain("<!DOCTYPE NETSCAPE-Bookmark-file-1>"));
                Assert.That(html, Does.Contain("https://example.com/one"));
                Assert.That(html, Does.Contain("https://example.com/two"));
                Assert.That(html, Does.Contain("https://example.com/three"));
            }
        }

        [Test]
        public async Task Get_SingleNestedFile_PreservesFolderStructure()
        {
            var (controller, session, store, cache) = CreateController();
            using (cache)
            {
                await SeedAsync(session, store, controller.HttpContext.User.GetUploadKey(),
                    Load(NestedBookmarksHtml));

                var result = await controller.Get();

                var html = Encoding.UTF8.GetString(
                    ((FileContentResult)result).FileContents);
                Assert.That(html, Does.Contain("Reading List"));
                Assert.That(html, Does.Contain("https://example.com/top"));
                Assert.That(html, Does.Contain("https://example.com/a"));
                Assert.That(html, Does.Contain("https://example.com/b"));

                // Round-trip: exported file re-loads with the same link count
                Assert.That(CountLinks(Load(html)), Is.EqualTo(3));
            }
        }

        [Test]
        public async Task Get_MultipleFiles_MergesIntoOneDownload()
        {
            var (controller, session, store, cache) = CreateController();
            using (cache)
            {
                await SeedAsync(
                    session,
                    store,
                    controller.HttpContext.User.GetUploadKey(),
                    Load(FlatBookmarksHtml),
                    Load(NestedBookmarksHtml)
                );

                var result = await controller.Get();

                var html = Encoding.UTF8.GetString(
                    ((FileContentResult)result).FileContents);
                Assert.That(html, Does.Contain("https://example.com/one"));
                Assert.That(html, Does.Contain("https://example.com/top"));
                Assert.That(html, Does.Contain("Reading List"));
                Assert.That(CountLinks(Load(html)), Is.EqualTo(6));
            }
        }

        [Test]
        public void Controller_RequiresAuthorization()
        {
            var attribute = typeof(ExportController)
                .GetCustomAttributes(typeof(AuthorizeAttribute), false)
                .Cast<AuthorizeAttribute>()
                .SingleOrDefault();

            Assert.That(attribute, Is.Not.Null);
        }

        [Test]
        public void Get_IsRoutedAsHttpGetToExport()
        {
            var method = typeof(ExportController).GetMethod("Get");
            Assert.That(method, Is.Not.Null);

            var attribute = method
                .GetCustomAttributes(typeof(HttpGetAttribute), false)
                .Cast<HttpGetAttribute>()
                .Single();

            Assert.That(attribute.Template, Is.EqualTo("Export"));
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
