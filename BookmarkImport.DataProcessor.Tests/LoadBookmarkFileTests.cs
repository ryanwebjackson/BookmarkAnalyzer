using System;
using System.IO;
using System.Linq;
using DataPersistence;
using NUnit.Framework;
using ProcessorMain = BookmarkDataProcessor.Main;

namespace BookmarkDataProcessor.Tests
{
    [TestFixture]
    public class LoadBookmarkFileTests
    {
        // LoadNetscapeStyleBookmarkFile always saves under this username.
        private const string ImportUser = "ryjackson";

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
            _tempDir = Path.Combine(Path.GetTempPath(), "bookmark-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            try
            {
                Directory.Delete(_tempDir, true);
            }
            catch (IOException)
            {
                // LoadNetscapeStyleBookmarkFile never closes its FileStream, so Windows may keep the file locked.
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        private string WriteSampleFile(string html)
        {
            var path = Path.Combine(_tempDir, "bookmarks.html");
            File.WriteAllText(path, html);
            return path;
        }

        [Test]
        public void LoadNetscapeStyleBookmarkFile_FlatFileWithThreeLinks_ReturnsThree()
        {
            var path = WriteSampleFile(FlatBookmarksHtml);

            var recordsLoaded = ProcessorMain.LoadNetscapeStyleBookmarkFile(path);

            Assert.That(recordsLoaded, Is.EqualTo(3));
        }

        [Test]
        public void LoadNetscapeStyleBookmarkFile_FileWithFolder_CountsTopLevelItemsOnly()
        {
            // Characterization test: documents how the count behaves today.
            // One link plus one folder (holding two links) at the top level is expected to give 2.
            var path = WriteSampleFile(NestedBookmarksHtml);

            var recordsLoaded = ProcessorMain.LoadNetscapeStyleBookmarkFile(path);

            Assert.That(recordsLoaded, Is.EqualTo(2));
        }

        [Test]
        public void LoadNetscapeStyleBookmarkFile_SavesLoadedItemsToTheStore()
        {
            var path = WriteSampleFile(FlatBookmarksHtml);
            var before = BookmarkStore.GetBookmarkItemsForUser(ImportUser).Count();

            var recordsLoaded = ProcessorMain.LoadNetscapeStyleBookmarkFile(path);
            var after = BookmarkStore.GetBookmarkItemsForUser(ImportUser).Count();

            Assert.That(after - before, Is.EqualTo(recordsLoaded));
        }

        [Test]
        public void LoadNetscapeStyleBookmarkFile_MissingFile_ThrowsFileNotFound()
        {
            var missingPath = Path.Combine(_tempDir, "missing.html");

            Assert.That(
                () => ProcessorMain.LoadNetscapeStyleBookmarkFile(missingPath),
                Throws.TypeOf<FileNotFoundException>());
        }
    }
}
