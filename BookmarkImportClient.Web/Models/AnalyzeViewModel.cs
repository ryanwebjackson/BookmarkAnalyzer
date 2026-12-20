using System;
using System.Collections.Generic;
using BookmarkDataProcessor;

namespace BookmarkImportClient.Web.Models
{
    public class AnalyzeViewModel
    {
        public bool HasUpload { get; set; }

        public string FileNames { get; set; } = string.Empty;

        public long FileSize { get; set; }

        public DateTime? UploadedAtUtc { get; set; }

        public int LinkCount { get; set; }

        public DateTime? EarliestBookmarkDate { get; set; }

        public DateTime? LatestBookmarkDate { get; set; }

        public List<DuplicateGroup> DuplicateGroups { get; set; } = new();

        public int DuplicateCount { get; set; }

        public List<InvalidBookmarkItem> InvalidBookmarks { get; set; } = new();

        public int InvalidCount { get; set; }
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
