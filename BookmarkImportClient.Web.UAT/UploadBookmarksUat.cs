using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace BookmarkImportClient.Web.UAT
{
    [TestFixture]
    [Category("UAT")]
    public class UploadBookmarksUat : PageTest
    {
        private const string BookmarksHtml = """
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

        public override BrowserNewContextOptions ContextOptions() =>
            new BrowserNewContextOptions
            {
                BaseURL = AppFixture.BaseUrl,
                IgnoreHTTPSErrors = true
            };


        //DEBUG
[SetUp]
public async Task SignInBeforeEachTest()
{
    await Page.GotoAsync("/Account/Register");
    await Page.GetByLabel("Email").FillAsync($"uat-{Guid.NewGuid():N}@example.com");
    await Page.GetByLabel("Password", new() { Exact = true }).FillAsync("Uat!SecurePassword123");
    await Page.GetByLabel("Confirm password").FillAsync("Uat!SecurePassword123");
    await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();

    try
    {
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }))
            .ToBeVisibleAsync(new() { Timeout = 10_000 });
    }
    catch (PlaywrightException)
    {
        var cookies = await Context.CookiesAsync();
        var errors = await Page.Locator(".text-danger").AllInnerTextsAsync();
        Assert.Fail(
            $"Sign-in did not complete. URL: {Page.Url}. " +
            $"Cookies: {string.Join(", ", cookies.Select(c => c.Name))}. " +
            $"Validation errors: {string.Join(" | ", errors)}");
    }
}
        /*
        [SetUp]
        public async Task SignInBeforeEachTest()
        {
            await Page.GotoAsync("/Account/Register");
            await Page.GetByLabel("Email").FillAsync($"uat-{Guid.NewGuid():N}@example.com");
            await Page.GetByLabel("Password", new() { Exact = true }).FillAsync("Uat!SecurePassword123");
            await Page.GetByLabel("Confirm password").FillAsync("Uat!SecurePassword123");
            await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();
        }
        */

        [Test]
        public async Task HomePage_ShowsTheUploadForm()
        {
            await Page.GotoAsync("/");

            await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Upload Files" })).ToBeVisibleAsync();
            await Expect(Page.Locator("input[type=file]")).ToBeVisibleAsync();
            await Expect(Page.Locator("input[type=submit]")).ToBeVisibleAsync();
        }

        [Test]
        public async Task UploadingABookmarksFile_ShowsTheResultWithinTheWebsite()
        {
            await Page.GotoAsync("/");
            await Expect(Page.Locator("#cookieConsent")).ToBeVisibleAsync();
            await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Accept the session cookie" })).ToBeVisibleAsync();
            await Page.GetByRole(AriaRole.Button, new() { Name = "Accept the session cookie" }).ClickAsync();
            await Expect(Page.Locator("#cookieConsent")).ToBeHiddenAsync();
            Assert.That(
                await Page.EvaluateAsync<bool>("() => document.cookie.includes('.AspNet.Consent=yes')"),
                Is.True,
                "The consent cookie should be stored before the upload.");

            await Page.SetInputFilesAsync("input[type=file]", new FilePayload
            {
                Name = "bookmarks.html",
                MimeType = "text/html",
                Buffer = Encoding.UTF8.GetBytes(BookmarksHtml)
            });
            await Page.ClickAsync("input[type=submit]");

            await Expect(Page).ToHaveURLAsync(new Regex("/Analyze$"));
            await Expect(Page).ToHaveTitleAsync("Bookmark Analysis - BookmarkAnalyzer");
            await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bookmark Analysis" })).ToBeVisibleAsync();
            await Expect(Page.Locator("#file-size"))
                .ToHaveTextAsync($"{Encoding.UTF8.GetByteCount(BookmarksHtml)} bytes");
            await Expect(Page.Locator("#uploaded-at")).ToBeVisibleAsync();
            await Expect(Page.Locator("#link-count")).ToHaveTextAsync("3");
            await Expect(Page.Locator("#earliest-bookmark-date")).ToHaveTextAsync("2020-09-13 12:26:40Z");
            await Expect(Page.Locator("#latest-bookmark-date")).ToHaveTextAsync("2020-09-13 12:26:42Z");
            await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "BookmarkAnalyzer" }))
                .ToBeVisibleAsync();
        }

        [Test]
        public async Task UploadingWithoutConsentExplainsThatConsentIsRequired()
        {
            await Page.GotoAsync("/");
            await Page.SetInputFilesAsync("input[type=file]", new FilePayload
            {
                Name = "bookmarks.html",
                MimeType = "text/html",
                Buffer = Encoding.UTF8.GetBytes(BookmarksHtml)
            });
            await Page.ClickAsync("input[type=submit]");

            await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Consent Required" })).ToBeVisibleAsync();
            await Expect(Page.Locator("#consent-required"))
                .ToContainTextAsync("Accept the session cookie");
            await Expect(Page.Locator("#cookieConsent")).ToBeVisibleAsync();
        }

        [Test]
        public async Task AnalyzeLink_OpensTheAnalyzePage()
        {
            await Page.GotoAsync("/");
            await Page.GetByRole(AriaRole.Button, new() { Name = "Accept the session cookie" }).ClickAsync();

            await Page.Locator("#main-navbar")
                .GetByRole(AriaRole.Link, new() { Name = "Analyze", Exact = true }).ClickAsync();

            await Expect(Page.Locator("#no-upload"))
                .ToContainTextAsync("Upload a bookmark export to see its analysis.");
        }
    }
}
