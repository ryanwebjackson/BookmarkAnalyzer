using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BookmarkImportClient.Web.Controllers
{
    [Authorize]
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
            if (User?.FindFirst(ClaimTypes.NameIdentifier) is null)
            {
                return RedirectToAction("Login", "Account");
            }
            var key = User.GetUploadKey();
            if (string.IsNullOrEmpty(key))
            {
                return View(new AnalyzeViewModel { HasUpload = false });
            }

            var upload = await _bookmarkStore.GetAsync(key, HttpContext.RequestAborted);
            if (upload is null)
            {
                return View(new AnalyzeViewModel { HasUpload = false });
            }

            // Real service: takes the raw folders, recomputed every time
            var analysis = _analysisService.Analyze(upload.BookmarkFiles);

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
                FileSize = upload.FileSize,
                UploadedAtUtc = upload.UploadedAtUtc.UtcDateTime,
                LinkCount = analysis.LinkCount,
                EarliestBookmarkDate = analysis.EarliestBookmarkDate,
                LatestBookmarkDate = analysis.LatestBookmarkDate,
                DuplicateGroups = analysis.DuplicateGroups,
                DuplicateCount = analysis.DuplicateGroups.Sum(g => g.Items.Count - 1),
                InvalidBookmarks = invalidBookmarks,
                InvalidCount = invalidBookmarks.Count
            };

            return View(model);
        }
    }
}
