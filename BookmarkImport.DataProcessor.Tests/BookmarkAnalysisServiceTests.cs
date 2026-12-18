using System;
using System.IO;
using System.Linq;
using System.Text;
using BookmarksManager;
using NUnit.Framework;

namespace BookmarkDataProcessor.Tests
{
    [TestFixture]
    public class BookmarkAnalysisServiceTests
    {
        private readonly BookmarkAnalysisService _service = new();

        // ---- helpers -------------------------------------------------------

        private static string Link(string url, string title = "Title", long? addDate = null)
        {
            var date = addDate.HasValue ? $" ADD_DATE=\"{addDate.Value}\"" : string.Empty;
            return $"<DT><A HREF=\"{url}\"{date}>{title}</A>";
        }

        private static BookmarkFolder Load(params string[] linkLines)
        {
            var html = "<!DOCTYPE NETSCAPE-Bookmark-file-1>\n"
                + "<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\n"
                + "<TITLE>Bookmarks</TITLE>\n<H1>Bookmarks</H1>\n<DL><p>\n"
                + string.Join("\n", linkLines)
                + "\n</DL><p>";
            using var stream = new MemoryStream(Encoding.UTF8.GetBytes(html));
            return new NetscapeBookmarkFileLoader().Load(stream);
        }

        // ---- Analyze: counts and dates -------------------------------------

