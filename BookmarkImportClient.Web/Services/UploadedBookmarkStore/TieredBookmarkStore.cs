using System;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;

namespace BookmarkImportClient.Web.Services
{
    /// <summary>
    /// BA-69: read-through chain. Cache first for speed, SQL Server
    /// second as the persistent fallback, so an upload survives a
    /// cache eviction or an app restart.
    /// </summary>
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
            string uploadId, CancellationToken cancellationToken = default)
        {
            var data = await _cache.GetAsync(uploadId, cancellationToken);
            if (data != null)
            {
                return data;
            }

            data = await _sqlServer.GetAsync(uploadId, cancellationToken);
            if (data != null)
            {
                // Backfill the cache so the next read is fast again.
                await _cache.SaveAsync(uploadId, data, cancellationToken);
            }

            return data;
        }

        public async Task SaveAsync(
            string uploadId,
            UploadedBookmarkData data,
            CancellationToken cancellationToken = default)
        {
            if (data == null)
            {
                throw new ArgumentNullException(nameof(data));
            }

            await _cache.SaveAsync(uploadId, data, cancellationToken);
            await _sqlServer.SaveAsync(uploadId, data, cancellationToken);
        }

        public async Task<bool> ExistsAsync(
            string uploadId, CancellationToken cancellationToken = default)
        {
            if (await _cache.ExistsAsync(uploadId, cancellationToken))
            {
                return true;
            }

            return await _sqlServer.ExistsAsync(uploadId, cancellationToken);
        }
    }
}
