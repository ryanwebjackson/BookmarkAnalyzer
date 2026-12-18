using System;
using System.Collections.Generic;
using BookmarkDataProcessor;

namespace BookmarkImportClient.Web.Models
{
    public sealed class AnalyzeViewModel
    {
        public bool HasUpload { get; init; }

        public string FileNames { get; init; } = string.Empty;

        public long FileSize { get; init; }

        public DateTimeOffset UploadedAtUtc { get; init; }

        public int LinkCount { get; init; }

        public DateTime? EarliestBookmarkDate { get; init; }

        public DateTime? LatestBookmarkDate { get; init; }

        public List<DuplicateGroup> DuplicateGroups { get; init; } = new();

        public int DuplicateCount { get; init; }
    }
}
