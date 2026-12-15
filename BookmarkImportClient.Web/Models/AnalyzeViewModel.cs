using System;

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
    }
}
