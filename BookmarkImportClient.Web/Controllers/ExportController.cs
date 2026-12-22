using System.IO;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BookmarkImportClient.Web.Controllers
{
    public class ExportController : Controller
    {
        private readonly IUploadedBookmarkStore _bookmarkStore;

        public ExportController(IUploadedBookmarkStore bookmarkStore)
        {
            _bookmarkStore = bookmarkStore;
        }

        [HttpGet("Export")]
        public async Task<IActionResult> Get()
        {
            // Same session key UploadFiles.Post saved under
            var sessionUploadKey = HttpContext.Session.GetString(
                UploadedBookmarkStore.SessionKey);
            if (string.IsNullOrEmpty(sessionUploadKey))
            {
                return RedirectToAction("Index", "Home");
            }

            var data = await _bookmarkStore.GetAsync(
                sessionUploadKey, HttpContext.RequestAborted);
            if (data is null || data.BookmarkFiles.Count == 0)
            {
                return RedirectToAction("Index", "Home");
            }

            // Writer takes one folder, store holds a list:
            // merge all uploaded files under a single root,
            // adding their items directly to avoid an extra folder level per file
            var root = new BookmarkFolder { Title = "Bookmarks" };
            foreach (var bookmarkFile in data.BookmarkFiles)
            {
                foreach (var item in bookmarkFile)
                {
                    root.Add(item);
                }
            }

            var writer = new NetscapeBookmarksWriter(root);
            using var stream = new MemoryStream();
            writer.Write(stream); // closes the stream, ToArray() still works

            return File(stream.ToArray(), "text/html", "bookmarks.html");
        }
    }
}
