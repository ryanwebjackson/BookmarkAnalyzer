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

namespace BookmarkImportClient.Web.Controllers
{
    public class UploadFilesController : Controller
    {
        private readonly NetscapeBookmarkFileLoader _fileLoader;
        private readonly IUploadedBookmarkStore _bookmarkStore;

        public UploadFilesController(
            NetscapeBookmarkFileLoader fileLoader,
            IUploadedBookmarkStore bookmarkStore)
        {
            _fileLoader = fileLoader;
            _bookmarkStore = bookmarkStore;
        }

        [HttpPost("UploadFiles")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Post(List<IFormFile> files, bool replaceExisting = false)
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

            // The home page asks for this, but it may have been loaded before the existing upload was saved.
            if (!replaceExisting
                && await _bookmarkStore.ExistsAsync(User.GetUploadKey(), HttpContext.RequestAborted))
            {
                return RedirectToAction("Index", "Home", new { confirmReplace = true });
            }

            long size = uploadedFiles.Sum(f => f.Length);
            var bookmarkFiles = new List<BookmarkFolder>();
            foreach (var formFile in uploadedFiles)
            {
                await using var stream = formFile.OpenReadStream();
                bookmarkFiles.Add(_fileLoader.Load(stream));
            }

            // Not currently used for bookmarks upload data.
            // (Can be removed with dead code cleanup, but unit tests will have to be updated.)
            var sessionUploadKey = HttpContext.Session.GetString(Constants.SessionKey);
            if (string.IsNullOrEmpty(sessionUploadKey))
            {
                sessionUploadKey = System.Guid.NewGuid().ToString("N");
                HttpContext.Session.SetString(Constants.SessionKey, sessionUploadKey);
            }

            await _bookmarkStore.SaveAsync(User.GetUploadKey(), new UploadedBookmarkData
            {
                FileNames = string.Join(", ", uploadedFiles.Select(file => file.FileName)),
                FileSize = size,
                UploadedAtUtc = System.DateTimeOffset.UtcNow,
                BookmarkFiles = bookmarkFiles
            }, HttpContext.RequestAborted);

            return RedirectToAction("Index", "Analyze");
        }

        [HttpGet("UploadFiles/Data")]
        public async Task<IActionResult> Get()
        {
            var data = await _bookmarkStore.GetAsync(User.GetUploadKey(), HttpContext.RequestAborted);
            if (data is null)
            {
                // Nothing uploaded yet, or the stored upload has expired
                return RedirectToAction("Index", "Home");
            }

            return View("Read", data);
        }
    }
}
