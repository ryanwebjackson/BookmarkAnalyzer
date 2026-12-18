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

            var duplicateGroups = FindDuplicates(links);

            return new BookmarkAnalysisResult
            {
                LinkCount = links.Count,
                EarliestBookmarkDate = dates.Count == 0 ? null : dates.Min(),
                LatestBookmarkDate = dates.Count == 0 ? null : dates.Max(),
                DuplicateGroups = duplicateGroups
            };
        }

        private static List<DuplicateGroup> FindDuplicates(IEnumerable<BookmarkLink> links)
        {
            return links
                .Where(l => !string.IsNullOrWhiteSpace(l.Url))
                .GroupBy(l => NormalizeUrl(l.Url))
                .Where(g => g.Count() > 1 && !string.IsNullOrWhiteSpace(g.Key))
                .OrderByDescending(g => g.Count())
                .ThenBy(g => g.Key)
                .Select(g => new DuplicateGroup
                {
                    NormalizedUrl = g.Key,
                    DisplayUrl = g.First().Url,
                    Items = g.Select(l => new DuplicateBookmark
                    {
                        Title = l.Title ?? string.Empty,
                        Url = l.Url ?? string.Empty,
                        Added = l.Added
                    })
                    .OrderBy(i => i.Added ?? DateTime.MaxValue)
                    .ToList()
                })
                .ToList();
        }

        private static string NormalizeUrl(string url)
        {
            if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
                return url.Trim().ToLowerInvariant();

            var builder = new UriBuilder(uri)
            {
                Scheme = uri.Scheme.ToLowerInvariant(),
                Host = uri.Host.ToLowerInvariant(),
                Port = uri.IsDefaultPort ? -1 : uri.Port,
                Fragment = string.Empty
            };

            var query = System.Web.HttpUtility.ParseQueryString(builder.Query);
            var keysToRemove = query.AllKeys
                .Where(k => k != null && (
                    k.StartsWith("utm_", StringComparison.OrdinalIgnoreCase)
                    || k.Equals("fbclid", StringComparison.OrdinalIgnoreCase)
                    || k.Equals("gclid", StringComparison.OrdinalIgnoreCase)
                    || k.Equals("mc_cid", StringComparison.OrdinalIgnoreCase)
                ))
                .ToList();
            foreach (var k in keysToRemove) query.Remove(k);
            builder.Query = query.ToString();

            return builder.Uri.ToString().TrimEnd('/').ToLowerInvariant();
        }
    }
}
