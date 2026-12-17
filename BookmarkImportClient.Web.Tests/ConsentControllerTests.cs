using BookmarkImportClient.Web.Controllers;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests;

[TestFixture]
public sealed class ConsentControllerTests
{
    [Test]
    public void Accept_GrantsConsentAndRedirectsToLocalUrl()
    {
        var consent = new FakeConsentFeature();
        var controller = CreateController(consent);

        var result = controller.Accept("/Analyze");

        Assert.That(consent.Granted, Is.True);
        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        Assert.That(((LocalRedirectResult)result).Url, Is.EqualTo("/Analyze"));
    }

    [Test]
    public void Accept_WithExternalReturnUrl_RedirectsToHome()
    {
        var controller = CreateController(new FakeConsentFeature());

        var result = controller.Accept("https://example.invalid/");

        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
    }

    [Test]
    public void Withdraw_WithdrawsConsent()
    {
        var consent = new FakeConsentFeature { CanTrack = true };
        var controller = CreateController(consent);

        controller.Withdraw("/");

        Assert.That(consent.Withdrawn, Is.True);
    }

    private static ConsentController CreateController(FakeConsentFeature consent)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Features.Set<ITrackingConsentFeature>(consent);
        var controllerContext = new ControllerContext
        {
            HttpContext = httpContext,
            RouteData = new RouteData()
        };
        return new ConsentController
        {
            ControllerContext = controllerContext,
            Url = new UrlHelper(controllerContext)
        };
    }

    private sealed class FakeConsentFeature : ITrackingConsentFeature
    {
        public bool IsConsentNeeded => true;
        public bool HasConsent => CanTrack;
        public bool CanTrack { get; set; }
        public bool Granted { get; private set; }
        public bool Withdrawn { get; private set; }

        public void GrantConsent()
        {
            Granted = true;
            CanTrack = true;
        }

        public void WithdrawConsent()
        {
            Withdrawn = true;
            CanTrack = false;
        }

        public string CreateConsentCookie() => ".AspNet.Consent=yes";
    }
}
