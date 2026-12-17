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

        // FIXED: no options object needed for Page.Locator()
        await Expect(Page.Locator("text=consent"))
            .ToBeVisibleAsync();
    }

    // --- Helpers ---
