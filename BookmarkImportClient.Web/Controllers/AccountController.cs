using System;
using System.Threading.Tasks;
using System.Security.Claims;
using System.Linq;
using BookmarkImportClient.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace BookmarkImportClient.Web.Controllers;

public sealed class AccountController : Controller
{
    private readonly SignInManager<IdentityUser> _signInManager;
    private readonly UserManager<IdentityUser> _userManager;
    private readonly ILogger<AccountController> _logger;

    public AccountController(
        UserManager<IdentityUser> userManager,
        SignInManager<IdentityUser> signInManager,
        ILogger<AccountController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _logger = logger;
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> Login(string returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(await CreateLoginViewModelAsync(returnUrl));
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(
            model.Email,
            model.Password,
            model.RememberMe,
            lockoutOnFailure: true);

        if (result.Succeeded)
        {
            return RedirectToLocal(model.ReturnUrl);
        }

        model.ErrorMessage = "Invalid login attempt.";
        await PopulateExternalProvidersAsync(model);
        return View(model);
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ExternalLogin(string provider, string returnUrl = null)
    {
        var schemes = await _signInManager.GetExternalAuthenticationSchemesAsync();
        if (!schemes.Any(scheme => scheme.Name == provider))
        {
            return BadRequest("The requested sign-in provider is not configured.");
        }

        var properties = _signInManager.ConfigureExternalAuthenticationProperties(
            provider,
            Url.Action(nameof(ExternalLoginCallback), new { returnUrl }));
        return Challenge(properties, provider);
    }

    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> ExternalLoginCallback(string returnUrl = null, string remoteError = null)
    {
        if (!string.IsNullOrEmpty(remoteError))
        {
            return await LoginWithErrorAsync(returnUrl, "Google sign-in was not completed.");
        }

        var info = await _signInManager.GetExternalLoginInfoAsync();
        if (info == null)
        {
            return await LoginWithErrorAsync(returnUrl, "Google sign-in could not be verified. Please try again.");
        }

        var signInResult = await _signInManager.ExternalLoginSignInAsync(
            info.LoginProvider,
            info.ProviderKey,
            isPersistent: false,
            bypassTwoFactor: false);
        if (signInResult.Succeeded)
        {
            return RedirectToLocal(returnUrl);
        }

        if (signInResult.IsLockedOut)
        {
            return await LoginWithErrorAsync(returnUrl, "This account is temporarily locked.");
        }

        var email = info.Principal.FindFirstValue(ClaimTypes.Email);
        var emailVerified = info.Principal.FindFirst("email_verified")?.Value;
        if (string.IsNullOrWhiteSpace(email) ||
            !string.Equals(emailVerified, "true", StringComparison.OrdinalIgnoreCase))
        {
            return await LoginWithErrorAsync(returnUrl, "Google must provide a verified email address to create an account.");
        }

        var user = await _userManager.FindByEmailAsync(email);
        if (user != null)
        {
            return await LoginWithErrorAsync(
                returnUrl,
                "An account with this email already exists. Sign in with your existing account.");
        }

        user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
        var createResult = await _userManager.CreateAsync(user);
        if (!createResult.Succeeded)
        {
            return await LoginWithErrorAsync(returnUrl, "Could not create an account for this Google identity.");
        }

        var addLoginResult = await _userManager.AddLoginAsync(user, info);
        if (!addLoginResult.Succeeded)
        {
            var deleteResult = await _userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
            {
                _logger.LogError(
                    "Could not remove newly created user {UserId} after linking the external Google login failed: {Errors}",
                    user.Id,
                    string.Join("; ", deleteResult.Errors.Select(error => error.Code)));
            }

            return await LoginWithErrorAsync(returnUrl, "Could not link this Google identity to an account.");
        }

        await _signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToLocal(returnUrl);
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Register(string returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToLocal(returnUrl);
        }

        return View(new RegisterViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new IdentityUser { UserName = model.Email, Email = model.Email };
        var result = await _userManager.CreateAsync(user, model.Password);
        if (result.Succeeded)
        {
            await _signInManager.SignInAsync(user, isPersistent: false);
            return RedirectToLocal(model.ReturnUrl);
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signInManager.SignOutAsync();
        return RedirectToAction("Login");
    }

    private IActionResult RedirectToLocal(string returnUrl)
    {
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl)
            : RedirectToAction("Index", "Home");
    }

    private async Task<IActionResult> LoginWithErrorAsync(string returnUrl, string errorMessage)
    {
        var model = await CreateLoginViewModelAsync(returnUrl);
        model.ErrorMessage = errorMessage;
        return View("Login", model);
    }

    private async Task<LoginViewModel> CreateLoginViewModelAsync(string returnUrl)
    {
        var model = new LoginViewModel { ReturnUrl = returnUrl };
        await PopulateExternalProvidersAsync(model);
        return model;
    }

    private async Task PopulateExternalProvidersAsync(LoginViewModel model)
    {
        model.ExternalProviders = (await _signInManager.GetExternalAuthenticationSchemesAsync())
            .Select(scheme => scheme.Name)
            .ToList();
    }
}
