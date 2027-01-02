using System;
using System.IO;
using System.Linq;
using NUnit.Framework;

namespace BookmarkDataProcessor.Tests
{
    [TestFixture]
    public class LoadBookmarkFileTests
    {
        private const string FlatBookmarksHtml = """
            <!DOCTYPE NETSCAPE-Bookmark-file-1>
            <META HTTP-EQUIV="Content-Type" CONTENT="text/html; charset=UTF-8">
            <TITLE>Bookmarks</TITLE>
            <H1>Bookmarks</H1>
            <DL><p>
                <DT><A HREF="https://example.com/one" ADD_DATE="1600000000">Example One</A>
                <DT><A HREF="https://example.com/two" ADD_DATE="1600000001">Example Two</A>
                <DT><A HREF="https://example.com/three" ADD_DATE="1600000002">Example Three</A>
            </DL><p>
            """;

        private const string NestedBookmarksHtml = """
            <!DOCTYPE NETSCAPE-Bookmark-file-1>
            <META HTTP-EQUIV="Content-Type" CONTENT="text/html; charset=UTF-8">
            <TITLE>Bookmarks</TITLE>
            <H1>Bookmarks</H1>
            <DL><p>
                <DT><A HREF="https://example.com/top" ADD_DATE="1600000000">Top Level Link</A>
                <DT><H3 ADD_DATE="1600000001">Reading List</H3>
                <DL><p>
                    <DT><A HREF="https://example.com/a" ADD_DATE="1600000002">Article A</A>
                    <DT><A HREF="https://example.com/b" ADD_DATE="1600000003">Article B</A>
                </DL><p>
            </DL><p>
            """;

        private string _tempDir = "";

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(
                Path.GetTempPath(),
                "bookmark-tests-" + Guid.NewGuid().ToString("N")
            );
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                Directory.Delete(_tempDir, true);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private string WriteSampleFile(string html)
        {
            var path = Path.Combine(_tempDir, "bookmarks.html");
            File.WriteAllText(path, html);
            return path;
        }

        [Test]
        public void Load_FlatFileWithThreeLinks_ReturnsThreeLinks()
        {
            var path = WriteSampleFile(FlatBookmarksHtml);
            using var stream = File.OpenRead(path);

            var folder = new NetscapeBookmarkFileLoader().Load(stream);

            Assert.That(folder.AllLinks.Count(), Is.EqualTo(3));
        }

        [Test]
        public void Load_FileWithFolder_PreservesTopLevelAndNestedItems()
        {
            var path = WriteSampleFile(NestedBookmarksHtml);
            using var stream = File.OpenRead(path);

            var folder = new NetscapeBookmarkFileLoader().Load(stream);

            Assert.That(folder.Count, Is.EqualTo(2));
            Assert.That(folder.AllLinks.Count(), Is.EqualTo(3));
        }

        [Test]
        public void Load_MissingFile_ThrowsFileNotFound()
        {
            var missingPath = Path.Combine(_tempDir, "missing.html");

            Assert.That(
                () => {
                    using var stream = File.OpenRead(missingPath);
                    new NetscapeBookmarkFileLoader().Load(stream);
                },
                Throws.TypeOf<FileNotFoundException>()
            );
        }
    }
}
