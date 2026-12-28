using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;

namespace BookmarkImportClient.Web.Services
{
    public interface IUploadedBookmarkStore
    {
        Task SaveAsync(string uploadId, UploadedBookmarkData data, CancellationToken cancellationToken = default);

        Task<UploadedBookmarkData> GetAsync(string uploadId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Checks for a stored upload without loading its bookmarks.
        /// </summary>
        Task<bool> ExistsAsync(string uploadId, CancellationToken cancellationToken = default);
    }
}