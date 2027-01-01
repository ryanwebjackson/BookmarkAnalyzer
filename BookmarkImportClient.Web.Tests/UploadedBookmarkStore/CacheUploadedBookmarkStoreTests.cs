
using System;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using Microsoft.Extensions.Caching.Memory;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests.UploadedBookmarkStore
{
    [TestFixture]
    public class CacheUploadedBookmarkStoreTests
    {
        private IMemoryCache _cache = null!;
        private CacheUploadedBookmarkStore _store = null!;

        [SetUp]
        public void SetUp()
        {
            // Use a real MemoryCache — no mocking needed, it's fast and in-memory.
            _cache = new MemoryCache(new MemoryCacheOptions());
            _store = new CacheUploadedBookmarkStore(_cache);
        }

        [TearDown]
        public void TearDown()
        {
            _cache.Dispose();
        }

        /// <summary>
        /// Behavior: <see cref="CacheUploadedBookmarkStore.SaveAsync"/> stores data under
        /// <c>uploaded-bookmarks:{uploadId}</c> for 30 minutes.
        /// Assumption: Save + Get with the same uploadId round-trips the same instance.
        /// </summary>
        [Test]
        public async Task SaveAsync_ThenGetAsync_ReturnsSameData()
        {
            var data = new UploadedBookmarkData();
            const string uploadId = "upload-123";

            await _store.SaveAsync(uploadId, data);
            var result = await _store.GetAsync(uploadId);

            Assert.That(result, Is.SameAs(data));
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
            var first = new UploadedBookmarkData();
            var second = new UploadedBookmarkData();

            await _store.SaveAsync("id-1", first);
            await _store.SaveAsync("id-2", second);

            Assert.That(await _store.GetAsync("id-1"), Is.SameAs(first));
            Assert.That(await _store.GetAsync("id-2"), Is.SameAs(second));
        }

        [Test]
        public async Task SaveAsync_WhenCalledTwiceForSameId_OverwritesPrevious()
        {
            var first = new UploadedBookmarkData();
            var second = new UploadedBookmarkData();

            await _store.SaveAsync("id-1", first);
            await _store.SaveAsync("id-1", second);

            Assert.That(await _store.GetAsync("id-1"), Is.SameAs(second));
        }

        [Test]
        public void SaveAsync_WhenCancellationRequested_ThrowsOperationCanceledException()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.ThrowsAsync<OperationCanceledException>(() =>
                _store.SaveAsync("id-1", new UploadedBookmarkData(), cts.Token));
        }

        [Test]
        public void GetAsync_WhenCancellationRequested_ThrowsOperationCanceledException()
        {
            using var cts = new CancellationTokenSource();
            cts.Cancel();

            Assert.ThrowsAsync<OperationCanceledException>(() =>
                _store.GetAsync("id-1", cts.Token));
        }
    }
}
