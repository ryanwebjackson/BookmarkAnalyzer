using System;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;

namespace BookmarkImportClient.Web.Services
{
    // BA-69: read-through chain. Cache first for speed, SQL Server
    // second as the persistent fallback, so an upload survives a
    // cache eviction or an app restart.
    public sealed class TieredBookmarkStore : IUploadedBookmarkStore
    {
        private readonly CacheUploadedBookmarkStore _cache;
        private readonly SqlServerUploadedBookmarkStore _sqlServer;

        public TieredBookmarkStore(
            CacheUploadedBookmarkStore cache,
            SqlServerUploadedBookmarkStore sqlServer)
        {
            _cache = cache;
            _sqlServer = sqlServer;
        }

        public async Task<UploadedBookmarkData> GetAsync(
            string userId, CancellationToken cancellationToken = default)
        {
            var data = await _cache.GetAsync(userId, cancellationToken);
            if (data != null)
            {
                return data;
            }

            data = await _sqlServer.GetAsync(userId, cancellationToken);
            if (data != null)
            {
                // Backfill the cache so the next read is fast again.
                await _cache.SaveAsync(userId, data, cancellationToken);
            }

            return data;
        }

        public async Task SaveAsync(
            string userId,
            UploadedBookmarkData data,
            CancellationToken cancellationToken = default)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            // SQL first: it is the durable copy. If it fails, we do not
            // want the cache holding data that was never persisted.
            await _sqlServer.SaveAsync(userId, data, cancellationToken);
            await _cache.SaveAsync(userId, data, cancellationToken);
        }

        public async Task<bool> ExistsAsync(
            string userId, CancellationToken cancellationToken = default)
        {
            if (await _cache.ExistsAsync(userId, cancellationToken))
            {
                return true;
            }

            return await _sqlServer.ExistsAsync(userId, cancellationToken);
        }
    }
}
