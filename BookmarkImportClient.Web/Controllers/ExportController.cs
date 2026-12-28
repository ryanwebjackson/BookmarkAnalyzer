using System.IO;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BookmarkImportClient.Web.Controllers
{
    [Authorize]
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
            if (User?.FindFirst(ClaimTypes.NameIdentifier) is null)
            {
                return RedirectToAction("Login", "Account");
            }
            var uploadKey = User.GetUploadKey();
            if (string.IsNullOrEmpty(uploadKey))
            {
                return RedirectToAction("Index", "Home");
            }

            var data = await _bookmarkStore.GetAsync(
                uploadKey, HttpContext.RequestAborted);
            if (data?.BookmarkFiles is null || data.BookmarkFiles.Count == 0)
            {
                return RedirectToAction("Index", "Home");
            }

            // Drop any nulls before deciding single vs. multiple
            var bookmarkFiles = data.BookmarkFiles
                .Where(bookmarkFile => bookmarkFile is not null)
                .ToList();
            if (bookmarkFiles.Count == 0)
            {
                return RedirectToAction("Index", "Home");
            }

            BookmarkFolder exportFolder;
            if (bookmarkFiles.Count == 1)
            {
                // Single upload: export it exactly as uploaded, no flattening
                exportFolder = bookmarkFiles[0];
            }
            else
            {
                // Multiple uploads: writer takes one folder, so merge
                // their items under a single root, avoiding an extra
                // folder level per file
                exportFolder = new BookmarkFolder { Title = "Bookmarks" };
                foreach (var bookmarkFile in bookmarkFiles)
                {
                    foreach (var item in bookmarkFile)
                    {
                        if (item is null)
                        {
                            continue;
                        }

                        exportFolder.Add(item);
                    }
                }
            }

            var writer = new NetscapeBookmarksWriter(exportFolder);
            using var stream = new MemoryStream();
            writer.Write(stream); // closes the stream, ToArray() still works

            return File(stream.ToArray(), "text/html", "bookmarks.html");
        }

        [HttpGet("Export/Index")]
        public IActionResult Index()
        {
            return View();
        }
        
    }
}
