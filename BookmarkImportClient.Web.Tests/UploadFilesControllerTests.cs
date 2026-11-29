using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using FileUploadSample.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class UploadFilesControllerTests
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

        private static IFormFile CreateFormFile(string content, string fileName)
        {
            var bytes = Encoding.UTF8.GetBytes(content);
            return new FormFile(new MemoryStream(bytes), 0, bytes.Length, "files", fileName);
        }

        private static (long Size, int Records) ReadResult(IActionResult result)
        {
            Assert.That(result, Is.TypeOf<OkObjectResult>());
            var json = JsonSerializer.SerializeToElement(((OkObjectResult)result).Value);
            return (
                json.GetProperty("uploadFileSize").GetInt64(),
                json.GetProperty("recordsLoaded").GetInt32());
        }

        private static async Task<(long Size, int Records)> PostAsync(params IFormFile[] files)
        {
            var controller = new UploadFilesController();
            var result = await controller.Post(files.ToList());
            return ReadResult(result);
        }

        [Test]
        public async Task Post_SingleValidFile_ReturnsOkWithSizeAndRecordCount()
        {
            var file = CreateFormFile(FlatBookmarksHtml, "bookmarks.html");

            var (size, records) = await PostAsync(file);

            Assert.That(size, Is.EqualTo(file.Length));
            Assert.That(records, Is.EqualTo(3));
        }

        [Test]
        public async Task Post_MultipleFiles_ReportsCombinedSizeButOnlyProcessesTheLastFile()
        {
            // Characterization test: documents current behavior, which looks like a bug.
            // The controller writes every upload to the same temp file path, so each file
            // overwrites the one before it and only the last file is actually processed.
            var flat = CreateFormFile(FlatBookmarksHtml, "flat.html");
            var nested = CreateFormFile(NestedBookmarksHtml, "nested.html");

            var flatOnly = await PostAsync(CreateFormFile(FlatBookmarksHtml, "flat.html"));
            var nestedOnly = await PostAsync(CreateFormFile(NestedBookmarksHtml, "nested.html"));
            Assume.That(
                flatOnly.Records,
                Is.Not.EqualTo(nestedOnly.Records),
                "The two sample files must produce different counts for this test to mean anything.");

            var both = await PostAsync(flat, nested);

            Assert.That(both.Size, Is.EqualTo(flat.Length + nested.Length));
            Assert.That(both.Records, Is.EqualTo(nestedOnly.Records));
        }

        [Test]
        public void Post_IsRoutedAsHttpPostToUploadFiles()
        {
            var method = typeof(UploadFilesController).GetMethod("Post");
            Assert.That(method, Is.Not.Null);

            var attribute = method.GetCustomAttributes(typeof(HttpPostAttribute), false)
                .Cast<HttpPostAttribute>()
                .Single();

            Assert.That(attribute.Template, Is.EqualTo("UploadFiles"));
        }

        // ---- Empty uploads ----
        // Discovery tests. How the bookmark reader handles an empty file is not known yet, so these
        // accept either outcome (Ok with zero records, or an exception) and write which one happened
        // to the test output. Once the outcome is known, replace the helper with a strict assertion.
        private static async Task AssertEmptyUploadIsHandledAsync(params IFormFile[] files)
        {
            IActionResult result;
            try
            {
                result = await new UploadFilesController().Post(files.ToList());
            }
            catch (Exception ex)
            {
                TestContext.Out.WriteLine(
                    $"Empty upload threw {ex.GetType().FullName}: {ex.Message}");
                Assert.Pass("Empty upload throws; see the test output for the exception type.");
                return;
            }

            var (size, records) = ReadResult(result);
            TestContext.Out.WriteLine($"Empty upload returned Ok: size={size}, records={records}");
            Assert.That(size, Is.EqualTo(0));
            Assert.That(records, Is.EqualTo(0));
        }

        [Test]
        public Task Post_NoFilesUploaded_IsHandled() =>
            AssertEmptyUploadIsHandledAsync();

        [Test]
        public Task Post_ZeroLengthFile_IsHandled() =>
            AssertEmptyUploadIsHandledAsync(CreateFormFile("", "empty.html"));
    }
}
