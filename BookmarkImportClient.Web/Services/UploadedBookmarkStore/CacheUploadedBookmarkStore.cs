using System;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using Microsoft.Extensions.Caching.Memory;

namespace BookmarkImportClient.Web.Services
{

    public interface ICacheUploadedBookmarkStore : IUploadedBookmarkStore {}

    public sealed class CacheUploadedBookmarkStore : ICacheUploadedBookmarkStore
    {
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(30);
        private readonly IMemoryCache _cache;

        public CacheUploadedBookmarkStore(IMemoryCache cache)
        {
            _cache = cache;
        }

        public Task SaveAsync(string uploadId, UploadedBookmarkData data, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }
            _cache.Set(GetCacheKey(uploadId), data, CacheLifetime);
            return Task.CompletedTask;
        }

        public Task<UploadedBookmarkData> GetAsync(string uploadId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _cache.TryGetValue(GetCacheKey(uploadId), out UploadedBookmarkData data);
            return Task.FromResult(data);
        }

        public Task<bool> ExistsAsync(string uploadId, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(_cache.TryGetValue(GetCacheKey(uploadId), out _));
        }

        private static string GetCacheKey(string uploadId) => $"uploaded-bookmarks:{uploadId}";
    }
}
