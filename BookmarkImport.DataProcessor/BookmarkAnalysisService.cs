using System;
using System.Collections.Generic;
using System.Linq;
using BookmarksManager;

namespace BookmarkDataProcessor
{
    public sealed class BookmarkAnalysisService
    {
        public BookmarkAnalysisResult Analyze(IEnumerable<BookmarkFolder> bookmarkFiles)
        {
            ArgumentNullException.ThrowIfNull(bookmarkFiles);

            var links = bookmarkFiles.SelectMany(file => file.AllLinks).ToList();
            var dates = links
                .Where(link => link.Added.HasValue)
                .Select(link => link.Added.Value)
                .ToList();

            return new BookmarkAnalysisResult
            {
                LinkCount = links.Count,
                EarliestBookmarkDate = dates.Count == 0 ? null : dates.Min(),
                LatestBookmarkDate = dates.Count == 0 ? null : dates.Max()
            };
        }
    }
}