        [Test]
        public void Analyze_NullInput_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => _service.Analyze(null));
        }

        [Test]
        public void Analyze_NoFiles_ReturnsEmptyResult()
        {
            var result = _service.Analyze(Array.Empty<BookmarkFolder>());

            Assert.That(result.LinkCount, Is.EqualTo(0));
            Assert.That(result.EarliestBookmarkDate, Is.Null);
            Assert.That(result.LatestBookmarkDate, Is.Null);
            Assert.That(result.DuplicateGroups, Is.Empty);
            Assert.That(result.DuplicateCount, Is.EqualTo(0));
        }

        [Test]
        public void Analyze_CountsLinksAcrossFilesAndNestedFolders()
        {
            var flat = Load(Link("https://example.com/one"), Link("https://example.com/two"));
            var nested = Load(
                Link("https://example.com/top"),
                "<DT><H3>Reading List</H3>\n<DL><p>\n" + Link("https://example.com/a") + "\n</DL><p>");

            var result = _service.Analyze(new[] { flat, nested });

            Assert.That(result.LinkCount, Is.EqualTo(4));
        }

        [Test]
        public void Analyze_ReportsEarliestAndLatestAddDates()
        {
            var file = Load(
                Link("https://example.com/b", addDate: 1600000500),
                Link("https://example.com/a", addDate: 1600000000),
                Link("https://example.com/c", addDate: 1600001000));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.EarliestBookmarkDate, Is.Not.Null);
            Assert.That(result.LatestBookmarkDate, Is.Not.Null);
            Assert.That(result.LatestBookmarkDate.Value - result.EarliestBookmarkDate.Value,
                Is.EqualTo(TimeSpan.FromSeconds(1000)));
        }

        [Test]
        public void Analyze_LinksWithoutAddDates_ReturnsNullDates()
        {
            var file = Load(Link("https://example.com/a"), Link("https://example.com/b"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.LinkCount, Is.EqualTo(2));
            Assert.That(result.EarliestBookmarkDate, Is.Null);
            Assert.That(result.LatestBookmarkDate, Is.Null);
        }

        // ---- Duplicates: detection -----------------------------------------

        [Test]
        public void Analyze_UniqueLinks_ReportsNoDuplicates()
        {
            var file = Load(Link("https://example.com/a"), Link("https://example.com/b"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Is.Empty);
            Assert.That(result.DuplicateCount, Is.EqualTo(0));
        }

        [Test]
        public void Analyze_ExactDuplicateUrls_FormsOneGroup()
        {
            var file = Load(
                Link("https://example.com/a", "First"),
                Link("https://example.com/a", "Second"),
                Link("https://example.com/other"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Has.Count.EqualTo(1));
            Assert.That(result.DuplicateGroups[0].Count, Is.EqualTo(2));
            Assert.That(result.DuplicateCount, Is.EqualTo(1));
        }

        [Test]
        public void Analyze_DuplicatesAcrossFiles_AreGroupedTogether()
        {
            var first = Load(Link("https://example.com/a"));
            var second = Load(Link("https://example.com/a"));

            var result = _service.Analyze(new[] { first, second });

            Assert.That(result.DuplicateGroups, Has.Count.EqualTo(1));
            Assert.That(result.DuplicateGroups[0].Count, Is.EqualTo(2));
        }

        [Test]
        public void Analyze_DuplicatesInNestedFolders_AreFound()
        {
            var file = Load(
                Link("https://example.com/a"),
                "<DT><H3>Folder</H3>\n<DL><p>\n" + Link("https://example.com/a") + "\n</DL><p>");

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Has.Count.EqualTo(1));
        }

        [Test]
        public void Analyze_DuplicateCount_IsExtraCopiesNotTotalLinks()
        {
            var file = Load(
                Link("https://example.com/a"), Link("https://example.com/a"), Link("https://example.com/a"),
                Link("https://example.com/b"), Link("https://example.com/b"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Has.Count.EqualTo(2));
            Assert.That(result.DuplicateCount, Is.EqualTo(3)); // (3 - 1) + (2 - 1)
        }

        // ---- Duplicates: URL normalization ---------------------------------

        [Test]
        public void Analyze_IgnoresCaseTrailingSlashFragmentAndDefaultPort()
        {
            var file = Load(
                Link("https://Example.com/Page/"),
                Link("https://example.com/page#section"),
                Link("https://example.com:443/page"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Has.Count.EqualTo(1));
            Assert.That(result.DuplicateGroups[0].Count, Is.EqualTo(3));
        }

        [Test]
        public void Analyze_IgnoresTrackingParameters()
        {
            var file = Load(
                Link("https://example.com/a?id=1&utm_source=news&UTM_medium=email"),
                Link("https://example.com/a?id=1&fbclid=abc"),
                Link("https://example.com/a?gclid=xyz&id=1&mc_cid=123"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Has.Count.EqualTo(1));
            Assert.That(result.DuplicateGroups[0].Count, Is.EqualTo(3));
        }

        [Test]
        public void Analyze_DifferentMeaningfulQueryParameters_AreNotDuplicates()
        {
            var file = Load(
                Link("https://example.com/a?id=1"),
                Link("https://example.com/a?id=2"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Is.Empty);
        }

        [Test]
        public void Analyze_DifferentSchemesOrHosts_AreNotDuplicates()
        {
            var file = Load(
                Link("https://example.com/a"),
                Link("http://example.com/a"),
                Link("https://www.example.com/a"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Is.Empty);
        }

        [Test]
        public void Analyze_NonAbsoluteUrls_FallBackToCaseInsensitiveMatch()
        {
            var file = Load(Link("Foo/Bar"), Link("foo/bar"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups, Has.Count.EqualTo(1));
        }

        // ---- Duplicates: output shape and ordering -------------------------

        [Test]
        public void Analyze_Groups_AreOrderedByCountDescendingThenUrl()
        {
            var file = Load(
                Link("https://example.com/b"), Link("https://example.com/b"),
                Link("https://example.com/a"), Link("https://example.com/a"),
                Link("https://example.com/c"), Link("https://example.com/c"), Link("https://example.com/c"));

            var result = _service.Analyze(new[] { file });

            Assert.That(result.DuplicateGroups.Select(g => g.Count), Is.EqualTo(new[] { 3, 2, 2 }));
            Assert.That(result.DuplicateGroups[0].NormalizedUrl, Does.Contain("/c"));
            Assert.That(result.DuplicateGroups[1].NormalizedUrl, Does.Contain("/a"));
            Assert.That(result.DuplicateGroups[2].NormalizedUrl, Does.Contain("/b"));
        }

        [Test]
        public void Analyze_GroupItems_AreOrderedByAddedDateWithUndatedLast()
        {
            var file = Load(
                Link("https://example.com/a", "Undated"),
                Link("https://example.com/a", "Newer", 1600000500),
                Link("https://example.com/a", "Older", 1600000000));

            var result = _service.Analyze(new[] { file });

            var titles = result.DuplicateGroups.Single().Items.Select(i => i.Title).ToList();
            Assert.That(titles, Is.EqualTo(new[] { "Older", "Newer", "Undated" }));
        }

        [Test]
        public void Analyze_GroupItems_KeepOriginalTitleUrlAndDate()
        {
            var file = Load(
                Link("https://Example.com/A", "My Title", 1600000000),
                Link("https://example.com/a/", "Other Title"));

            var result = _service.Analyze(new[] { file });

            var group = result.DuplicateGroups.Single();
            var dated = group.Items.Single(i => i.Title == "My Title");
            Assert.That(dated.Url, Is.EqualTo("https://Example.com/A"));
            Assert.That(dated.Added, Is.Not.Null);
            var undated = group.Items.Single(i => i.Title == "Other Title");
            Assert.That(undated.Added, Is.Null);
            Assert.That(group.DisplayUrl, Is.AnyOf("https://Example.com/A", "https://example.com/a/"));
        }

        [Test]
        public void Analyze_CalledTwiceOnSameFiles_ReturnsSameResult()
        {
            var file = Load(Link("https://example.com/a"), Link("https://example.com/a"));

            var first = _service.Analyze(new[] { file });
            var second = _service.Analyze(new[] { file });

            Assert.That(second.LinkCount, Is.EqualTo(first.LinkCount));
            Assert.That(second.DuplicateCount, Is.EqualTo(first.DuplicateCount));
        }
    }
}
