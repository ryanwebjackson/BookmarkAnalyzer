using System;
using System.Collections.Generic;
using BookmarksManager;

namespace BookmarkImportClient.Web.Models
{
    public sealed class UploadedBookmarkData
    {
        //TODO: Verify what happens here (UploadedBookmarkData.FileNames)
        // if multiple files are uploaded at once.
        public string FileNames { get; init; } = string.Empty;

        public long FileSize { get; init; }

        public DateTimeOffset UploadedAtUtc { get; init; }

        /// <summary>
        /// The last write/update datetime of this UploadedBookmarkData.
        /// Can legitimately be empty/default, whose string value is: (0001-01-01 00:00:00 +00:00)
        /// </summary>
        public DateTimeOffset LastWriteTimeUtc { get; init; }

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
