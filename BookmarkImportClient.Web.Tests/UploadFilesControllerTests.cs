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

        // BA-69: uploads are keyed by the signed-in user's ID, not by a session key.
        // The test controller must have an authenticated user, and the stored
        // data is looked up by that same user ID.
        private static async Task<(
            IActionResult Result,
            BookmarkImportClient.Web.Models.UploadedBookmarkData Data)> PostAsync(params IFormFile[] files)
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore(cache);
            var session = new TestSession();
            var controller = new UploadFilesController(
                new NetscapeBookmarkFileLoader(),
                store
            ).WithTestUser();
            controller.ControllerContext.HttpContext.Session = session;
            var result = await controller.Post(files.ToList());
            var key = TestUserHelper.TestUserId;
            var data = await store.GetAsync(key);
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
        public async Task Get_ReturnsOnlyTheSignedInUsersUpload()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore(cache);
            UploadFilesController ControllerFor(string userId) =>
                new(new NetscapeBookmarkFileLoader(), store)
                {
                    ControllerContext = new ControllerContext
                    {
                        HttpContext = new DefaultHttpContext { User = TestUser.WithId(userId) }
                    }
                };

            await ControllerFor("user-1").Post(new List<IFormFile> { CreateFormFile(FlatBookmarksHtml, "flat.html") });

            // A new request with no session still finds the upload by user ID
            var owner = (ViewResult)await ControllerFor("user-1").Get();
            var other = await ControllerFor("user-2").Get();

            Assert.That(owner.ViewName, Is.EqualTo("Read"));
            Assert.That(other, Is.TypeOf<RedirectToActionResult>());
        }

        [TestCase(false, "first.html")]
        [TestCase(true, "second.html")]
        public async Task Post_WithExistingUpload_ReplacesItOnlyWhenConfirmed(bool replaceExisting, string expectedFile)
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore(cache);
            var controller = new UploadFilesController(new NetscapeBookmarkFileLoader(), store)
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext { User = TestUser.WithId("user-1") }
                }
            };

            await controller.Post(new List<IFormFile> { CreateFormFile(FlatBookmarksHtml, "first.html") });
            await controller.Post(
                new List<IFormFile> { CreateFormFile(NestedBookmarksHtml, "second.html") },
                replaceExisting);

            Assert.That((await store.GetAsync("user-1")).FileNames, Is.EqualTo(expectedFile));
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

        // BA-69: the cache is keyed by user ID, so one account's upload
        // must never overwrite or leak into another account's.
        [Test]
        public async Task Post_TwoUsers_UploadsDoNotLeakBetweenAccounts()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore(cache);

            var controllerA = new UploadFilesController(
                new NetscapeBookmarkFileLoader(),
                store
            ).WithTestUser("user-a");
            controllerA.ControllerContext.HttpContext.Session = new TestSession();

            var controllerB = new UploadFilesController(
                new NetscapeBookmarkFileLoader(),
                store
            ).WithTestUser("user-b");
            controllerB.ControllerContext.HttpContext.Session = new TestSession();

            await controllerA.Post(new List<IFormFile>
            {
                CreateFormFile(FlatBookmarksHtml, "a-bookmarks.html")
            });

            await controllerB.Post(new List<IFormFile>
            {
                CreateFormFile(NestedBookmarksHtml, "b-bookmarks.html")
            });

            var dataA = await store.GetAsync("user-a");
            var dataB = await store.GetAsync("user-b");

            Assert.That(dataA, Is.Not.Null);
            Assert.That(dataB, Is.Not.Null);
            Assert.That(dataA.FileNames, Is.EqualTo("a-bookmarks.html"));
            Assert.That(dataB.FileNames, Is.EqualTo("b-bookmarks.html"));
            Assert.That(new BookmarkAnalysisService().Analyze(dataA.BookmarkFiles).LinkCount, Is.EqualTo(3));
            Assert.That(new BookmarkAnalysisService().Analyze(dataB.BookmarkFiles).LinkCount, Is.EqualTo(3));
        }

        // Negative case: a null entry should be impossible to store.
        // Without this guard, ExistsAsync would return true while
        // GetAsync returned null for the same key.
        [Test]
        public void SaveAsync_NullData_Throws()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore(cache);

            Assert.ThrowsAsync<ArgumentNullException>(
                async () => await store.SaveAsync(TestUserHelper.TestUserId, null));
        }

        // --- Get tests ---

        private static (UploadFilesController Controller,
            BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore Store,
            MemoryCache Cache) CreateGetController()
        {
            var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore(cache);
            var controller = new UploadFilesController(
                new NetscapeBookmarkFileLoader(),
                store
            ).WithTestUser();
            controller.ControllerContext.HttpContext.Session = new TestSession();
            return (controller, store, cache);
        }

        // Expected final behavior: check the cache, then the more persistent
        // data store, and only redirect to Home if no data at all is found.
        // Disabled until that persistent store fallback is implemented.
        [Test]
        [Ignore("BA-69: persistent store fallback not implemented yet. " +
                "Re-enable when Get checks the persistent store before redirecting.")]
        public async Task Get_NoUploadForUser_RedirectsToHome()
        {
            var (controller, _, cache) = CreateGetController();
            using (cache)
            {
                var result = await controller.Get();

                Assert.That(result, Is.TypeOf<RedirectToActionResult>());
                Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
                Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
            }
        }

        // Negative case: an entry exists for the user key but holds no data.
        // This should not happen, but if it does, it should be treated like
        // no upload at all rather than crashing.
        // Disabled for the same reason as the test above.
        //
        // CONFLICT: SaveAsync_NullData_Throws is enabled, but this test calls
        // SaveAsync(..., null) to set up its state. Once the null guard is
        // added to CacheUploadedBookmarkStore.SaveAsync, that setup will throw
        // when this test is re-enabled. At that point, either write null
        // directly into the cache to simulate the corrupt entry, or drop this
        // test as impossible by construction.
        [Test]
        [Ignore("BA-69: persistent store fallback not implemented yet. " +
                "Re-enable with Get_NoUploadForUser_RedirectsToHome.")]
        public async Task Get_UploadEntryExistsButDataIsNull_RedirectsToHome()
        {
            var (controller, store, cache) = CreateGetController();
            using (cache)
            {
                await store.SaveAsync(TestUserHelper.TestUserId, null);

                var result = await controller.Get();

                Assert.That(result, Is.TypeOf<RedirectToActionResult>());
                Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
                Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
            }
        }

        [Test]
        public async Task Get_WithUploadedData_ReturnsReadViewWithThatData()
        {
            var (controller, store, cache) = CreateGetController();
            using (cache)
            {
                var expected = new BookmarkImportClient.Web.Models.UploadedBookmarkData
                {
                    FileNames = "bookmarks.html",
                    FileSize = 1234,
                    UploadedAtUtc = System.DateTimeOffset.UtcNow,
                    BookmarkFiles = new List<BookmarksManager.BookmarkFolder>()
                };
                await store.SaveAsync(TestUserHelper.TestUserId, expected);

                var result = await controller.Get();

                Assert.That(result, Is.TypeOf<ViewResult>());
                Assert.That(((ViewResult)result).ViewName, Is.EqualTo("Read"));
                Assert.That(((ViewResult)result).Model, Is.SameAs(expected));
            }
        }

        [Test]
        public async Task Get_AfterPost_ReturnsReadViewWithPostedData()
        {
            // Post then Get, same user + store. Session is irrelevant now.
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var store = new BookmarkImportClient.Web.Services.CacheUploadedBookmarkStore(cache);
            var controller = new UploadFilesController(
                new NetscapeBookmarkFileLoader(),
                store
            ).WithTestUser();
            controller.ControllerContext.HttpContext.Session = new TestSession();

            var postResult = await controller.Post(new List<IFormFile>
            {
                CreateFormFile(FlatBookmarksHtml, "bookmarks.html")
            });
            Assert.That(postResult, Is.TypeOf<RedirectToActionResult>());

            var getResult = await controller.Get();

            Assert.That(getResult, Is.TypeOf<ViewResult>());
            Assert.That(((ViewResult)getResult).ViewName, Is.EqualTo("Read"));
            var data = (BookmarkImportClient.Web.Models.UploadedBookmarkData)((ViewResult)getResult).Model;
            Assert.That(data.FileNames, Is.EqualTo("bookmarks.html"));
            Assert.That(new BookmarkAnalysisService().Analyze(data.BookmarkFiles).LinkCount, Is.EqualTo(3));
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
