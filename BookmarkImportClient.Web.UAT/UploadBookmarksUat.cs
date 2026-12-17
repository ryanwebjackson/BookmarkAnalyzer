using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace BookmarkImportClient.Web.UAT;

[Parallelizable(ParallelScope.Self)]
[TestFixture]
public class UploadBookmarksUat : PageTest
{
    // --- Adjust these 3 to match your existing setup if needed ---
    private const string BaseUrl = "http://localhost:5000";
    private const string TestEmail = "uat@example.com";
    private const string TestPassword = "Uat12345!";
    // ------------------------------------------------------------

    [Test]
    public async Task HomePage_ShowsTheUploadForm()
    {
        await Page.GotoAsync($"{BaseUrl}/");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bookmark Analysis" }))
            .ToBeVisibleAsync();

        await Expect(Page.Locator("input[type='file']"))
            .ToBeVisibleAsync();
    }

    [Test]
    public async Task AnalyzeLink_OpensTheAnalyzePage()
    {
        await Page.GotoAsync($"{BaseUrl}/");

        // FIX: Exact = true stops "BookmarkAnalyzer" (the brand link)
        // from also matching "Analyze"
        await Page.GetByRole(AriaRole.Link, new() { Name = "Analyze", Exact = true })
            .ClickAsync();

        await Expect(Page).ToHaveURLAsync("**/Analyze");
        await Expect(Page).ToHaveTitleAsync("Bookmark Analysis - BookmarkAnalyzer");
    }

    [Test]
    public async Task UploadingABookmarksFile_ShowsTheResultWithinTheWebsite()
    {
        await Page.GotoAsync($"{BaseUrl}/");

        await AcceptConsentIfPresentAsync();
        await SignInIfNeededAsync();

        var filePath = CreateBookmarksFile();

        await Page.SetInputFilesAsync("input[type='file']", filePath);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Upload" }).ClickAsync();

        // FIX: updated for the BookmarkAnalyzer rebrand
        await Expect(Page).ToHaveTitleAsync("Bookmark Analysis - BookmarkAnalyzer");

        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bookmark Analysis" }))
            .ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Latest upload" }))
            .ToBeVisibleAsync();
        await Expect(Page.Locator("text=bookmarks.html"))
            .ToBeVisibleAsync();
    }

    [Test]
    public async Task UploadingWithoutConsentExplainsThatConsentIsRequired()
    {
        await Page.GotoAsync($"{BaseUrl}/");

        // Do NOT accept consent in this test
        await SignInIfNeededAsync();

        var filePath = CreateBookmarksFile();

        await Page.SetInputFilesAsync("input[type='file']", filePath);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Upload" }).ClickAsync();

        await Expect(Page.Locator("text=consent"))
            .ToBeVisibleAsync();
    }

    // --- Helpers ---

    private async Task AcceptConsentIfPresentAsync()
    {
        var acceptButton = Page.GetByRole(AriaRole.Button, new() { Name = "Allow session cookie" });
        if (await acceptButton.CountAsync() > 0)
        {
            await acceptButton.First.ClickAsync();
        }
    }

    private async Task SignInIfNeededAsync()
    {
        // Already signed in?
        if (await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).CountAsync() > 0)
        {
            return;
        }

        var signInLink = Page.GetByRole(AriaRole.Link, new() { Name = "Sign in", Exact = true });
        if (await signInLink.CountAsync() == 0)
        {
            return;
        }

        await signInLink.ClickAsync();

        await Page.GetByLabel("Email").FillAsync(TestEmail);
        await Page.GetByLabel("Password").FillAsync(TestPassword);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in", Exact = true }).ClickAsync();
    }

    private static string CreateBookmarksFile()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bookmarks-{Guid.NewGuid():N}.html");

        // Minimal Netscape bookmark export with 3 links
        var html =
            "<!DOCTYPE NETSCAPE-Bookmark-file-1>\n" +
            "<META HTTP-EQUIV=\"Content-Type\" CONTENT=\"text/html; charset=UTF-8\">\n" +
            "<TITLE>Bookmarks</TITLE>\n" +
            "<H1>Bookmarks</H1>\n" +
            "<DL><p>\n" +
            "    <DT><A HREF=\"https://example.com/1\" ADD_DATE=\"1599992800\">Example 1</A>\n" +
            "    <DT><A HREF=\"https://example.com/2\" ADD_DATE=\"1599992801\">Example 2</A>\n" +
            "    <DT><A HREF=\"https://example.com/3\" ADD_DATE=\"1599992802\">Example 3</A>\n" +
            "</DL><p>\n";

        File.WriteAllText(path, html);
        return path;
    }
}
