using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;

namespace BookmarkImportClient.Web.Services.UploadedBookmarkStore;

public sealed class NullSqlServerUploadedBookmarkStore : ISqlServerUploadedBookmarkStore
{
    public Task SaveAsync(string uploadId, UploadedBookmarkData data, CancellationToken ct = default)
        => Task.CompletedTask; // or throw if you want Save to fail loudly

    public Task<UploadedBookmarkData> GetAsync(string uploadId, CancellationToken ct = default)
        => Task.FromResult<UploadedBookmarkData>(null);

    public Task<bool> ExistsAsync(string uploadId, CancellationToken ct = default)
        => Task.FromResult(false);

    public Task DeleteAsync(string uploadId, CancellationToken ct = default)
        => Task.CompletedTask;
}