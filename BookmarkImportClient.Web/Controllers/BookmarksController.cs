using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using BookmarkImportClient.Web.Services;
using BookmarksManager;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BookmarkImportClient.Web.Controllers
{
    [Authorize]
    public class BookmarksController : Controller
    {
        private readonly IUploadedBookmarkStore _bookmarkStore;
        private readonly BookmarkValidator _validator;

        public BookmarksController(
            IUploadedBookmarkStore bookmarkStore,
            BookmarkValidator validator)
        {
            _bookmarkStore = bookmarkStore;
            _validator = validator;
        }

        [HttpGet("Bookmarks/Browse")]
        public async Task<IActionResult> Browse()
        {
            if (User?.FindFirst(ClaimTypes.NameIdentifier) is null)
            {
                return RedirectToAction("Login", "Account");
            }
            var (_, upload) = await LoadAsync();
            if (upload is null) return View(new BrowseViewModel());
            return View(BuildViewModel(upload));
        }

        [HttpPost("Bookmarks/Update")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(
            int fileIndex, int linkIndex,
            string title, string url, string description,
            string targetFolderKey)
        {
            if (User?.FindFirst(ClaimTypes.NameIdentifier) is null)
            {
                return RedirectToAction("Login", "Account");
            }
            var (key, upload) = await LoadAsync();
            if (upload is null || key is null) return RedirectToAction(nameof(Browse));

            var file = upload.BookmarkFiles.ElementAtOrDefault(fileIndex);
            var link = file?.AllLinks.ElementAtOrDefault(linkIndex);
            if (file is null || link is null) return RedirectToAction(nameof(Browse));

            // Shared validation - same rules AnalyzeController can use to report issues
            var validation = _validator.Validate(title, url);
            if (!validation.IsValid)
            {
                TempData["Error"] = string.Join(" ", validation.Errors);
                return RedirectToAction(nameof(Browse));
            }

            link.Title = title!.Trim();
            link.Url = url!.Trim();
            link.Description = description?.Trim() ?? string.Empty;

            var currentFolder = FindParentFolder(file, link);
            var targetFolder = FindFolderByKey(file, targetFolderKey);
            if (currentFolder is not null && targetFolder is not null
                && !ReferenceEquals(currentFolder, targetFolder))
            {
                currentFolder.Remove(link);
                targetFolder.Add(link);
            }

            await SaveAsync(key, upload);
            TempData["Message"] = "Bookmark saved.";
            return RedirectToAction(nameof(Browse));
        }

        [HttpPost("Bookmarks/Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int fileIndex, int linkIndex)
        {
            if (User?.FindFirst(ClaimTypes.NameIdentifier) is null)
            {
                return RedirectToAction("Login", "Account");
            }
            var (key, upload) = await LoadAsync();
            if (upload is null || key is null) return RedirectToAction(nameof(Browse));

            var file = upload.BookmarkFiles.ElementAtOrDefault(fileIndex);
            var link = file?.AllLinks.ElementAtOrDefault(linkIndex);
            if (file is not null && link is not null)
            {
                FindParentFolder(file, link)?.Remove(link);
                await SaveAsync(key, upload);
                TempData["Message"] = "Bookmark deleted.";
            }
            return RedirectToAction(nameof(Browse));
        }

        private async Task<(string Key, UploadedBookmarkData Upload)> LoadAsync()
        {
            var key = User.GetUploadKey();
            if (string.IsNullOrEmpty(key)) return (null, null);
            var upload = await _bookmarkStore.GetAsync(key, HttpContext.RequestAborted);
            return (key, upload);
        }

        private async Task SaveAsync(string key, UploadedBookmarkData upload)
        {
            // Raw only — no Analysis here. AnalyzeController recomputes on next load.
            await _bookmarkStore.SaveAsync(key, upload, HttpContext.RequestAborted);
        }

        private static BrowseViewModel BuildViewModel(UploadedBookmarkData upload)
        {
            var bookmarks = new List<BrowseBookmarkItem>();
            var folders = new List<FolderOption>();

            for (var fi = 0; fi < upload.BookmarkFiles.Count; fi++)
            {
                var file = upload.BookmarkFiles[fi];
                var folderMap = new List<(BookmarkFolder Folder, string Key, string Path)>();
                CollectFolders(file, fi, $"{fi}:", file.Title ?? $"File {fi + 1}", folderMap);
                folders.AddRange(folderMap.Select(m => new FolderOption
                {
                    Key = m.Key, FileIndex = fi, Path = m.Path
                }));

                var linkIndex = 0;
                foreach (var link in file.AllLinks)
                {
                    var parent = FindParentFolder(file, link);
                    var entry = folderMap.FirstOrDefault(m => ReferenceEquals(m.Folder, parent));
                    bookmarks.Add(new BrowseBookmarkItem
                    {
                        FileIndex = fi,
                        LinkIndex = linkIndex++,
                        FolderKey = entry.Key ?? $"{fi}:",
                        FolderPath = entry.Path ?? file.Title ?? string.Empty,
                        Title = link.Title ?? string.Empty,
                        Url = link.Url ?? string.Empty,
                        Description = link.Description ?? string.Empty,
                        Added = link.Added
                    });
                }
            }

            return new BrowseViewModel
            {
                HasUpload = true,
                FileNames = upload.FileNames,
                Bookmarks = bookmarks,
                Folders = folders
            };
        }

        private static void CollectFolders(
            BookmarkFolder folder, int fi, string key, string path,
            List<(BookmarkFolder Folder, string Key, string Path)> outList)
        {
            outList.Add((folder, key, path));
            for (var i = 0; i < folder.Count; i++)
            {
                if (folder[i] is BookmarkFolder sub)
                {
                    CollectFolders(sub, fi, $"{key}{i}/", $"{path} / {sub.Title}", outList);
                }
            }
        }

        private static BookmarkFolder FindParentFolder(BookmarkFolder root, BookmarkLink link)
        {
            if (root.Contains(link)) return root;
            foreach (var item in root)
                if (item is BookmarkFolder sub)
                {
                    var found = FindParentFolder(sub, link);
                    if (found is not null) return found;
                }
            return null;
        }

        private static BookmarkFolder FindFolderByKey(BookmarkFolder root, string key)
        {
            if (string.IsNullOrEmpty(key)) return root;
            var parts = key.Split(':', 2);
            if (parts.Length != 2) return root;
            var current = root;
            foreach (var seg in parts[1].Split('/', System.StringSplitOptions.RemoveEmptyEntries))
            {
                if (!int.TryParse(seg, out var idx)) return null;
                if (idx < 0 || idx >= current.Count) return null;
                if (current[idx] is not BookmarkFolder next) return null;
                current = next;
            }
            return current;
        }
    }
}
