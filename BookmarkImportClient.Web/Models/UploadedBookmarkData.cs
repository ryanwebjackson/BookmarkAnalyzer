using System;
using System.Collections.Generic;
using BookmarksManager;

namespace BookmarkImportClient.Web.Models
{
    public sealed class UploadedBookmarkData
    {
        public string FileNames { get; init; } = string.Empty;

        public long FileSize { get; init; }

        public DateTimeOffset UploadedAtUtc { get; init; }


        /// <summary>
        /// It appears that we use the data structure - BookmarkFolder - here, because
        /// multiple files are able to be uploaded at once. I don't love this design,
        /// but will leave it alone for now (22 Dec 2026).
        /// A Visualization functionality could be added to make the what is happening
        /// (multiple Bookmark roots) more clear.
        /// For easy access, a link could be added to it on the Diagnostics page.
        /// </summary>
        public IReadOnlyList<BookmarkFolder> BookmarkFiles { get; init; } = Array.Empty<BookmarkFolder>();
    }
}
