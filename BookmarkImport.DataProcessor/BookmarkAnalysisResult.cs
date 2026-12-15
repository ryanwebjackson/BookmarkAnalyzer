using System;

namespace BookmarkDataProcessor
{
    public sealed class BookmarkAnalysisResult
    {
        public int LinkCount { get; init; }

        public DateTime? EarliestBookmarkDate { get; init; }

        public DateTime? LatestBookmarkDate { get; init; }
    }
}
