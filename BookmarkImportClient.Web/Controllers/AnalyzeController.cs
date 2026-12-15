using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;

namespace FileUploadSample.Controllers
{
    public class AnalyzeController : Controller
    {
        private readonly UploadedBookmarkStore _bookmarkStore;

        public AnalyzeController(UploadedBookmarkStore bookmarkStore)
        {
            _bookmarkStore = bookmarkStore;
        }

        public IActionResult Index()
        {
            var uploadKey = HttpContext.Session.GetString(
                UploadedBookmarkStore.SessionKey);
            if (string.IsNullOrEmpty(uploadKey) || !_bookmarkStore.TryGet(uploadKey, out var upload))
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
                LatestBookmarkDate = upload.Analysis.LatestBookmarkDate
            });
        }
    }
}