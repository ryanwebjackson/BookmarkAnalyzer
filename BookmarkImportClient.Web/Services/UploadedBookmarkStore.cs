using System;
using BookmarkImportClient.Web.Models;
using Microsoft.Extensions.Caching.Memory;

namespace BookmarkImportClient.Web.Services
{
    public sealed class UploadedBookmarkStore
    {
        public const string SessionKey = "LatestBookmarkUpload";
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(30);
        private readonly IMemoryCache _cache;

        public UploadedBookmarkStore(IMemoryCache cache)
        {
            _cache = cache;
        }

        public void Save(string uploadId, UploadedBookmarkData data)
        {
            _cache.Set(GetCacheKey(uploadId), data, CacheLifetime);
        }

        public bool TryGet(string uploadId, out UploadedBookmarkData data)
        {
            return _cache.TryGetValue(GetCacheKey(uploadId), out data);
        }

        private static string GetCacheKey(string uploadId) => $"uploaded-bookmarks:{uploadId}";
    }
}
