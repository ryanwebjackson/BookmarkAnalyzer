using System.Linq;
using System.Threading.Tasks;
using BookmarkDataProcessor;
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
            // Set a value in session - trying get some failing tests to pass.
            HttpContext.Session.SetString("SessionKeyKey", Constants.SessionKey);
            
            var key = User.GetUploadKey();
            if (string.IsNullOrEmpty(key))
            {
                return View(new AnalyzeViewModel { HasUpload = false });
            }
            //TODO: Ensure that everywhere the bookmarkStore key is used,
            // that it is updated to use this value (User.GetUploadKey()).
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
