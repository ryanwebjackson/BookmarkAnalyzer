using System;
using System.Collections.Generic;
using BookmarkDataProcessor;
using BookmarksManager;

namespace BookmarkImportClient.Web.Models
{
    public sealed class UploadedBookmarkData
    {
        public string FileNames { get; init; } = string.Empty;

        public long FileSize { get; init; }

        public DateTimeOffset UploadedAtUtc { get; init; }

        public IReadOnlyList<BookmarkFolder> BookmarkFiles { get; init; } = Array.Empty<BookmarkFolder>();

        public BookmarkAnalysisResult Analysis { get; init; } = new();
    }
}
