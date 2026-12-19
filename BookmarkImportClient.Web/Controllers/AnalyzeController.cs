using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using BookmarkImportClient.Web.Models;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Services;

namespace BookmarkImportClient.Web.Controllers
{
    public class AnalyzeController : Controller
    {
        private readonly IUploadedBookmarkStore _bookmarkStore;
        private readonly BookmarkAnalysisService _analysisService;

        public AnalyzeController(IUploadedBookmarkStore bookmarkStore, BookmarkAnalysisService analysisService)
        {
            _bookmarkStore = bookmarkStore;
            _analysisService = analysisService;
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

            // Analysis is derived from the stored bookmark files on every request and is never stored.
            var analysis = _analysisService.Analyze(upload.BookmarkFiles);

            return View(new AnalyzeViewModel
            {
                HasUpload = true,
                FileNames = upload.FileNames,
                FileSize = upload.FileSize,
                UploadedAtUtc = upload.UploadedAtUtc,
                LinkCount = analysis.LinkCount,
                EarliestBookmarkDate = analysis.EarliestBookmarkDate,
                LatestBookmarkDate = analysis.LatestBookmarkDate,
                DuplicateGroups = analysis.DuplicateGroups,
                DuplicateCount = analysis.DuplicateCount
            });
        }
    }
}
