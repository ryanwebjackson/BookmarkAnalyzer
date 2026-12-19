using System.Linq;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BookmarkImportClient.Web.Controllers
{
    public class AnalyzeController : Controller
    {
        private readonly IUploadedBookmarkStore _bookmarkStore;
        private readonly BookmarkAnalysisService _analysisService;
        private readonly BookmarkValidator _validator;

        public AnalyzeController(
            IUploadedBookmarkStore bookmarkStore,
            BookmarkAnalysisService analysisService,
            BookmarkValidator validator)
        {
            _bookmarkStore = bookmarkStore;
            _analysisService = analysisService;
            _validator = validator;
        }

        [HttpGet("Analyze")]
        public async Task<IActionResult> Index()
        {
            var key = HttpContext.Session.GetString(UploadedBookmarkStore.SessionKey);
            if (string.IsNullOrEmpty(key))
            {
                return View(new AnalyzeViewModel { HasUpload = false });
            }

            var upload = await _bookmarkStore.GetAsync(key, HttpContext.RequestAborted);
            if (upload is null)
            {
                return View(new AnalyzeViewModel { HasUpload = false });
            }

            // Fresh analysis every time - never stored, always recomputed
            // from the raw upload, so Browse edits show up immediately.
            var analysis = _analysisService.Analyze(upload);

            // Same validator Browse uses to block bad saves.
            // Here we don't block - we report issues found in the file.
            var invalidBookmarks = upload.BookmarkFiles
                .SelectMany((file, fileIndex) => file.AllLinks
                    .Select((link, linkIndex) => new
                    {
                        FileIndex = fileIndex,
                        LinkIndex = linkIndex,
                        Link = link,
                        Validation = _validator.Validate(link.Title, link.Url)
                    }))
                .Where(x => !x.Validation.IsValid)
                .Select(x => new InvalidBookmarkItem
                {
                    FileIndex = x.FileIndex,
                    LinkIndex = x.LinkIndex,
                    Title = x.Link.Title ?? string.Empty,
                    Url = x.Link.Url ?? string.Empty,
                    Errors = x.Validation.Errors.ToList()
                })
                .ToList();

            var model = new AnalyzeViewModel
            {
                HasUpload = true,
                FileNames = upload.FileNames,
                LinkCount = analysis.LinkCount,
                FolderCount = analysis.FolderCount,
                DuplicateGroups = analysis.DuplicateGroups,
                DuplicateCount = analysis.DuplicateCount,
                InvalidBookmarks = invalidBookmarks,
                InvalidCount = invalidBookmarks.Count
            };

            return View(model);
        }
    }
}
