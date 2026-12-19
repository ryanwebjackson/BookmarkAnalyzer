using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Controllers;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace BookmarkImportClient.Web.Tests
{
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

        private static AnalyzeController BuildController(
            UploadedBookmarkData? upload,
            out Mock<IUploadedBookmarkStore> storeMock)
        {
            storeMock = new Mock<IUploadedBookmarkStore>();

            // Session holds the key; store returns the upload for that key
            storeMock
                .Setup(s => s.GetAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(upload);

            var analysisService = new BookmarkAnalysisService();
            var validator = new BookmarkValidator();

            var controller = new AnalyzeController(storeMock.Object, analysisService, validator);

            var httpContext = new DefaultHttpContext();
            httpContext.Session = new TestSession();
            httpContext.Session.SetString(UploadedBookmarkStore.SessionKey, "test-key");
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = httpContext
            };

            return controller;
        }

        [Fact]
        public async Task Index_WithNoSessionKey_ReturnsEmptyViewModel()
        {
            // Arrange: no session key at all
            var storeMock = new Mock<IUploadedBookmarkStore>();
            var controller = new AnalyzeController(
                storeMock.Object,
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
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<AnalyzeViewModel>(viewResult.Model);
            Assert.False(model.HasUpload);
            Assert.Equal(0, model.LinkCount);
            Assert.Empty(model.DuplicateGroups);
            Assert.Empty(model.InvalidBookmarks);
        }

        [Fact]
        public async Task Index_WithNoStoredUpload_ReturnsEmptyViewModel()
        {
            // Arrange: session key exists, but store returns null
            var controller = BuildController(null, out _);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<AnalyzeViewModel>(viewResult.Model);
            Assert.False(model.HasUpload);
        }

        [Fact]
        public async Task Index_WithUpload_ReturnsCountsAndMetadata()
        {
            // Arrange
            var upload = BuildUpload(
                new BookmarkLink { Title = "Example", Url = "https://example.com" },
                new BookmarkLink { Title = "Example 2", Url = "https://example.org" }
            );
            var controller = BuildController(upload, out _);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<AnalyzeViewModel>(viewResult.Model);
            Assert.True(model.HasUpload);
            Assert.Equal("bookmarks.html", model.FileNames);
            Assert.Equal(1234, model.FileSize);
            Assert.Equal(new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc), model.UploadedAtUtc);
            Assert.Equal(2, model.LinkCount);
            Assert.Equal(0, model.DuplicateCount);
            Assert.Equal(0, model.InvalidCount);
        }

        [Fact]
        public async Task Index_WithDuplicates_GroupsThem()
        {
            // Arrange: same URL twice, different titles
            var upload = BuildUpload(
                new BookmarkLink { Title = "Example A", Url = "https://example.com" },
                new BookmarkLink { Title = "Example B", Url = "https://example.com/" }
            );
            var controller = BuildController(upload, out _);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<AnalyzeViewModel>(viewResult.Model);
            Assert.Equal(2, model.LinkCount);
            Assert.Single(model.DuplicateGroups);
            Assert.Equal(1, model.DuplicateCount);
            Assert.Equal(2, model.DuplicateGroups[0].Items.Count);
        }

        [Fact]
        public async Task Index_WithInvalidBookmarks_ReportsThem()
        {
            // Arrange: one valid, one missing title, one bad URL
            var upload = BuildUpload(
                new BookmarkLink { Title = "Valid", Url = "https://example.com" },
                new BookmarkLink { Title = "", Url = "https://example.org" },
                new BookmarkLink { Title = "Bad URL", Url = "not-a-url" }
            );
            var controller = BuildController(upload, out _);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<AnalyzeViewModel>(viewResult.Model);
            Assert.Equal(3, model.LinkCount);
            Assert.Equal(2, model.InvalidCount);
            Assert.Equal(2, model.InvalidBookmarks.Count);
            Assert.All(model.InvalidBookmarks, item => Assert.NotEmpty(item.Errors));
        }

        [Fact]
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
            var controller = BuildController(upload, out _);

            // Act
            var result = await controller.Index();

            // Assert
            var viewResult = Assert.IsType<ViewResult>(result);
            var model = Assert.IsType<AnalyzeViewModel>(viewResult.Model);
            Assert.Equal(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), model.EarliestBookmarkDate);
            Assert.Equal(new DateTime(2024, 6, 15, 0, 0, 0, DateTimeKind.Utc), model.LatestBookmarkDate);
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
