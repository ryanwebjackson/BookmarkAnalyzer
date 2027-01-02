using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Helpers;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services.UploadedBookmarkStore;
using Microsoft.Extensions.Logging;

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
        private readonly ILogger<TieredBookmarkStore> _logger;

        //TODO: Update this class constructor to take interfaces and not concrete classes.
        // This isn't just good practice; current DI setup requires this.
        public TieredBookmarkStore(
            CacheUploadedBookmarkStore cache,
            SqlServerUploadedBookmarkStore sqlServer,
            FileUploadedBookmarkStore file,
            ILogger<TieredBookmarkStore> logger
        ) {
            _cache = cache;
            _sqlServer = sqlServer;
            _file = file;
            _logger = logger;
        }

        /// <summary>
        /// Get the uploaded bookmark data for the given uploadId. If it's in the cache, return it immediately.
        /// If not, check the SQL Server store. If it's there, return it and backfill the cache. If not, check the file store. If it's there, return it and backfill the cache. If not, return null.
        /// If the data is in the cache but not in the SQL Server store or file store, persist it to the SQL Server store in the background
        /// If no data is found in any store, return null.
        /// 
        /// Dev. note: Do not add this doc comment to a generic interface; it applies to this class only.
        /// </summary>
        public async Task<UploadedBookmarkData> GetAsync(
            string uploadId, CancellationToken cancellationToken = default)
        {
            const string msgBackfill = "Backfilling cache. ";
            var data = await _cache.GetAsync(uploadId, cancellationToken);
            if (data != null)
            {
                await PersistDataIfNeeded(uploadId, cancellationToken);
                return data;
            }
            else
            {
                data = await _sqlServer.GetAsync(uploadId, cancellationToken);
                if (data != null)
                {
                    _logger.LogInformation(msgBackfill);
                    await _cache.SaveAsync(uploadId, data, cancellationToken);
                }
                else
                {
                    data = await _file.GetAsync(uploadId, cancellationToken);
                    if (data != null)
                    {
                        _logger.LogInformation(msgBackfill);
                        await _cache.SaveAsync(uploadId, data, cancellationToken);
                    }
                    else
                    {
                        _logger.LogWarning(
                            "No bookmark data found for uploadId {UploadId} in any store.",
                            uploadId
                        );
                    }
                }
            }
            return data;
        }

        /// <summary>
        /// If the persistent store doesn't have data, but we have cached data, persist it:
        /// </summary>
        private async Task PersistDataIfNeeded(
            string uploadId, CancellationToken cancellationToken)
        {
            bool isPersistNeeded = await IsPersistNeeded(uploadId, cancellationToken);
            if (isPersistNeeded)
            {
                // Persist the data in the background -- don't make the user wait.
                _logger.LogDebug(
                    "Persisting cached bookmark data for uploadId {UploadId} to persistent store in the background.",
                    uploadId
                );
                TaskHelper.TriggerBackgroundWork(
                    () => this.PersistAsync(uploadId, cancellationToken)
                    , _logger
                );
            }
        }

        private async Task<bool> IsPersistNeeded(
            string uploadId, CancellationToken cancellationToken)
        {
            var dbExistsTask = _sqlServer.ExistsAsync(uploadId, cancellationToken);
            var fileExistsTask = _file.ExistsAsync(uploadId, cancellationToken);
            // IMPORTANT: We cannot use Task.WhenAny here because we need to wait
            // for both tasks to complete to know if either store has the data.
            var allResults = await Task.WhenAll(dbExistsTask, fileExistsTask);
            var isPersistNeeded = allResults.All(exists => !exists);
            return isPersistNeeded;
        }

        // [Refactoring note] Consider updating the interface for SaveAsync,
        // to return a boolean indicating whether the data was successfully saved or not.
        public async Task SaveAsync(
            string uploadId,
            UploadedBookmarkData data,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(uploadId);
            ArgumentNullException.ThrowIfNull(data);

            //TODO: Consider calling the persistence store logic as a whole,
            // in parallel with the cache store logic.
            // If that is not feasible, document why not.
            await _cache.SaveAsync(uploadId, data, cancellationToken);

            await SaveToPersistentStore(uploadId, data, cancellationToken);

        }

        private async Task SaveToPersistentStore(
            string uploadId, UploadedBookmarkData data, CancellationToken cancellationToken)
        {
            //TODO: Add a feature where we can check the database connection
            // dynamically/at runtime. Not only could we avoid catching the generic exceptions,
            // but it will help for debugging.
            //
            // Note: This logic already exists in the Controllers - pull it out to a shared method.
            bool didSqlError = false;
            try
            {
                await _sqlServer.SaveAsync(uploadId, data, cancellationToken);
            }
            catch (OperationCanceledException ocEx) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogError(ocEx, "Save operation was canceled. uploadId {UploadId} ", uploadId);
            }
            catch (Exception ex) // Catches SqlException, NpgsqlException, etc.
            {
                didSqlError = true;
                _logger.LogError(ex, "Database connection failed while saving uploadId {UploadId}.", uploadId);
                await _file.SaveAsync(uploadId, data, cancellationToken);
            }
            // We have to do this, because the SQL Server data store is a soft dependency,
            // and upon startup, if it is not present, we have a NullSqlServerUploadedBookmarkStore
            // which will not throw an exception, but will not save the data either.
            //
            // If !didSqlError, but we have the real SQL Server available,
            // then we are writing to both SQL Server and the file store.
            // That wasn't my intention, but we currently don't have an idiomatic way
            // to check if the SQL Server is real or not.
            // We could check the class, if it is NullSqlServerUploadedBookmarkStore,
            // then we know it's not real.
            if (!didSqlError)
            {
                await _file.SaveAsync(uploadId, data, cancellationToken);
            }
        }

        public async Task<bool> ExistsAsync(
            string uploadId, CancellationToken cancellationToken = default)
        {
            // Have to use WhenAll here - with WhenAny, a single Task could
            // come back with false, possibly ignoring other results with true values.
            var results = await Task.WhenAll(
                _cache.ExistsAsync(uploadId, cancellationToken),
                _sqlServer.ExistsAsync(uploadId, cancellationToken),
                _file.ExistsAsync(uploadId, cancellationToken)
            );
            return results.Any(exists => exists);
        }

        /// <summary>
        /// Copy whatever is in the cache for this upload
        /// into SQL Server. Returns false if there is nothing cached to
        /// persist, for example because it already expired.
        /// </summary>
        /// <param name="uploadId"></param>
        /// <param name="cancellationToken"></param>
        /// <returns>True if data is in the persistence layer, false otherwise.</returns>
        public async Task<bool> PersistAsync(
            string uploadId, CancellationToken cancellationToken = default)
        {
            // Already persisted, nothing to do.
            if (!await IsPersistNeeded(uploadId, cancellationToken))
            {
                return true;
            }

            // Get the data from the cache:
            var data = await _cache.GetAsync(uploadId, cancellationToken);
            if (data == null)
            {
                return false;
            }

            await SaveToPersistentStore(uploadId, data, cancellationToken);
            return true;
        }
        
    }
}
