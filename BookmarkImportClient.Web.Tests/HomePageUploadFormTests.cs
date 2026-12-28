using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
        private string _identityDatabasePath;
        private string _dataProtectionKeysPath;
        private readonly Dictionary<string, string> _previousEnvironmentValues = new();

        [OneTimeSetUp]
        public void CreateFactory()
        {
            _identityDatabasePath = Path.Combine(
                Path.GetTempPath(),
                $"bookmark-analyzer-tests-{Guid.NewGuid():N}.db");
            _dataProtectionKeysPath = _identityDatabasePath + "-keys";
            SetEnvironmentValue("Authentication__DatabasePath", _identityDatabasePath);
            SetEnvironmentValue("Authentication__DataProtectionKeysPath", _dataProtectionKeysPath);
            SetEnvironmentValue("Authentication__Google__ClientId", "google-test-client-id");
            SetEnvironmentValue("Authentication__Google__ClientSecret", "google-test-client-secret");
            _factory = new WebApplicationFactory<Program>();
        }

        [OneTimeTearDown]
        public void DisposeFactory()
        {
            _factory?.Dispose();
            if (File.Exists(_identityDatabasePath))
            {
                File.Delete(_identityDatabasePath);
            }

            if (Directory.Exists(_dataProtectionKeysPath))
            {
                Directory.Delete(_dataProtectionKeysPath, recursive: true);
            }

            foreach (var (name, value) in _previousEnvironmentValues)
            {
                Environment.SetEnvironmentVariable(name, value);
            }
        }

        private HttpClient CreateClient() =>
            _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                // An https base address avoids the HTTPS-redirection middleware.
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false
            });

        private void SetEnvironmentValue(string name, string value)
        {
            _previousEnvironmentValues[name] = Environment.GetEnvironmentVariable(name);
            Environment.SetEnvironmentVariable(name, value);
        }

        private async Task<string> GetHomePageHtmlAsync()
        {
            using var client = await CreateAuthenticatedClientAsync();
            var response = await client.GetAsync("/");
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            return await response.Content.ReadAsStringAsync();
        }

        private async Task<HttpClient> CreateAuthenticatedClientAsync()
        {
            var client = CreateClient();
            var registerPage = await client.GetAsync("/Account/Register");
            Assert.That(registerPage.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var registerHtml = await registerPage.Content.ReadAsStringAsync();
            var antiforgeryCookie = GetAntiforgeryCookie(registerPage, client);
            client.DefaultRequestHeaders.Add("Cookie", antiforgeryCookie);

            var email = $"user-{Guid.NewGuid():N}@example.com";
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = email,
                ["Password"] = "Valid!Bookmark123",
                ["ConfirmPassword"] = "Valid!Bookmark123",
                ["ReturnUrl"] = "https://example.invalid/",
                ["__RequestVerificationToken"] = GetAntiforgeryToken(registerHtml)
            });
            var registerResponse = await client.PostAsync("/Account/Register", form);
            Assert.That(registerResponse.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            var redirectUri = new Uri(client.BaseAddress, registerResponse.Headers.Location);
            Assert.That(redirectUri.Host, Is.EqualTo("localhost"));
            Assert.That(redirectUri.AbsolutePath, Is.EqualTo("/"));
            var authenticationCookie = GetCookie(registerResponse, ".BookmarkAnalyzer.Auth");
            SetCookies(client, antiforgeryCookie, authenticationCookie);
            return client;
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

        private static string GetAntiforgeryToken(string html)
        {
            var input = Regex.Match(
                html,
                "<input\\b[^>]*name=\"__RequestVerificationToken\"[^>]*>",
                RegexOptions.IgnoreCase);
            Assert.That(input.Success, Is.True, "The upload form should contain an antiforgery token.");
            return GetAttribute(input.Value, "value");
        }

        private static string GetAntiforgeryCookie(HttpResponseMessage response, HttpClient client)
        {
            var cookie = GetCookie(response, ".AspNetCore.Antiforgery.");
            if (cookie == null && client.DefaultRequestHeaders.TryGetValues("Cookie", out var existingCookies))
            {
                cookie = existingCookies
                    .SelectMany(value => value.Split(';'))
                    .Select(value => value.Trim())
                    .FirstOrDefault(value => value.StartsWith(".AspNetCore.Antiforgery.", StringComparison.Ordinal));
            }

            Assert.That(cookie, Is.Not.Null, "The home page should set the antiforgery cookie.");
            return cookie;
        }

        private static string GetCookie(HttpResponseMessage response, string namePrefix)
        {
            if (!response.Headers.TryGetValues("Set-Cookie", out var cookies))
            {
                return null;
            }

            var cookie = cookies.FirstOrDefault(value => value.StartsWith(namePrefix, StringComparison.Ordinal));
            return cookie?.Split(';')[0];
        }

        private static void SetCookies(HttpClient client, params string[] cookies)
        {
            client.DefaultRequestHeaders.Remove("Cookie");
            client.DefaultRequestHeaders.Add("Cookie", string.Join("; ", cookies));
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
        public async Task HomePage_CookieNoticeExplainsSessionCookieAndConsent()
        {
            var html = await GetHomePageHtmlAsync();

            Assert.That(html, Does.Contain("Accept the temporary session cookie"));
            Assert.That(html, Does.Contain("Privacy details"));
            Assert.That(html, Does.Contain("aria-label=\"Accept the session cookie\""));
            Assert.That(html, Does.Contain("samesite=lax"));
        }

        [Test]
        public async Task AnonymousRequest_ToProtectedPage_RedirectsToLogin()
        {
            using var client = CreateClient();

            var response = await client.GetAsync("/Analyze");

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            var redirect = response.Headers.Location;
            Assert.That(redirect, Is.Not.Null);
            Assert.That(
                redirect.AbsolutePath,
                Is.EqualTo("/Account/Login"));
            Assert.That(redirect.Query, Does.Contain("ReturnUrl=%2FAnalyze"));
        }

        [Test]
        public async Task SignInAndRegistrationPages_AreAvailableToAnonymousVisitors()
        {
            using var client = CreateClient();

            var login = await client.GetAsync("/Account/Login");
            var register = await client.GetAsync("/Account/Register");

            Assert.That(login.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(register.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        }

        [Test]
        public async Task LoginPage_OffersGoogleSignInWhenConfigured()
        {
            using var client = CreateClient();
            Assert.That(
                _factory.Services.GetRequiredService<IConfiguration>()["Authentication:Google:ClientId"],
                Is.EqualTo("google-test-client-id"));
            var schemes = await _factory.Services
                .GetRequiredService<IAuthenticationSchemeProvider>()
                .GetAllSchemesAsync();
            Assert.That(schemes.Select(scheme => scheme.Name), Does.Contain("Google"));
            var loginPage = await client.GetAsync("/Account/Login?returnUrl=%2FAnalyze");
            var loginHtml = await loginPage.Content.ReadAsStringAsync();

            Assert.That(loginPage.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(loginHtml, Does.Contain("Continue with Google"));

            client.DefaultRequestHeaders.Add("Cookie", GetAntiforgeryCookie(loginPage, client));
            using var form = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["provider"] = "Google",
                ["returnUrl"] = "/Analyze",
                ["__RequestVerificationToken"] = GetAntiforgeryToken(loginHtml)
            });
            var response = await client.PostAsync("/Account/ExternalLogin", form);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.Host, Is.EqualTo("accounts.google.com"));
            Assert.That(response.Headers.Location?.Query, Does.Contain("client_id=google-test-client-id"));
        }

        private static MultipartFormDataContent CreateBookmarkUpload(string fileName = "bookmarks.html")
        {
            var bytes = Encoding.UTF8.GetBytes(FlatBookmarksHtml);
            var content = new MultipartFormDataContent();
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue("text/html");
            content.Add(file, "files", fileName);
            return content;
        }

        [Test]
        public async Task UploadForm_WithoutConsentShowsConsentRequiredPage()
        {
            using var client = await CreateAuthenticatedClientAsync();
            var homePage = await client.GetAsync("/");
            var homeHtml = await homePage.Content.ReadAsStringAsync();
            SetCookies(client, GetCookieFromClient(client, ".BookmarkAnalyzer.Auth"),
                GetAntiforgeryCookie(homePage, client));

            using var content = CreateBookmarkUpload();
            content.Add(new StringContent(GetAntiforgeryToken(homeHtml)), "__RequestVerificationToken");
            var response = await client.PostAsync("/UploadFiles", content);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            var responseHtml = await response.Content.ReadAsStringAsync();
            Assert.That(responseHtml, Does.Contain("id=\"consent-required\""));
            Assert.That(
                response.Headers.TryGetValues("Set-Cookie", out var cookies)
                    ? string.Join("; ", cookies)
                    : string.Empty,
                Does.Not.Contain("Session"));
        }

        [Test]
        public async Task UploadForm_WithoutAntiforgeryTokenIsRejected()
        {
            using var client = await CreateAuthenticatedClientAsync();
            var homePage = await client.GetAsync("/");
            var homeHtml = await homePage.Content.ReadAsStringAsync();
            var consentCookie = Regex.Match(homeHtml, "data-cookie-string=\"([^\"]+)\"");
            Assert.That(consentCookie.Success, Is.True);
            var cookieValue = WebUtility.HtmlDecode(consentCookie.Groups[1].Value).Split(';')[0];
            SetCookies(client, GetCookieFromClient(client, ".BookmarkAnalyzer.Auth"), cookieValue);

            using var content = CreateBookmarkUpload();
            var response = await client.PostAsync("/UploadFiles", content);

            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        }

        [Test]
        public async Task UploadForm_WithConsent_RedirectsToAnalysis()
        {
            // Dynamic filename — generated once, used for upload AND assertion
            var fileName = $"test-{Guid.NewGuid():N}.html";

            using var client = await CreateAuthenticatedClientAsync();
            var bytes = Encoding.UTF8.GetBytes(FlatBookmarksHtml);
            var homePage = await client.GetAsync("/");
            var homeHtml = await homePage.Content.ReadAsStringAsync();
            var consentCookie = Regex.Match(homeHtml, "data-cookie-string=\"([^\"]+)\"");
            Assert.That(consentCookie.Success, Is.True, "Cookie consent notice should provide its consent cookie.");
            var cookieValue = WebUtility.HtmlDecode(consentCookie.Groups[1].Value).Split(';')[0];
            var antiforgeryCookie = GetAntiforgeryCookie(homePage, client);
            var antiforgeryToken = GetAntiforgeryToken(homeHtml);
            var authenticationCookie = GetCookieFromClient(client, ".BookmarkAnalyzer.Auth");
            SetCookies(client, antiforgeryCookie, cookieValue, authenticationCookie);

            using var content = CreateBookmarkUpload(fileName);
            content.Add(new StringContent(antiforgeryToken), "__RequestVerificationToken");
            var response = await client.PostAsync("/UploadFiles", content);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(response.Headers.Location?.OriginalString, Is.EqualTo("/Analyze"));

            // [Refactoring note] Possible dead code.
	    // This line will have to be removed or changed,
            // if an aspnet session cookie is not set the correlating implementation method. 
            var sessionCookie = response.Headers.GetValues("Set-Cookie")
                .First(value => value.StartsWith(".AspNetCore.Session=", StringComparison.Ordinal))
                .Split(';')[0];
            SetCookies(client, antiforgeryCookie, cookieValue, authenticationCookie, sessionCookie);
            var analysisPage = await client.GetAsync(response.Headers.Location);
            Assert.That(analysisPage.StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That(analysisPage.Content.Headers.ContentType?.MediaType, Is.EqualTo("text/html"));
            var analysisHtml = await analysisPage.Content.ReadAsStringAsync();
            Assert.That(analysisHtml, Does.Contain($"id=\"file-names\">{fileName}"));
            Assert.That(analysisHtml, Does.Contain($"id=\"file-size\">{bytes.Length} bytes"));
            Assert.That(analysisHtml, Does.Contain("id=\"uploaded-at\">"));
            Assert.That(analysisHtml, Does.Contain("id=\"link-count\">3"));
            Assert.That(analysisHtml, Does.Contain("id=\"earliest-bookmark-date\">2020-09-13 12:26:40Z"));
            Assert.That(analysisHtml, Does.Contain("id=\"latest-bookmark-date\">2020-09-13 12:26:42Z"));

            // With an upload saved, the home page warns and an unconfirmed upload is turned back
            var homeAfterUpload = await client.GetStringAsync("/");
            Assert.That(homeAfterUpload, Does.Contain("id=\"replace-warning\""));

            using var secondContent = CreateBookmarkUpload();
            secondContent.Add(new StringContent(antiforgeryToken), "__RequestVerificationToken");
            var secondResponse = await client.PostAsync("/UploadFiles", secondContent);
            Assert.That(secondResponse.StatusCode, Is.EqualTo(HttpStatusCode.Redirect));
            Assert.That(secondResponse.Headers.Location?.OriginalString, Does.Contain("confirmReplace=True"));
        }

        private static string GetCookieFromClient(HttpClient client, string namePrefix)
        {
            if (client.DefaultRequestHeaders.TryGetValues("Cookie", out var cookies))
            {
                return cookies
                    .SelectMany(value => value.Split(';'))
                    .Select(value => value.Trim())
                    .FirstOrDefault(value => value.StartsWith(namePrefix, StringComparison.Ordinal));
            }

            return null;
        }
    }
}
