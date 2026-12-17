using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;

namespace FileUploadSample.Controllers
{
    public class AnalyzeController : Controller
    {
        private readonly IUploadedBookmarkStore _bookmarkStore;

        public AnalyzeController(IUploadedBookmarkStore bookmarkStore)
        {
            _bookmarkStore = bookmarkStore;
        }

        public async Task<IActionResult> Index()
        {
            var uploadKey = HttpContext.Session.GetString(
                UploadedBookmarkStore.SessionKey);
            if (string.IsNullOrEmpty(uploadKey))
            {
                return View(new AnalyzeViewModel());
            }

            var upload = await _bookmarkStore.GetAsync(uploadKey, HttpContext.RequestAborted);
            if (upload == null)
            {
                return View(new AnalyzeViewModel());
            }

            return View(new AnalyzeViewModel
            {
                HasUpload = true,
                FileNames = upload.FileNames,
                FileSize = upload.FileSize,
                UploadedAtUtc = upload.UploadedAtUtc,
                LinkCount = upload.Analysis.LinkCount,
                EarliestBookmarkDate = upload.Analysis.EarliestBookmarkDate,
                LatestBookmarkDate = upload.Analysis.LatestBookmarkDate,
                DuplicateGroups = upload.Analysis.DuplicateGroups,
                DuplicateCount = upload.Analysis.DuplicateCount
            });
        }
    }
}
