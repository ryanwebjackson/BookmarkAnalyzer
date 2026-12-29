using System.Threading;
using System.Threading.Tasks;

namespace BookmarkImportClient.Web.Services
{

  public interface IPersistableUploadedBookmarkStore : IUploadedBookmarkStore
  {
    Task<bool> PersistAsync(string uploadId,
        CancellationToken cancellationToken = default);
  }

}
