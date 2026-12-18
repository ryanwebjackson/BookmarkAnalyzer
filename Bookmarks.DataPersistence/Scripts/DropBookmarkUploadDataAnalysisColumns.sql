-- Run once, BEFORE deploying this version, against any database that already has dbo.BookmarkUploadData.
-- Analysis (link count, dates, duplicates) is no longer stored; it is computed from BookmarkFilesJson.
-- LinkCount is NOT NULL with no default, so inserts fail if this script has not been run.
IF COL_LENGTH(N'dbo.BookmarkUploadData', N'LinkCount') IS NOT NULL
    ALTER TABLE dbo.BookmarkUploadData DROP COLUMN LinkCount;
IF COL_LENGTH(N'dbo.BookmarkUploadData', N'EarliestBookmarkDate') IS NOT NULL
    ALTER TABLE dbo.BookmarkUploadData DROP COLUMN EarliestBookmarkDate;
IF COL_LENGTH(N'dbo.BookmarkUploadData', N'LatestBookmarkDate') IS NOT NULL
    ALTER TABLE dbo.BookmarkUploadData DROP COLUMN LatestBookmarkDate;
