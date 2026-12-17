using System;
using System.Collections.Generic;
using System.Linq;

namespace BookmarkDataProcessor
{
    public sealed class BookmarkAnalysisResult
    {
        public int LinkCount { get; init; }
        public DateTime? EarliestBookmarkDate { get; init; }
        public DateTime? LatestBookmarkDate { get; init; }

        public List<DuplicateGroup> DuplicateGroups { get; init; } = new();
        public int DuplicateCount => DuplicateGroups.Sum(g => g.Count - 1);
    }

    public sealed class DuplicateGroup
    {
        public string NormalizedUrl { get; init; } = string.Empty;
        public string DisplayUrl { get; init; } = string.Empty;
        public List<DuplicateBookmark> Items { get; init; } = new();
        public int Count => Items.Count;
    }

    public sealed class DuplicateBookmark
    {
        public string Title { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public DateTime? Added { get; init; }
    }
}
