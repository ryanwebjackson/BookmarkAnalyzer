using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Models;
using BookmarksManager;
using Microsoft.Data.SqlClient;

namespace BookmarkImportClient.Web.Services
{
    public sealed class SqlServerUploadedBookmarkStore : IUploadedBookmarkStore
    {
        private static readonly TimeSpan CacheLifetime = TimeSpan.FromMinutes(30);
        private readonly string _connectionString;

        public SqlServerUploadedBookmarkStore(string connectionString)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new ArgumentException("A SQL Server connection string is required.", nameof(connectionString));
            }

            _connectionString = connectionString;
        }

        public async Task SaveAsync(
            string uploadId,
            UploadedBookmarkData data,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uploadId);
            ArgumentNullException.ThrowIfNull(data);

            var bookmarkFiles = JsonSerializer.Serialize(
                data.BookmarkFiles.Select(SerializeBookmarkFile).ToArray());
            using var connection = new SqlConnection(_connectionString);
            using var command = connection.CreateCommand();
            command.CommandText = """
                MERGE dbo.BookmarkUploadData WITH (HOLDLOCK) AS target
                USING (SELECT @UploadId AS UploadId) AS source
                ON target.UploadId = source.UploadId
                WHEN MATCHED THEN UPDATE SET
                    FileNames = @FileNames,
                    FileSize = @FileSize,
                    UploadedAtUtc = @UploadedAtUtc,
                    BookmarkFilesJson = @BookmarkFilesJson,
                    LinkCount = @LinkCount,
                    EarliestBookmarkDate = @EarliestBookmarkDate,
                    LatestBookmarkDate = @LatestBookmarkDate,
                    ExpiresAtUtc = @ExpiresAtUtc
                WHEN NOT MATCHED THEN INSERT (
                    UploadId, FileNames, FileSize, UploadedAtUtc, BookmarkFilesJson,
                    LinkCount, EarliestBookmarkDate, LatestBookmarkDate, ExpiresAtUtc
                ) VALUES (
                    @UploadId, @FileNames, @FileSize, @UploadedAtUtc, @BookmarkFilesJson,
                    @LinkCount, @EarliestBookmarkDate, @LatestBookmarkDate, @ExpiresAtUtc
                );

                DELETE FROM dbo.BookmarkUploadData
                WHERE ExpiresAtUtc <= TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');
                """;
            AddStringParameter(command, "@UploadId", uploadId, 64);
            AddStringParameter(command, "@FileNames", data.FileNames, -1);
            AddStringParameter(command, "@BookmarkFilesJson", bookmarkFiles, -1);
            command.Parameters.Add("@FileSize", SqlDbType.BigInt).Value = data.FileSize;
            command.Parameters.Add("@UploadedAtUtc", SqlDbType.DateTimeOffset).Value = data.UploadedAtUtc;
            command.Parameters.Add("@LinkCount", SqlDbType.Int).Value = data.Analysis.LinkCount;
            AddNullableDateParameter(command, "@EarliestBookmarkDate", data.Analysis.EarliestBookmarkDate);
            AddNullableDateParameter(command, "@LatestBookmarkDate", data.Analysis.LatestBookmarkDate);
            command.Parameters.Add("@ExpiresAtUtc", SqlDbType.DateTimeOffset).Value =
                DateTimeOffset.UtcNow.Add(CacheLifetime);

            await connection.OpenAsync(cancellationToken);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        public async Task<UploadedBookmarkData> GetAsync(
            string uploadId,
            CancellationToken cancellationToken = default)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(uploadId);

            using var connection = new SqlConnection(_connectionString);
            using var command = connection.CreateCommand();
            command.CommandText = """
                SET NOCOUNT ON;

                DELETE FROM dbo.BookmarkUploadData
                WHERE ExpiresAtUtc <= TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');

                SELECT FileNames, FileSize, UploadedAtUtc, BookmarkFilesJson, LinkCount,
                       EarliestBookmarkDate, LatestBookmarkDate
                FROM dbo.BookmarkUploadData
                WHERE UploadId = @UploadId
                  AND ExpiresAtUtc > TODATETIMEOFFSET(SYSUTCDATETIME(), '+00:00');
                """;
            AddStringParameter(command, "@UploadId", uploadId, 64);

            await connection.OpenAsync(cancellationToken);
            using var reader = await command.ExecuteReaderAsync(
                CommandBehavior.SingleRow,
                cancellationToken);
            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            var bookmarkFileHtml = JsonSerializer.Deserialize<List<string>>(reader.GetString(3))
                ?? throw new InvalidOperationException("Stored bookmark data could not be deserialized.");
            return new UploadedBookmarkData
            {
                FileNames = reader.GetString(0),
                FileSize = reader.GetInt64(1),
                UploadedAtUtc = reader.GetFieldValue<DateTimeOffset>(2),
                BookmarkFiles = bookmarkFileHtml
                    .Select(html => new NetscapeBookmarksReader().Read(html))
                    .ToArray(),
                Analysis = new BookmarkAnalysisResult
                {
                    LinkCount = reader.GetInt32(4),
                    EarliestBookmarkDate = ReadNullableDate(reader, 5),
                    LatestBookmarkDate = ReadNullableDate(reader, 6)
                }
            };
        }

        private static string SerializeBookmarkFile(BookmarkFolder folder)
        {
            using var stream = new MemoryStream();
            new NetscapeBookmarksWriter(folder).Write(stream);
            return Encoding.UTF8.GetString(stream.ToArray());
        }

        private static void AddStringParameter(SqlCommand command, string name, string value, int size)
        {
            command.Parameters.Add(name, SqlDbType.NVarChar, size).Value = value;
        }

        private static void AddNullableDateParameter(SqlCommand command, string name, DateTime? value)
        {
            command.Parameters.Add(name, SqlDbType.DateTime2).Value = value ?? (object)DBNull.Value;
        }

        private static DateTime? ReadNullableDate(SqlDataReader reader, int ordinal) =>
            reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }
}
