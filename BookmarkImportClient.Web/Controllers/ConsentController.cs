using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;

namespace BookmarkImportClient.Web.Controllers;

/// <summary>
/// Lets a visitor grant or withdraw cookie consent with a normal form post, so consent
/// does not depend on the fixed cookie banner being visible or on browser JavaScript.
/// </summary>
[AllowAnonymous]
public sealed class ConsentController : Controller
{
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Accept(string returnUrl = null)
    {
        HttpContext.Features.Get<ITrackingConsentFeature>()?.GrantConsent();
        return RedirectToLocal(returnUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Withdraw(string returnUrl = null)
    {
        HttpContext.Features.Get<ITrackingConsentFeature>()?.WithdrawConsent();
        return RedirectToLocal(returnUrl);
    }

    private IActionResult RedirectToLocal(string returnUrl)
    {
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }
}
