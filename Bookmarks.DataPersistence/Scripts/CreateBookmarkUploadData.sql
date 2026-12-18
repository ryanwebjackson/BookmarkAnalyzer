IF OBJECT_ID(N'dbo.BookmarkUploadData', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BookmarkUploadData
    (
        UploadId nvarchar(64) NOT NULL
            CONSTRAINT PK_BookmarkUploadData PRIMARY KEY,
        FileNames nvarchar(max) NOT NULL,
        FileSize bigint NOT NULL,
        UploadedAtUtc datetimeoffset(7) NOT NULL,
        BookmarkFilesJson nvarchar(max) NOT NULL,
        ExpiresAtUtc datetimeoffset(7) NOT NULL
    );

    CREATE INDEX IX_BookmarkUploadData_ExpiresAtUtc
        ON dbo.BookmarkUploadData (ExpiresAtUtc);
END;
