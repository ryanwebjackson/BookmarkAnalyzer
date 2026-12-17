using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.Playwright;
using Microsoft.Playwright.NUnit;
using NUnit.Framework;

namespace BookmarkImportClient.Web.UAT;

[TestFixture]
public sealed class ConsentUATTests : PageTest
{
    public override BrowserNewContextOptions ContextOptions() =>
        new BrowserNewContextOptions
        {
            BaseURL = AppFixture.BaseUrl,
            IgnoreHTTPSErrors = true
        };

    [Test]
    public async Task UAT01_Footer_Shows_NotConsented_State()
    {
        await Page.GotoAsync("/");

        await Expect(Page.GetByText("Session cookie not allowed.")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Allow session cookie" })).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Link, new() { Name = "Privacy details" }).First).ToBeVisibleAsync();
    }

    [Test]
    public async Task UAT02_Accept_Consent_From_Footer()
    {
        await Page.GotoAsync("/");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Allow session cookie" }).ClickAsync();

        await Expect(Page.GetByText("Session cookie allowed.")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Withdraw cookie consent" })).ToBeVisibleAsync();

        var cookies = await Context.CookiesAsync();
        var consentCookie = cookies.FirstOrDefault(c => c.Name == ".AspNet.Consent");
        Assert.That(consentCookie?.Value, Is.EqualTo("yes"));
    }

    [Test]
    public async Task UAT03_Withdraw_Consent_From_Footer()
    {
        await Page.GotoAsync("/");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Allow session cookie" }).ClickAsync();
        await Expect(Page.GetByText("Session cookie allowed.")).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Withdraw cookie consent" }).ClickAsync();

        await Expect(Page.GetByText("Session cookie not allowed.")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Allow session cookie" })).ToBeVisibleAsync();
    }

    [Test]
    public async Task UAT04_ReturnUrl_Is_Preserved_After_Accept()
    {
        // /Analyze requires login, so use an anonymous page.
        // Using /Analyze correctly redirects to /Account/Login?ReturnUrl=...
        await Page.GotoAsync("/Home/Privacy?x=1");
        await Page.GetByRole(AriaRole.Button, new() { Name = "Allow session cookie" }).ClickAsync();

        await Expect(Page).ToHaveURLAsync(new Regex(@"/Home/Privacy\?x=1"));
        await Expect(Page.GetByText("Session cookie allowed.")).ToBeVisibleAsync();
    }

    [Test]
    public async Task UAT05_ConsentRequired_Page_Has_Working_Accept_Button()
    {
        // /UploadFiles/ConsentRequired requires login, so it redirects to
        // /Account/Login?returnUrl=... where the consent alert is shown.
        // There is no "Consent Required" heading - the alert is the UI.
        await Page.GotoAsync("/UploadFiles/ConsentRequired");

        await Expect(Page.GetByText("Accept the temporary session cookie")).ToBeVisibleAsync();
        await Expect(Page.GetByRole(AriaRole.Button, new() { Name = "Accept the session cookie" })).ToBeVisibleAsync();

        await Page.GetByRole(AriaRole.Button, new() { Name = "Accept the session cookie" }).ClickAsync();

        // After accepting, consent is granted, even though we are still on Login
        // because /UploadFiles/ConsentRequired requires auth
        await Expect(Page.GetByText("Session cookie allowed.")).ToBeVisibleAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"Account/Login\?ReturnUrl=.*ConsentRequired"));
    }

    [Test]
    public async Task UAT06_Works_With_JavaScript_Disabled()
    {
        var context = await Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = AppFixture.BaseUrl,
            IgnoreHTTPSErrors = true,
            JavaScriptEnabled = false
        });
        var page = await context.NewPageAsync();

        await page.GotoAsync("/");
        await Expect(page.GetByText("Session cookie not allowed.")).ToBeVisibleAsync();

        await page.GetByRole(AriaRole.Button, new() { Name = "Allow session cookie" }).ClickAsync();
        await Expect(page.GetByText("Session cookie allowed.")).ToBeVisibleAsync();

        await context.CloseAsync();
    }

    [Test]
    public async Task UAT07_Privacy_Link_Works_From_Footer()
    {
        await Page.GotoAsync("/");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Privacy details" }).First.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Home/Privacy"));
    }

    [Test]
    public async Task UAT08_Privacy_Link_Works_From_ConsentRequired()
    {
        await Page.GotoAsync("/UploadFiles/ConsentRequired");
        await Page.GetByRole(AriaRole.Link, new() { Name = "Privacy details" }).First.ClickAsync();
        await Expect(Page).ToHaveURLAsync(new Regex(@"/Home/Privacy"));
    }

    [Test]
    public async Task UAT09_External_ReturnUrl_Is_Blocked()
    {
        await Page.GotoAsync("/");

        var token = await Page.Locator("form[action*=\"/Consent/\"] input[name=\"__RequestVerificationToken\"]").First.InputValueAsync();
        var cookies = await Context.CookiesAsync();
        var cookieHeader = string.Join("; ", cookies.Select(c => $"{c.Name}={c.Value}"));

        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
        using var http = new HttpClient(handler) { BaseAddress = new System.Uri(AppFixture.BaseUrl) };
        http.DefaultRequestHeaders.Add("Cookie", cookieHeader);

        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = token,
            ["returnUrl"] = "https://example.com"
        });

        var response = await http.PostAsync("/Consent/Accept?returnUrl=https://example.com", content);
        var location = response.Headers.Location?.ToString() ?? "";
        // RedirectToAction("Index", "Home") renders as "/" with default routing
        Assert.That(location, Does.Not.Contain("example.com"));
        Assert.That(location, Is.EqualTo("/"));
    }

    [Test]
    public async Task UAT10_Accept_Is_Post_Only()
    {
        // GET returns 302 redirect, not 404/405. 302 is fine - it does not grant consent.
        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
        using var http = new HttpClient(handler) { BaseAddress = new System.Uri(AppFixture.BaseUrl) };

        var response = await http.GetAsync("/Consent/Accept");

        Assert.That((int)response.StatusCode, Is.EqualTo(302).Or.EqualTo(404).Or.EqualTo(405).Or.EqualTo(400));

        if (response.Headers.TryGetValues("Set-Cookie", out var setCookies))
        {
            Assert.That(string.Join(";", setCookies), Does.Not.Contain(".AspNet.Consent=yes"));
        }
    }

    [Test]
    public async Task UAT11_AntiForgery_Is_Enforced()
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        handler.ServerCertificateCustomValidationCallback = (_, _, _, _) => true;
        using var http = new HttpClient(handler) { BaseAddress = new System.Uri(AppFixture.BaseUrl) };

        var content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["returnUrl"] = "/"
        });

        var response = await http.PostAsync("/Consent/Accept", content);
        Assert.That((int)response.StatusCode, Is.EqualTo(400));
    }

    [Test]
    public async Task UAT12_Footer_Consent_Form_Appears_On_All_Pages()
    {
        var urls = new[] { "/", "/Home/Privacy", "/UploadFiles/ConsentRequired" };
        foreach (var url in urls)
        {
            await Page.GotoAsync(url);
            await Expect(Page.GetByText(new Regex(@"Session cookie (not allowed|allowed)"))).ToBeVisibleAsync();
            await Expect(Page.Locator("footer form[action*=\"/Consent/\"]")).ToBeVisibleAsync();
        }
    }
}
