using System;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using Microsoft.Extensions.Caching.Memory;

namespace BookmarkImportClient.Web.Services
{
    public interface IUploadedBookmarkStore
    {
        Task SaveAsync(string uploadId, UploadedBookmarkData data, CancellationToken cancellationToken = default);

        Task<UploadedBookmarkData> GetAsync(string uploadId, CancellationToken cancellationToken = default);
    }

    public sealed class UploadedBookmarkStore : IUploadedBookmarkStore
    {
        public const string SessionKey = "LatestBookmarkUpload";
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(30);
        private readonly IMemoryCache _cache;

        public UploadedBookmarkStore(IMemoryCache cache)
        {
            _cache = cache;
        }

        public Task SaveAsync(string uploadId, UploadedBookmarkData data, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _cache.Set(GetCacheKey(uploadId), data, CacheLifetime);
            return Task.CompletedTask;
        }

        public Task<UploadedBookmarkData> GetAsync(string uploadId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _cache.TryGetValue(GetCacheKey(uploadId), out UploadedBookmarkData data);
            return Task.FromResult(data);
        }

        private static string GetCacheKey(string uploadId) => $"uploaded-bookmarks:{uploadId}";
    }
}
