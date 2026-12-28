using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Controllers;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests;

[TestFixture]
public class BookmarksControllerTests
{
    private const string SessionKeyValue = "test-key";

    #region  ---- helpers ----

    private static BookmarkLink Link(string title, string url, string description = "") =>
        new BookmarkLink { Title = title, Url = url, Description = description };

    private static UploadedBookmarkData Upload(params BookmarkFolder[] files) =>
        new UploadedBookmarkData
        {
            FileNames = "bookmarks.html",
            FileSize = 1234,
            BookmarkFiles = files
        };

    private static BookmarksController CreateController(
        RecordingStore store,
        bool withSessionKey = true,
        bool withUploadKey = true)
    {
        var httpContext = new DefaultHttpContext { Session = new TestSession() };
        if (withSessionKey)
        {
            httpContext.Session.SetString(Constants.SessionKey, SessionKeyValue);
        }
        if (withUploadKey)
        {
            httpContext.User = TestUserHelper.CreateUser();
        }
        return new BookmarksController(store, new BookmarkValidator())
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
            TempData = new TempDataDictionary(httpContext, new NullTempDataProvider())
        };
    }

    private static async Task<BrowseViewModel> BrowseAsync(BookmarksController controller)
    {
        var result = await controller.Browse();
        Assert.That(result, Is.TypeOf<ViewResult>());
        return (BrowseViewModel)((ViewResult)result).Model;
    }

    private static async Task<IActionResult> BrowseAsyncNoUploadKey(BookmarksController controller)
    {
        var result = await controller.Browse();
        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        return result;
    }

    private static void AssertRedirectsToBrowse(IActionResult result)
    {
        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Browse"));
    }

    #endregion

    #region ---- Browse ----

    /// <summary>
    /// 28 Dec 2026:
    /// If no logged-in user exists, saving data to a bookmark data store
    /// is not possible, given the current overall design of the application.
    /// </summary>
    [Test]
    public async Task Browse_WithNoUploadKey_RedirectsToLogin()
    {
        var store = new RecordingStore(Upload());
        var controller = CreateController(store, withUploadKey: false);
        var result = await BrowseAsyncNoUploadKey(controller);
        Assert.IsNotNull(result);
    }

    [Test]
    public async Task Browse_WhenStoreHasNoUpload_ReturnsEmptyModel()
    {
        var controller = CreateController(new RecordingStore(null));

        var model = await BrowseAsync(controller);

        Assert.That(model.HasUpload, Is.False);
        Assert.That(model.Folders, Is.Empty);
    }

    [Test]
    public async Task Browse_LoadsTheUploadUsingTheKey()
    {
        var store = new RecordingStore(Upload(new BookmarkFolder { Title = "Root" }));
        var controller = CreateController(store);

        await BrowseAsync(controller);

        Assert.AreEqual(store.LastRequestedKey, controller.HttpContext.User.GetUploadKey());
    }

    [Test]
    public async Task Browse_WithUpload_ListsEveryLinkWithItsFolder()
    {
        var added = new DateTime(2024, 6, 15, 0, 0, 0, DateTimeKind.Utc);
        var root = new BookmarkFolder { Title = "Bookmarks Bar" };
        root.Add(new BookmarkLink { Title = "A", Url = "https://a.example", Description = "About A", Added = added });
        var news = new BookmarkFolder { Title = "News" };
        root.Add(news);
        news.Add(Link("B", "https://b.example"));
        var controller = CreateController(new RecordingStore(Upload(root)));

        var model = await BrowseAsync(controller);

        Assert.That(model.HasUpload, Is.True);
        Assert.That(model.FileNames, Is.EqualTo("bookmarks.html"));
        Assert.That(model.Bookmarks, Has.Count.EqualTo(2));

        var a = model.Bookmarks.Single(b => b.Title == "A");
        Assert.That(a.Url, Is.EqualTo("https://a.example"));
        Assert.That(a.Description, Is.EqualTo("About A"));
        Assert.That(a.Added, Is.EqualTo(added));
        Assert.That(a.FolderKey, Is.EqualTo("0:"));
        Assert.That(a.FolderPath, Is.EqualTo("Bookmarks Bar"));

        var b = model.Bookmarks.Single(x => x.Title == "B");
        Assert.That(b.FolderKey, Is.EqualTo("0:1/"));
        Assert.That(b.FolderPath, Is.EqualTo("Bookmarks Bar / News"));
    }

    [Test]
    public async Task Browse_ListsEveryFolderAsAMoveTarget()
    {
        var root = new BookmarkFolder { Title = "Root" };
        root.Add(Link("A", "https://a.example"));
        root.Add(new BookmarkFolder { Title = "Sub" });
        var controller = CreateController(new RecordingStore(Upload(root)));

        var model = await BrowseAsync(controller);

        Assert.That(model.Folders.Select(f => f.Key), Is.EquivalentTo(new[] { "0:", "0:1/" }));
        Assert.That(model.Folders.Single(f => f.Key == "0:1/").Path, Is.EqualTo("Root / Sub"));
    }

    [Test]
    public async Task Browse_WithMultipleFiles_NumbersFilesAndFolders()
    {
        var first = new BookmarkFolder { Title = "First" };
        first.Add(Link("One", "https://one.example"));
        var second = new BookmarkFolder { Title = "Second" };
        second.Add(Link("Two", "https://two.example"));
        var controller = CreateController(new RecordingStore(Upload(first, second)));

        var model = await BrowseAsync(controller);

        Assert.That(model.Bookmarks.Single(b => b.Title == "One").FileIndex, Is.EqualTo(0));
        Assert.That(model.Bookmarks.Single(b => b.Title == "Two").FileIndex, Is.EqualTo(1));
        Assert.That(model.Folders.Select(f => f.Key), Is.EquivalentTo(new[] { "0:", "1:" }));
        Assert.That(model.Folders.Single(f => f.Key == "1:").FileIndex, Is.EqualTo(1));
    }

    #endregion

    #region ---- Update ----

    [Test]
    public async Task Update_WithNoSessionKey_RedirectsWithoutSaving()
    {
        var store = new RecordingStore(Upload(new BookmarkFolder { Title = "Root" }));
        var controller = CreateController(store, withSessionKey: false);

        var result = await controller.Update(0, 0, "T", "https://x.example", "", "0:");

        AssertRedirectsToBrowse(result);
        Assert.That(store.SaveCount, Is.EqualTo(0));
    }

    [Test]
    public async Task Update_WhenStoreHasNoUpload_RedirectsWithoutSaving()
    {
        var store = new RecordingStore(null);
        var controller = CreateController(store);

        var result = await controller.Update(0, 0, "T", "https://x.example", "", "0:");

        AssertRedirectsToBrowse(result);
        Assert.That(store.SaveCount, Is.EqualTo(0));
    }

    [TestCase(5, 0)]
    [TestCase(-1, 0)]
    [TestCase(0, 5)]
    [TestCase(0, -1)]
    public async Task Update_WithOutOfRangeIndexes_RedirectsWithoutChangingAnything(int fileIndex, int linkIndex)
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("Original", "https://original.example");
        root.Add(link);
        var store = new RecordingStore(Upload(root));
        var controller = CreateController(store);

        var result = await controller.Update(fileIndex, linkIndex, "Changed", "https://changed.example", "", "0:");

        AssertRedirectsToBrowse(result);
        Assert.That(store.SaveCount, Is.EqualTo(0));
        Assert.That(link.Title, Is.EqualTo("Original"));
        Assert.That(link.Url, Is.EqualTo("https://original.example"));
    }

    [Test]
    public async Task Update_WithBlankTitle_ReportsErrorAndDoesNotSave()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("Original", "https://original.example");
        root.Add(link);
        var store = new RecordingStore(Upload(root));
        var controller = CreateController(store);

        var result = await controller.Update(0, 0, "   ", "https://changed.example", "", "0:");

        AssertRedirectsToBrowse(result);
        Assert.That((string)controller.TempData["Error"], Does.Contain("Title is required."));
        Assert.That(store.SaveCount, Is.EqualTo(0));
        Assert.That(link.Title, Is.EqualTo("Original"));
    }

    [Test]
    public async Task Update_WithInvalidUrl_ReportsErrorAndDoesNotSave()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("Original", "https://original.example");
        root.Add(link);
        var store = new RecordingStore(Upload(root));
        var controller = CreateController(store);

        var result = await controller.Update(0, 0, "Changed", "ftp://changed.example", "", "0:");

        AssertRedirectsToBrowse(result);
        Assert.That((string)controller.TempData["Error"], Does.Contain("valid http:// or https:// URL"));
        Assert.That(store.SaveCount, Is.EqualTo(0));
        Assert.That(link.Url, Is.EqualTo("https://original.example"));
    }

    [Test]
    public async Task Update_WithValidInput_SavesTrimmedValuesAndReportsSuccess()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("Original", "https://original.example", "old note");
        root.Add(link);
        var store = new RecordingStore(Upload(root));
        var controller = CreateController(store);

        var result = await controller.Update(
            0,
            0,
            "  New title  ",
            "  https://new.example/page  ",
            "  new note  ",
            "0:"
        );

        AssertRedirectsToBrowse(result);
        Assert.That(link.Title, Is.EqualTo("New title"));
        Assert.That(link.Url, Is.EqualTo("https://new.example/page"));
        Assert.That(link.Description, Is.EqualTo("new note"));
        Assert.That(store.SaveCount, Is.EqualTo(1));
        Assert.AreEqual(store.LastRequestedKey, controller.HttpContext.User.GetUploadKey());
        Assert.That(controller.TempData["Message"], Is.EqualTo("Bookmark saved."));
        Assert.That(controller.TempData.ContainsKey("Error"), Is.False);
    }

    [Test]
    public async Task Update_WithNullDescription_StoresEmptyDescription()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("Original", "https://original.example", "old note");
        root.Add(link);
        var controller = CreateController(new RecordingStore(Upload(root)));

        await controller.Update(0, 0, "Original", "https://original.example", null, "0:");

        Assert.That(link.Description, Is.EqualTo(string.Empty));
    }

    [Test]
    public async Task Update_TargetsTheLinkInTheRequestedFile()
    {
        var first = new BookmarkFolder { Title = "First" };
        var inFirst = Link("In first", "https://first.example");
        first.Add(inFirst);
        var second = new BookmarkFolder { Title = "Second" };
        var inSecond = Link("In second", "https://second.example");
        second.Add(inSecond);
        var controller = CreateController(new RecordingStore(Upload(first, second)));

        await controller.Update(1, 0, "Edited", "https://edited.example", "", "1:");

        Assert.That(inSecond.Title, Is.EqualTo("Edited"));
        Assert.That(inFirst.Title, Is.EqualTo("In first"));
    }

    [Test]
    public async Task Update_UsingIndexesFromBrowse_EditsTheSameLink()
    {
        // Browse and Update must agree on what a link index means, even with nested folders.
        var root = new BookmarkFolder { Title = "Root" };
        var a = Link("A", "https://a.example");
        root.Add(a);
        var sub = new BookmarkFolder { Title = "Sub" };
        root.Add(sub);
        var b = Link("B", "https://b.example");
        sub.Add(b);
        var controller = CreateController(new RecordingStore(Upload(root)));
        var item = (await BrowseAsync(controller)).Bookmarks.Single(x => x.Title == "B");

        await controller.Update(item.FileIndex, item.LinkIndex, "B edited", "https://b.example/edited", "", item.FolderKey);

        Assert.That(b.Title, Is.EqualTo("B edited"));
        Assert.That(a.Title, Is.EqualTo("A"));
    }

    [Test]
    public async Task Update_WithDifferentTargetFolder_MovesTheLink()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("A", "https://a.example");
        root.Add(link);
        var sub = new BookmarkFolder { Title = "Sub" };
        root.Add(sub);
        var controller = CreateController(new RecordingStore(Upload(root)));

        await controller.Update(0, 0, "A", "https://a.example", "", "0:1/");

        Assert.That(sub.Contains(link), Is.True);
        Assert.That(root.Contains(link), Is.False);
    }

    [Test]
    public async Task Update_WithRootAsTarget_MovesALinkOutOfASubfolder()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var sub = new BookmarkFolder { Title = "Sub" };
        root.Add(sub);
        var link = Link("A", "https://a.example");
        sub.Add(link);
        var controller = CreateController(new RecordingStore(Upload(root)));

        await controller.Update(0, 0, "A", "https://a.example", "", "0:");

        Assert.That(root.Contains(link), Is.True);
        Assert.That(sub.Contains(link), Is.False);
    }

    [Test]
    public async Task Update_WithSameFolderAsTarget_KeepsTheLinkInPlace()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("A", "https://a.example");
        root.Add(link);
        var controller = CreateController(new RecordingStore(Upload(root)));

        await controller.Update(0, 0, "A edited", "https://a.example", "", "0:");

        Assert.That(root.Contains(link), Is.True);
        Assert.That(root.Count, Is.EqualTo(1));
    }

    [Test]
    public async Task Update_WithUnknownTargetFolder_SavesEditsButDoesNotMoveTheLink()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var link = Link("A", "https://a.example");
        root.Add(link);
        var store = new RecordingStore(Upload(root));
        var controller = CreateController(store);

        await controller.Update(0, 0, "A edited", "https://a.example", "", "0:9/");

        Assert.That(link.Title, Is.EqualTo("A edited"));
        Assert.That(root.Contains(link), Is.True);
        Assert.That(store.SaveCount, Is.EqualTo(1));
    }

    #endregion

    #region ---- Delete ----

    [Test]
    public async Task Delete_WithNoSessionKey_RedirectsWithoutSaving()
    {
        var store = new RecordingStore(Upload(new BookmarkFolder { Title = "Root" }));
        var controller = CreateController(store, withSessionKey: false);

        var result = await controller.Delete(0, 0);

        AssertRedirectsToBrowse(result);
        Assert.That(store.SaveCount, Is.EqualTo(0));
    }

    [Test]
    public async Task Delete_WhenStoreHasNoUpload_RedirectsWithoutSaving()
    {
        var store = new RecordingStore(null);
        var controller = CreateController(store);

        var result = await controller.Delete(0, 0);

        AssertRedirectsToBrowse(result);
        Assert.That(store.SaveCount, Is.EqualTo(0));
    }

    [TestCase(5, 0)]
    [TestCase(0, 5)]
    [TestCase(-1, 0)]
    [TestCase(0, -1)]
    public async Task Delete_WithOutOfRangeIndexes_ChangesNothing(int fileIndex, int linkIndex)
    {
        var root = new BookmarkFolder { Title = "Root" };
        root.Add(Link("A", "https://a.example"));
        var store = new RecordingStore(Upload(root));
        var controller = CreateController(store);

        var result = await controller.Delete(fileIndex, linkIndex);

        AssertRedirectsToBrowse(result);
        Assert.That(root.Count, Is.EqualTo(1));
        Assert.That(store.SaveCount, Is.EqualTo(0));
        Assert.That(controller.TempData.ContainsKey("Message"), Is.False);
    }

    [Test]
    public async Task Delete_RemovesTheLinkSavesAndReportsSuccess()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var doomed = Link("Doomed", "https://doomed.example");
        var kept = Link("Kept", "https://kept.example");
        root.Add(doomed);
        root.Add(kept);
        var store = new RecordingStore(Upload(root));
        var controller = CreateController(store);

        var result = await controller.Delete(0, 0);

        AssertRedirectsToBrowse(result);
        Assert.That(root.Contains(doomed), Is.False);
        Assert.That(root.Contains(kept), Is.True);
        Assert.That(store.SaveCount, Is.EqualTo(1));
        Assert.AreEqual(store.LastRequestedKey, controller.HttpContext.User.GetUploadKey());
        Assert.That(controller.TempData["Message"], Is.EqualTo("Bookmark deleted."));
    }

    [Test]
    public async Task Delete_RemovesALinkFromANestedFolder()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var sub = new BookmarkFolder { Title = "Sub" };
        root.Add(sub);
        var nested = Link("Nested", "https://nested.example");
        sub.Add(nested);
        var controller = CreateController(new RecordingStore(Upload(root)));

        await controller.Delete(0, 0);

        Assert.That(sub.Contains(nested), Is.False);
        Assert.That(root.Contains(sub), Is.True);
    }

    [Test]
    public async Task Delete_UsingIndexesFromBrowse_RemovesTheSameLink()
    {
        var root = new BookmarkFolder { Title = "Root" };
        var a = Link("A", "https://a.example");
        root.Add(a);
        var sub = new BookmarkFolder { Title = "Sub" };
        root.Add(sub);
        var b = Link("B", "https://b.example");
        sub.Add(b);
        var controller = CreateController(new RecordingStore(Upload(root)));
        var item = (await BrowseAsync(controller)).Bookmarks.Single(x => x.Title == "B");

        await controller.Delete(item.FileIndex, item.LinkIndex);

        Assert.That(sub.Contains(b), Is.False);
        Assert.That(root.Contains(a), Is.True);
    }

    #endregion

    #region ---- Routing and anti-forgery ----

    [Test]
    public void Browse_IsRoutedAsHttpGetToBookmarksBrowse()
    {
        var attribute = typeof(BookmarksController).GetMethod("Browse")
            .GetCustomAttribute<HttpGetAttribute>();

        Assert.That(attribute, Is.Not.Null);
        Assert.That(attribute.Template, Is.EqualTo("Bookmarks/Browse"));
    }

    [TestCase("Update", "Bookmarks/Update")]
    [TestCase("Delete", "Bookmarks/Delete")]
    public void StateChangingActions_ArePostOnlyAndRequireAntiForgeryToken(string actionName, string route)
    {
        var method = typeof(BookmarksController).GetMethod(actionName);

        var post = method.GetCustomAttribute<HttpPostAttribute>();
        Assert.That(post, Is.Not.Null);
        Assert.That(post.Template, Is.EqualTo(route));
        Assert.That(method.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>(), Is.Not.Null);
    }

    #endregion

    #region ---- test doubles ----

    // Hand-written fake that records what the controller asked of the store.
    private sealed class RecordingStore : IUploadedBookmarkStore
    {
        private readonly UploadedBookmarkData _upload;

        public RecordingStore(UploadedBookmarkData upload)
        {
            _upload = upload;
        }

        public int SaveCount { get; private set; }
        public string LastSavedKey { get; private set; }
        public string LastRequestedKey { get; private set; }

        public Task<bool> ExistsAsync(string uploadId, CancellationToken cancellationToken = default)
        {
            if (SaveCount > 0 || _upload is not null)
            {
                LastRequestedKey = uploadId;
                return Task.FromResult(true);
            }
            else
            {
                return Task.FromResult(false);
            }
        }

        public Task<UploadedBookmarkData> GetAsync(string uploadId, CancellationToken cancellationToken = default)
        {
            LastRequestedKey = uploadId;
            return Task.FromResult(_upload);
        }

        public Task SaveAsync(string uploadId, UploadedBookmarkData data, CancellationToken cancellationToken = default)
        {
            SaveCount++;
            LastSavedKey = uploadId;
            return Task.CompletedTask;
        }

    }

    private sealed class NullTempDataProvider : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values)
        {
        }
    }

    private sealed class TestSession : ISession
    {
        private readonly Dictionary<string, byte[]> _values = new();

        public string Id => "test-session";
        public bool IsAvailable => true;
        public IEnumerable<string> Keys => _values.Keys;

        public void Clear() => _values.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _values.Remove(key);
        public void Set(string key, byte[] value) => _values[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _values.TryGetValue(key, out value);
    }

    #endregion
}
