using System;
using System.Collections.Generic;

namespace BookmarkImportClient.Web.Models
{
    public sealed class BrowseViewModel
    {
        public bool HasUpload { get; init; }
        public string FileNames { get; init; } = string.Empty;

        // Flat list of every link, for the Browse table
        public List<BrowseBookmarkItem> Bookmarks { get; init; } = new();

        // Every folder, for the "Move to folder" dropdown
        public List<FolderOption> Folders { get; init; } = new();
    }

    public sealed class BrowseBookmarkItem
    {
        public int FileIndex { get; init; }
        public int LinkIndex { get; init; }

        public string FolderKey { get; init; } = string.Empty;
        public string FolderPath { get; init; } = string.Empty;

        public string Title { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public string Description { get; init; } = string.Empty;

        public DateTime? Added { get; init; }
    }

    public sealed class FolderOption
    {
        public string Key { get; init; } = string.Empty;
        public int FileIndex { get; init; }
        public string Path { get; init; } = string.Empty;
    }
}
