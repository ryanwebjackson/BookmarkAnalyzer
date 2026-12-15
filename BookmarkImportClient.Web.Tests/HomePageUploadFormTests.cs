using System;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class HomePageUploadFormTests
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

        private WebApplicationFactory<Program> _factory;

        [OneTimeSetUp]
        public void CreateFactory()
        {
            _factory = new WebApplicationFactory<Program>();
        }

        [OneTimeTearDown]
        public void DisposeFactory()
        {
            _factory?.Dispose();
        }

        private HttpClient CreateClient() =>
            _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                // An https base address avoids the HTTPS-redirection middleware.
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        private async Task<string> GetHomePageHtmlAsync()
        {
            using var client = CreateClient();
            var response = await client.GetAsync("/");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            return await response.Content.ReadAsStringAsync();
        }

        private static string FindUploadFormTag(string html)
        {
            var match = Regex.Match(
                html,
                "<form\\b[^>]*enctype=\"multipart/form-data\"[^>]*>",
                RegexOptions.IgnoreCase | RegexOptions.Singleline);
            Assert.That(match.Success, Is.True, "The home page should contain a multipart upload form.");
            return match.Value;
        }

        private static string GetAttribute(string tag, string attributeName)
        {
            var match = Regex.Match(tag, "\\b" + attributeName + "=\"([^\"]*)\"", RegexOptions.IgnoreCase);
            return match.Success ? WebUtility.HtmlDecode(match.Groups[1].Value) : null;
        }

        [Test]
        public async Task HomePage_UploadForm_PostsToTheUploadFilesEndpoint()
        {
            var html = await GetHomePageHtmlAsync();
            var form = FindUploadFormTag(html);

            Assert.That(GetAttribute(form, "action"), Is.EqualTo("/UploadFiles"));
            Assert.That(GetAttribute(form, "method"), Is.EqualTo("post").IgnoreCase);
        }

        [Test]
        public async Task HomePage_UploadForm_HasMultipleFileInputNamedFiles()
        {
            var html = await GetHomePageHtmlAsync();

            // The controller action binds uploads through a parameter named "files".
            Assert.That(
                Regex.IsMatch(
                    html,
                    "<input\\b[^>]*type=\"file\"[^>]*name=\"files\"[^>]*multiple",
                    RegexOptions.IgnoreCase),
                Is.True);
        }

        [Test]
        public async Task HomePage_AnalyzeLink_StillPointsToAnalyze()
        {
            var html = await GetHomePageHtmlAsync();

            // Guards the second asp-action="Index" in the view, which must NOT change to "Post".
            Assert.That(
                Regex.IsMatch(
                    html,
                    "<a\\b[^>]*href=\"/Analyze\"[^>]*>\\s*Analyze\\s*</a>",
                    RegexOptions.IgnoreCase),
                Is.True);
        }

        [Test]
        public async Task UploadForm_SubmittingABookmarksFile_RedirectsToAnalysis()
        {
            using var client = CreateClient();
            var homePage = await client.GetAsync("/");
            Assert.That(homePage.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var html = await homePage.Content.ReadAsStringAsync();
            var action = GetAttribute(FindUploadFormTag(html), "action");
            Assert.That(action, Is.Not.Null.And.Not.Empty);

            var bytes = Encoding.UTF8.GetBytes(FlatBookmarksHtml);
            using var content = new MultipartFormDataContent();
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue("text/html");
            content.Add(file, "files", "bookmarks.html");

            var response = await client.PostAsync(action, content);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/Analyze"));

            var analysisPage = await client.GetAsync(response.Headers.Location);
            Assert.That(analysisPage.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(analysisPage.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/html"));
            var analysisHtml = await analysisPage.Content.ReadAsStringAsync();
            Assert.That(analysisHtml, Does.Contain("id=\"file-names\">bookmarks.html"));
            Assert.That(analysisHtml, Does.Contain($"id=\"file-size\">{bytes.Length} bytes"));
            Assert.That(analysisHtml, Does.Contain("id=\"uploaded-at\">"));
            Assert.That(analysisHtml, Does.Contain("id=\"link-count\">3"));
            Assert.That(analysisHtml, Does.Contain("id=\"earliest-bookmark-date\">2020-09-13 12:26:40Z"));
            Assert.That(analysisHtml, Does.Contain("id=\"latest-bookmark-date\">2020-09-13 12:26:42Z"));
        }
    }
}
