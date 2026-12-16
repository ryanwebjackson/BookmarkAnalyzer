using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using BookmarksManager;

namespace FileUploadSample.Controllers
{
    public class UploadFilesController : Controller
    {
        private readonly NetscapeBookmarkFileLoader _fileLoader;
        private readonly BookmarkAnalysisService _analysisService;
        private readonly IUploadedBookmarkStore _bookmarkStore;

        public UploadFilesController(
            NetscapeBookmarkFileLoader fileLoader,
            BookmarkAnalysisService analysisService,
            IUploadedBookmarkStore bookmarkStore)
        {
            _fileLoader = fileLoader;
            _analysisService = analysisService;
            _bookmarkStore = bookmarkStore;
        }

        [HttpPost("UploadFiles")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Post(List<IFormFile> files)
        {
            var consentFeature = HttpContext.Features.Get<ITrackingConsentFeature>();
            if (consentFeature is { CanTrack: false })
            {
                return View("ConsentRequired");
            }

            var uploadedFiles = files?.Where(file => file.Length > 0).ToList() ?? new List<IFormFile>();
            if (uploadedFiles.Count == 0)
            {
                return BadRequest("Upload at least one non-empty bookmark file.");
            }

            long size = uploadedFiles.Sum(f => f.Length);
            var bookmarkFiles = new List<BookmarkFolder>();
            foreach (var formFile in uploadedFiles)
            {
                await using var stream = formFile.OpenReadStream();
                bookmarkFiles.Add(_fileLoader.Load(stream));
            }

            var sessionUploadKey = HttpContext.Session.GetString(UploadedBookmarkStore.SessionKey);
            if (string.IsNullOrEmpty(sessionUploadKey))
            {
                sessionUploadKey = System.Guid.NewGuid().ToString("N");
                HttpContext.Session.SetString(UploadedBookmarkStore.SessionKey, sessionUploadKey);
            }

            await _bookmarkStore.SaveAsync(sessionUploadKey, new UploadedBookmarkData
            {
                FileNames = string.Join(", ", uploadedFiles.Select(file => file.FileName)),
                FileSize = size,
                UploadedAtUtc = System.DateTimeOffset.UtcNow,
                BookmarkFiles = bookmarkFiles,
                Analysis = _analysisService.Analyze(bookmarkFiles)
            }, HttpContext.RequestAborted);

            return RedirectToAction("Index", "Analyze");
        }
    }
}