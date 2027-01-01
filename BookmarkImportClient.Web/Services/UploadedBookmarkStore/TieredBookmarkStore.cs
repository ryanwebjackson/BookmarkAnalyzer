using System;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services.UploadedBookmarkStore;

namespace BookmarkImportClient.Web.Services
{
    /// <summary>
    /// BA-69: read-through chain. Cache first for speed, SQL Server
    /// second as the persistent fallback, so an upload survives a
    /// cache eviction or an app restart.
    /// BA-85: FileUploadedBookmarkStore added to add as a backup persistent store.
    /// This class (TieredBookmarkStore) will manage them:
    /// Current design: If SQL database isn't accessible, write to the file.
    /// Both backfill the cache ASAP, so if the DB is temporary unavailable, that should be OK.
    /// </summary>
    public sealed class TieredBookmarkStore : IUploadedBookmarkStore
    {
        private readonly CacheUploadedBookmarkStore _cache;
        private readonly SqlServerUploadedBookmarkStore _sqlServer;
        private readonly FileUploadedBookmarkStore _file;

        public TieredBookmarkStore(
            CacheUploadedBookmarkStore cache,
            SqlServerUploadedBookmarkStore sqlServer,
            FileUploadedBookmarkStore file
        ) {
            _cache = cache;
            _sqlServer = sqlServer;
            _file = file;
        }

        public async Task<UploadedBookmarkData> GetAsync(
            string uploadId, CancellationToken cancellationToken = default)
        {
            var data = await _cache.GetAsync(uploadId, cancellationToken);
            if (data != null)
            {
                // If the persistent store doesn't have data, but we have cache, perist the data:
                var dbExists = await _sqlServer.ExistsAsync(uploadId, cancellationToken);
                var fileExists = await _file.ExistsAsync(uploadId, cancellationToken);
                if (!dbExists && !fileExists)
                {
                    this.PersistAsync(uploadId, cancellationToken);
                }

                return data;
            }
            data = await _sqlServer.GetAsync(uploadId, cancellationToken);
            if (data != null)
            {
                // Backfill the cache so the next read is fast again.
                await _cache.SaveAsync(uploadId, data, cancellationToken);
            }
            else
            {
                data = await _file.GetAsync(uploadId, cancellationToken);
                if (data != null)
                {
                    // Backfill the cache so the next read is fast again.
                    await _cache.SaveAsync(uploadId, data, cancellationToken);
                }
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

            //TODO: Consider calling these both at the same time for efficiency. 
            // The web app shouldn't care where the data is coming from. 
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

        /// <summary>
        /// Retry: copy whatever is in the cache for this upload
        /// into SQL Server. Returns false if there is nothing cached to
        /// persist, for example because it already expired.
        /// </summary>
        public async Task<bool> PersistAsync(
            string uploadId, CancellationToken cancellationToken = default)
        {
            // Already persisted, nothing to do. This also covers the case
            // where the cache entry has expired but SQL already has it.
            if (await _sqlServer.ExistsAsync(uploadId, cancellationToken))
            {
                return true;
            }

            var data = await _cache.GetAsync(uploadId, cancellationToken);
            if (data == null)
            {
                return false;
            }

            await _sqlServer.SaveAsync(uploadId, data, cancellationToken);
            return true;
        }
        
    }
}
