using System;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace BookmarkImportClient.Web.UAT;

[TestFixture]
[Category("UAT")]
public sealed class AuthenticationUat : PageTest
{
    public override BrowserNewContextOptions ContextOptions() =>
        new BrowserNewContextOptions
        {
            BaseURL = AppFixture.BaseUrl,
            IgnoreHTTPSErrors = true
        };

    [Test]
    public async Task VisitorCanRegisterSignInAndSignOut()
    {
        var email = $"uat-{Guid.NewGuid():N}@example.com";
        const string password = "Uat!SecurePassword123";

        await Page.GotoAsync("/Account/Register");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Create account" })).ToBeVisibleAsync();
        await Page.GetByLabel("Email").FillAsync(email);
        await Page.GetByLabel("Password", new() { Exact = true }).FillAsync(password);
        await Page.GetByLabel("Confirm password").FillAsync(password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Create account" }).ClickAsync();

        await Expect(Page.GetByText(email, new() { Exact = true })).ToBeVisibleAsync();
        await Page.GotoAsync("/Analyze");
        await Expect(Page.GetByRole(AriaRole.Heading, new() { Name = "Bookmark Analysis" })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Accept the session cookie" }).ClickAsync();
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign out" }).ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex("/Account/Login$"));

        await Page.GotoAsync("/Analyze");
        await Expect(Page).ToHaveURLAsync(new Regex("/Account/Login\\?ReturnUrl="));
        await Page.GetByLabel("Email").FillAsync(email);
        await Page.GetByLabel("Password", new() { Exact = true }).FillAsync(password);
        await Page.GetByRole(AriaRole.Button, new() { Name = "Sign in" }).ClickAsync();

        await Expect(Page.GetByText(email, new() { Exact = true })).ToBeVisibleAsync();
    }
}
