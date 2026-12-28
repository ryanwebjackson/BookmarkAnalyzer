using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using System.Security.Claims;

namespace BookmarkImportClient.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly IUploadedBookmarkStore _bookmarkStore;

        public HomeController(IUploadedBookmarkStore bookmarkStore)
        {
            _bookmarkStore = bookmarkStore;
        }

        [HttpGet]
        public async Task<IActionResult> Index(bool confirmReplace = false)
        {
            if (User?.FindFirst(ClaimTypes.NameIdentifier) is null)
            {
                return RedirectToAction("Login", "Account");
            }
            ViewData["HasUpload"] = await _bookmarkStore.ExistsAsync(User.GetUploadKey(), HttpContext.RequestAborted);
            ViewData["ConfirmReplace"] = confirmReplace;
            return View();
        }

        //TODO: Rename view and correlated action method to match display data.
        public IActionResult About()
        {
            ViewData["Message"] = "Bookmarks import files were processed without error.";

            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        [AllowAnonymous]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
