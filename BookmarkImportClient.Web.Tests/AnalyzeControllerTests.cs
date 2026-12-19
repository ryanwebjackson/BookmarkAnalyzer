using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Controllers;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class AnalyzeControllerTests
    {
        private static BookmarkFolder BuildFolderWithLinks(params BookmarkLink[] links)
        {
            var root = new BookmarkFolder
            {
                Title = "Bookmarks Bar"
            };

            foreach (var link in links)
            {
                root.Add(link);
            }

            return root;
        }

        private static UploadedBookmarkData BuildUpload(params BookmarkLink[] links)
        {
            return new UploadedBookmarkData
            {
                FileNames = "bookmarks.html",
                FileSize = 1234,
                UploadedAtUtc = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc),
                BookmarkFiles = new List<BookmarkFolder>
                {
                    BuildFolderWithLinks(links)
                }
            };
        }

        private static AnalyzeController BuildController(UploadedBookmarkData? upload)
        {
            var store = new FakeUploadedBookmarkStore(upload);
            var controller = new AnalyzeController(
                store,
                new BookmarkAnalysisService(),
                new BookmarkValidator());

            var httpContext = new DefaultHttpContext();
            httpContext.Session = new TestSession();
            httpContext.Session.SetString(UploadedBookmarkStore.SessionKey, "test-key");
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };

            return controller;
        }

        [Test]
        public async Task Index_WithNoSessionKey_ReturnsEmptyViewModel()
        {
            // Arrange: no session key at all
            var controller = new AnalyzeController(
                new FakeUploadedBookmarkStore(null),
                new BookmarkAnalysisService(),
                new BookmarkValidator());

            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    Session = new TestSession()
                }
            };

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = result as ViewResult;
            Assert.That(viewResult, Is.Not.Null);
            var model = viewResult!.Model as AnalyzeViewModel;
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.HasUpload, Is.False);
            Assert.That(model.LinkCount, Is.EqualTo(0));
            Assert.That(model.DuplicateGroups, Is.Empty);
            Assert.That(model.InvalidBookmarks, Is.Empty);
        }

        [Test]
        public async Task Index_WithNoStoredUpload_ReturnsEmptyViewModel()
        {
            // Arrange: session key exists, but store returns null
            var controller = BuildController(null);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = result as ViewResult;
            Assert.That(viewResult, Is.Not.Null);
            var model = viewResult!.Model as AnalyzeViewModel;
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.HasUpload, Is.False);
        }

        [Test]
        public async Task Index_WithUpload_ReturnsCountsAndMetadata()
        {
            // Arrange
            var upload = BuildUpload(
                new BookmarkLink { Title = "Example", Url = "https://example.com" },
                new BookmarkLink { Title = "Example 2", Url = "https://example.org" }
            );
            var controller = BuildController(upload);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = result as ViewResult;
            Assert.That(viewResult, Is.Not.Null);
            var model = viewResult!.Model as AnalyzeViewModel;
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.HasUpload, Is.True);
            Assert.That(model.FileNames, Is.EqualTo("bookmarks.html"));
            Assert.That(model.FileSize, Is.EqualTo(1234));
            Assert.That(model.UploadedAtUtc, Is.EqualTo(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc)));
            Assert.That(model.LinkCount, Is.EqualTo(2));
            Assert.That(model.DuplicateCount, Is.EqualTo(0));
            Assert.That(model.InvalidCount, Is.EqualTo(0));
        }

        [Test]
        public async Task Index_WithDuplicates_GroupsThem()
        {
            // Arrange: same URL twice, different titles
            var upload = BuildUpload(
                new BookmarkLink { Title = "Example A", Url = "https://example.com" },
                new BookmarkLink { Title = "Example B", Url = "https://example.com/" }
            );
            var controller = BuildController(upload);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = result as ViewResult;
            Assert.That(viewResult, Is.Not.Null);
            var model = viewResult!.Model as AnalyzeViewModel;
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.LinkCount, Is.EqualTo(2));
            Assert.That(model.DuplicateGroups, Has.Count.EqualTo(1));
            Assert.That(model.DuplicateCount, Is.EqualTo(1));
            Assert.That(model.DuplicateGroups[0].Items, Has.Count.EqualTo(2));
        }

        [Test]
        public async Task Index_WithInvalidBookmarks_ReportsThem()
        {
            // Arrange: one valid, one missing title, one bad URL
            var upload = BuildUpload(
                new BookmarkLink { Title = "Valid", Url = "https://example.com" },
                new BookmarkLink { Title = "", Url = "https://example.org" },
                new BookmarkLink { Title = "Bad URL", Url = "not-a-url" }
            );
            var controller = BuildController(upload);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = result as ViewResult;
            Assert.That(viewResult, Is.Not.Null);
            var model = viewResult!.Model as AnalyzeViewModel;
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.LinkCount, Is.EqualTo(3));
            Assert.That(model.InvalidCount, Is.EqualTo(2));
            Assert.That(model.InvalidBookmarks, Has.Count.EqualTo(2));
            Assert.That(model.InvalidBookmarks, Has.All.Matches<InvalidBookmarkItem>(i => i.Errors.Count > 0));
        }

        [Test]
        public async Task Index_WithDates_ReturnsDateRange()
        {
            // Arrange
            var upload = BuildUpload(
                new BookmarkLink
                {
                    Title = "Old",
                    Url = "https://example.com/old",
                    Added = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)
                },
                new BookmarkLink
                {
                    Title = "New",
                    Url = "https://example.com/new",
                    Added = new DateTime(2024, 6, 15, 0, 0, 0, DateTimeKind.Utc)
                }
            );
            var controller = BuildController(upload);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = result as ViewResult;
            Assert.That(viewResult, Is.Not.Null);
            var model = viewResult!.Model as AnalyzeViewModel;
            Assert.That(model, Is.Not.Null);
            Assert.That(model!.EarliestBookmarkDate, Is.EqualTo(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            Assert.That(model.LatestBookmarkDate, Is.EqualTo(new DateTime(2024, 6, 15, 0, 0, 0, DateTimeKind.Utc)));
        }

        // Hand-written fake — no Moq needed
        private sealed class FakeUploadedBookmarkStore : IUploadedBookmarkStore
        {
            private readonly UploadedBookmarkData? _upload;

            public FakeUploadedBookmarkStore(UploadedBookmarkData? upload)
            {
                _upload = upload;
            }

            public Task<UploadedBookmarkData?> GetAsync(string key, CancellationToken cancellationToken = default)
            {
                return Task.FromResult(_upload);
            }

            public Task<string> SaveAsync(UploadedBookmarkData data, CancellationToken cancellationToken = default)
            {
                return Task.FromResult("test-key");
            }
        }

        // Minimal ISession for tests — avoids needing a real session store
        private sealed class TestSession : ISession
        {
            private readonly Dictionary<string, byte[]> _store = new();

            public bool IsAvailable => true;
            public string Id => "test-session";
            public IEnumerable<string> Keys => _store.Keys;

            public void Clear() => _store.Clear();
            public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
            public void Remove(string key) => _store.Remove(key);
            public void Set(string key, byte[] value) => _store[key] = value;
            public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value!);
        }
    }
}
