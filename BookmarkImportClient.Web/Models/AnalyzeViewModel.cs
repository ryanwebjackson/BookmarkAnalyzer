using System.Collections.Generic;

namespace BookmarkImportClient.Web.Models
{
    public class AnalyzeViewModel
    {
        public bool HasUpload { get; set; }

        public string FileNames { get; set; } = string.Empty;

        public int LinkCount { get; set; }

        public int FolderCount { get; set; }

        public List<DuplicateGroup> DuplicateGroups { get; set; } = new();

        public int DuplicateCount { get; set; }

        public List<InvalidBookmarkItem> InvalidBookmarks { get; set; } = new();

        public int InvalidCount { get; set; }
    }

    public class DuplicateGroup
    {
        public string Url { get; set; } = string.Empty;

        public int Count { get; set; }

        public List<DuplicateBookmark> Bookmarks { get; set; } = new();
    }

    public class DuplicateBookmark
    {
        public int FileIndex { get; set; }

        public int LinkIndex { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Url { get; set; } = string.Empty;

        public string FolderPath { get; set; } = string.Empty;
    }

    public class InvalidBookmarkItem
    {
        public int FileIndex { get; set; }

        public int LinkIndex { get; set; }

        public string Title { get; set; } = string.Empty;

        public string Url { get; set; } = string.Empty;

        public List<string> Errors { get; set; } = new();
    }
}
