using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Controllers;
using BookmarkImportClient.Web.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using NUnit.Framework;
using IdentitySignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace BookmarkImportClient.Web.Tests;

[TestFixture]
public sealed class AccountControllerTests
{
    [Test]
    public async Task Login_InvalidModel_DoesNotAttemptSignIn()
    {
        var signInManager = new TestSignInManager();
        var controller = CreateController(new TestUserManager(), signInManager);
        controller.ModelState.AddModelError(nameof(LoginViewModel.Email), "Email is required.");
        var model = new LoginViewModel();

        var result = await controller.Login(model);

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(((ViewResult)result).Model, Is.SameAs(model));
        Assert.That(signInManager.PasswordSignInCalls, Is.EqualTo(0));
    }

    [Test]
    public async Task Login_FailedAttempt_ReturnsGenericError()
    {
        var signInManager = new TestSignInManager { PasswordSignInResult = IdentitySignInResult.LockedOut };
        var controller = CreateController(new TestUserManager(), signInManager);

        var result = await controller.Login(new LoginViewModel
        {
            Email = "person@example.com",
            Password = "incorrect"
        });

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(((LoginViewModel)((ViewResult)result).Model).ErrorMessage, Is.EqualTo("Invalid login attempt."));
        Assert.That(signInManager.PasswordSignInCalls, Is.EqualTo(1));
        Assert.That(signInManager.LastLockoutOnFailure, Is.True);
    }

    [Test]
    public async Task Login_SuccessWithLocalReturnUrl_RedirectsToThatUrl()
    {
        var signInManager = new TestSignInManager { PasswordSignInResult = IdentitySignInResult.Success };
        var controller = CreateController(new TestUserManager(), signInManager);

        var result = await controller.Login(new LoginViewModel
        {
            Email = "person@example.com",
            Password = "Valid!Password123",
            RememberMe = true,
            ReturnUrl = "/Analyze"
        });

        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        Assert.That(((LocalRedirectResult)result).Url, Is.EqualTo("/Analyze"));
        Assert.That(signInManager.LastUserName, Is.EqualTo("person@example.com"));
        Assert.That(signInManager.LastIsPersistent, Is.True);
    }

    [Test]
    public async Task Register_Success_CreatesAndSignsInUser()
    {
        var userManager = new TestUserManager();
        var signInManager = new TestSignInManager();
        var controller = CreateController(userManager, signInManager);

        var result = await controller.Register(new RegisterViewModel
        {
            Email = "person@example.com",
            Password = "Valid!Password123",
            ConfirmPassword = "Valid!Password123",
            ReturnUrl = "/Analyze"
        });

        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        Assert.That(((LocalRedirectResult)result).Url, Is.EqualTo("/Analyze"));
        Assert.That(userManager.CreatedUser.Email, Is.EqualTo("person@example.com"));
        Assert.That(userManager.CreatedPassword, Is.EqualTo("Valid!Password123"));
        Assert.That(signInManager.SignedInUser, Is.SameAs(userManager.CreatedUser));
        Assert.That(signInManager.LastIsPersistent, Is.False);
    }

    [Test]
    public async Task Register_FailedCreation_ShowsIdentityErrorsWithoutSigningIn()
    {
        var userManager = new TestUserManager
        {
            CreateResult = IdentityResult.Failed(new IdentityError { Description = "Email is already registered." })
        };
        var signInManager = new TestSignInManager();
        var controller = CreateController(userManager, signInManager);

        var result = await controller.Register(new RegisterViewModel
        {
            Email = "person@example.com",
            Password = "Valid!Password123",
            ConfirmPassword = "Valid!Password123"
        });

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(controller.ModelState[string.Empty].Errors[0].ErrorMessage, Is.EqualTo("Email is already registered."));
        Assert.That(signInManager.SignedInUser, Is.Null);
    }

    [Test]
    public async Task GoogleCallback_WithVerifiedNewEmail_CreatesAndSignsInAccount()
    {
        var userManager = new TestUserManager();
        var signInManager = new TestSignInManager
        {
            ExternalLoginInfo = CreateGoogleLoginInfo(emailVerified: true)
        };
        var controller = CreateController(userManager, signInManager);

        var result = await controller.ExternalLoginCallback("/Analyze");

        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        Assert.That(((LocalRedirectResult)result).Url, Is.EqualTo("/Analyze"));
        Assert.That(userManager.CreatedUser.Email, Is.EqualTo("person@example.com"));
        Assert.That(userManager.AddedExternalLogin, Is.Not.Null);
        Assert.That(signInManager.SignedInUser, Is.SameAs(userManager.CreatedUser));
    }

    [Test]
    public async Task GoogleCallback_WithUnverifiedEmail_DoesNotCreateAccount()
    {
        var userManager = new TestUserManager();
        var signInManager = new TestSignInManager
        {
            ExternalLoginInfo = CreateGoogleLoginInfo(emailVerified: false)
        };
        var controller = CreateController(userManager, signInManager);

        var result = await controller.ExternalLoginCallback();

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(userManager.CreatedUser, Is.Null);
        Assert.That(
            ((LoginViewModel)((ViewResult)result).Model).ErrorMessage,
            Does.Contain("verified email"));
    }

    [Test]
    public async Task GoogleCallback_WithExistingEmail_DoesNotLinkWithoutUserAuthentication()
    {
        var userManager = new TestUserManager
        {
            ExistingUser = new IdentityUser { Email = "person@example.com" }
        };
        var signInManager = new TestSignInManager
        {
            ExternalLoginInfo = CreateGoogleLoginInfo(emailVerified: true)
        };
        var controller = CreateController(userManager, signInManager);

        var result = await controller.ExternalLoginCallback();

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(userManager.CreatedUser, Is.Null);
        Assert.That(userManager.AddedExternalLogin, Is.Null);
        Assert.That(
            ((LoginViewModel)((ViewResult)result).Model).ErrorMessage,
            Does.Contain("already exists"));
    }

    [Test]
    public async Task Login_SuccessWithExternalReturnUrl_RedirectsToHome()
    {
        var signInManager = new TestSignInManager { PasswordSignInResult = IdentitySignInResult.Success };
        var controller = CreateController(new TestUserManager(), signInManager);

        var result = await controller.Login(new LoginViewModel
        {
            Email = "person@example.com",
            Password = "Valid!Password123",
            ReturnUrl = "https://example.invalid/"
        });

        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
        Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
    }

    // --- NEW: GET Login / Register when already signed in ---

    [Test]
    public async Task Login_Get_WhenAlreadyAuthenticated_RedirectsToHome()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: true);

        var result = await controller.Login();

        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
        Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
    }

    [Test]
    public async Task Login_Get_WhenAlreadyAuthenticated_WithLocalReturnUrl_LocalRedirects()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: true);

        var result = await controller.Login("/Analyze");

        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        Assert.That(((LocalRedirectResult)result).Url, Is.EqualTo("/Analyze"));
    }

    [Test]
    public async Task Login_Get_WhenAlreadyAuthenticated_WithExternalReturnUrl_RedirectsToHome()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: true);

        var result = await controller.Login("https://example.invalid/");

        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
        Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
    }

    [Test]
    public async Task Login_Get_WhenAnonymous_ReturnsViewWithReturnUrl()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: false);

        var result = await controller.Login("/Analyze");

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(((LoginViewModel)((ViewResult)result).Model).ReturnUrl, Is.EqualTo("/Analyze"));
    }

    [Test]
    public async Task Register_Get_WhenAlreadyAuthenticated_RedirectsToHome()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: true);

        var result = controller.Register();

        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(((RedirectToActionResult)result).ControllerName, Is.EqualTo("Home"));
        Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Index"));
    }

    [Test]
    public async Task Register_Get_WhenAlreadyAuthenticated_WithLocalReturnUrl_LocalRedirects()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: true);

        var result = controller.Register("/Analyze");

        Assert.That(result, Is.TypeOf<LocalRedirectResult>());
        Assert.That(((LocalRedirectResult)result).Url, Is.EqualTo("/Analyze"));
    }

    [Test]
    public async Task Register_Get_WhenAnonymous_ReturnsViewWithReturnUrl()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: false);

        var result = controller.Register("/Analyze");

        Assert.That(result, Is.TypeOf<ViewResult>());
        Assert.That(((RegisterViewModel)((ViewResult)result).Model).ReturnUrl, Is.EqualTo("/Analyze"));
    }

    // --- NEW: ExternalLogin (POST) ---

    [Test]
    public async Task ExternalLogin_WhenProviderNotConfigured_ReturnsBadRequest()
    {
        var controller = CreateController(new TestUserManager(), new TestSignInManager(), authenticated: false);

        var result = await controller.ExternalLogin("Google", "/Analyze");

        Assert.That(result, Is.TypeOf<BadRequestObjectResult>());
        Assert.That(((BadRequestObjectResult)result).Value, Is.EqualTo("The requested sign-in provider is not configured."));
    }

    [Test]
    public async Task ExternalLogin_WhenProviderConfigured_ReturnsChallengeForThatProvider()
    {
        var mockUrlHelper = new Mock<IUrlHelper>();
        mockUrlHelper
            .Setup(x => x.Action(It.IsAny<UrlActionContext>()))
            .Returns("http://localhost/mocked-url");
        var signInManager = new TestSignInManager
        {
            ExternalSchemes = new[]
            {
                new AuthenticationScheme("Google", "Google", typeof(AuthenticationHandler<AuthenticationSchemeOptions>))
            }
        };
        var controller = CreateController(new TestUserManager(), signInManager, authenticated: false);
        controller.Url = mockUrlHelper.Object;

        var result = await controller.ExternalLogin("Google", "/Analyze");

        Assert.That(result, Is.TypeOf<ChallengeResult>());
        Assert.That(((ChallengeResult)result).AuthenticationSchemes, Does.Contain("Google"));
        Assert.That(signInManager.LastConfigureProvider, Is.EqualTo("Google"));
    }

    // --- NEW: Logout (POST) ---

    [Test]
    public async Task Logout_SignsOutAndRedirectsToLogin()
    {
        var signInManager = new TestSignInManager();
        var controller = CreateController(new TestUserManager(), signInManager, authenticated: true);

        var result = await controller.Logout();

        Assert.That(signInManager.SignOutCalls, Is.EqualTo(1));
        Assert.That(result, Is.TypeOf<RedirectToActionResult>());
        Assert.That(((RedirectToActionResult)result).ActionName, Is.EqualTo("Login"));
    }

    private static AccountController CreateController(
        TestUserManager userManager,
        TestSignInManager signInManager)
        => CreateController(userManager, signInManager, authenticated: false);

    private static AccountController CreateController(
        TestUserManager userManager,
        TestSignInManager signInManager,
        bool authenticated)
    {
        var controller = new AccountController(
            userManager,
            signInManager,
            NullLogger<AccountController>.Instance);

        var httpContext = new DefaultHttpContext
        {
            User = authenticated
                ? new ClaimsPrincipal(new ClaimsIdentity(new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, "user-1"),
                    new Claim(ClaimTypes.Email, "person@example.com")
                }, "TestAuth"))
                : new ClaimsPrincipal(new ClaimsIdentity())
        };

        var controllerContext = new ControllerContext
        {
            HttpContext = httpContext,
            RouteData = new RouteData()
        };
        controller.ControllerContext = controllerContext;
        controller.Url = new UrlHelper(controllerContext);
        return controller;
    }

    private static ExternalLoginInfo CreateGoogleLoginInfo(bool emailVerified)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.Email, "person@example.com"),
            new("email_verified", emailVerified ? "true" : "false")
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Google"));
        return new ExternalLoginInfo(principal, "Google", "google-user-id", "Google");
    }

    private sealed class TestUserManager : UserManager<IdentityUser>
    {
        public TestUserManager()
            : base(
                new TestUserStore(),
                Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
                new PasswordHasher<IdentityUser>(),
                Array.Empty<IUserValidator<IdentityUser>>(),
                Array.Empty<IPasswordValidator<IdentityUser>>(),
                new UpperInvariantLookupNormalizer(),
                new IdentityErrorDescriber(),
                null,
                NullLogger<UserManager<IdentityUser>>.Instance)
        {
        }

        public IdentityUser CreatedUser { get; private set; }
        public string CreatedPassword { get; private set; }
        public IdentityResult CreateResult { get; set; } = IdentityResult.Success;
        public IdentityUser ExistingUser { get; set; }
        public UserLoginInfo AddedExternalLogin { get; private set; }

        public override Task<IdentityUser> FindByEmailAsync(string email) =>
            Task.FromResult(ExistingUser);

        public override Task<IdentityResult> CreateAsync(IdentityUser user)
        {
            CreatedUser = user;
            return Task.FromResult(CreateResult);
        }

        public override Task<IdentityResult> AddLoginAsync(IdentityUser user, UserLoginInfo login)
        {
            AddedExternalLogin = login;
            return Task.FromResult(IdentityResult.Success);
        }

        public override Task<IdentityResult> DeleteAsync(IdentityUser user) =>
            Task.FromResult(IdentityResult.Success);

        public override Task<IdentityResult> CreateAsync(IdentityUser user, string password)
        {
            CreatedUser = user;
            CreatedPassword = password;
            return Task.FromResult(CreateResult);
        }
    }

    private sealed class TestSignInManager : SignInManager<IdentityUser>
    {
        public TestSignInManager()
            : base(
                new TestUserManager(),
                new HttpContextAccessor(),
                new TestClaimsPrincipalFactory(),
                Microsoft.Extensions.Options.Options.Create(new IdentityOptions()),
                NullLogger<SignInManager<IdentityUser>>.Instance,
                new AuthenticationSchemeProvider(
                    Microsoft.Extensions.Options.Options.Create(new AuthenticationOptions())),
                new DefaultUserConfirmation<IdentityUser>())
        {
        }

        public int PasswordSignInCalls { get; private set; }
        public string LastUserName { get; private set; }
        public bool LastIsPersistent { get; private set; }
        public bool LastLockoutOnFailure { get; private set; }
        public IdentitySignInResult PasswordSignInResult { get; set; } = IdentitySignInResult.Failed;
        public IdentityUser SignedInUser { get; private set; }
        public ExternalLoginInfo ExternalLoginInfo { get; set; }
        public IEnumerable<AuthenticationScheme> ExternalSchemes { get; set; } = Array.Empty<AuthenticationScheme>();
        public string LastConfigureProvider { get; private set; }
        public int SignOutCalls { get; private set; }

        public override Task<IEnumerable<AuthenticationScheme>> GetExternalAuthenticationSchemesAsync() =>
            Task.FromResult(ExternalSchemes);

        public override AuthenticationProperties ConfigureExternalAuthenticationProperties(
            string provider,
            string redirectUrl,
            string userId = null)
        {
            LastConfigureProvider = provider;
            return new AuthenticationProperties { RedirectUri = redirectUrl };
        }

        public override Task<ExternalLoginInfo> GetExternalLoginInfoAsync(string expectedXsrf = null) =>
            Task.FromResult(ExternalLoginInfo);

        public override Task<IdentitySignInResult> ExternalLoginSignInAsync(
            string loginProvider,
            string providerKey,
            bool isPersistent,
            bool bypassTwoFactor = false) =>
            Task.FromResult(IdentitySignInResult.Failed);

        public override Task<IdentitySignInResult> PasswordSignInAsync(
            string userName,
            string password,
            bool isPersistent,
            bool lockoutOnFailure)
        {
            PasswordSignInCalls++;
            LastUserName = userName;
            LastIsPersistent = isPersistent;
            LastLockoutOnFailure = lockoutOnFailure;
            return Task.FromResult(PasswordSignInResult);
        }

        public override Task SignInAsync(
            IdentityUser user,
            bool isPersistent,
            string authenticationMethod = null)
        {
            SignedInUser = user;
            LastIsPersistent = isPersistent;
            return Task.CompletedTask;
        }

        public override Task SignOutAsync()
        {
            SignOutCalls++;
            return Task.CompletedTask;
        }
    }

        private sealed class TestClaimsPrincipalFactory : IUserClaimsPrincipalFactory<IdentityUser>
    {
        public Task<ClaimsPrincipal> CreateAsync(IdentityUser user) =>
            Task.FromResult(new ClaimsPrincipal(new ClaimsIdentity()));
    }

    private sealed class TestUserStore : IUserStore<IdentityUser>
    {
        public Task<IdentityResult> CreateAsync(IdentityUser user, CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> UpdateAsync(IdentityUser user, CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<IdentityResult> DeleteAsync(IdentityUser user, CancellationToken cancellationToken) =>
            Task.FromResult(IdentityResult.Success);

        public Task<string> GetUserIdAsync(IdentityUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.Id);

        public Task<string> GetUserNameAsync(IdentityUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.UserName);

        public Task SetUserNameAsync(IdentityUser user, string userName, CancellationToken cancellationToken)
        {
            user.UserName = userName;
            return Task.CompletedTask;
        }

        public Task<string> GetNormalizedUserNameAsync(IdentityUser user, CancellationToken cancellationToken) =>
            Task.FromResult(user.NormalizedUserName);

        public Task<IdentityUser> FindByIdAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<IdentityUser>(null);

        public Task<IdentityUser> FindByNameAsync(string normalizedUserName, CancellationToken cancellationToken) =>
            Task.FromResult<IdentityUser>(null);

        public Task SetNormalizedUserNameAsync(
            IdentityUser user,
            string normalizedName,
            CancellationToken cancellationToken)
        {
            user.NormalizedUserName = normalizedName;
            return Task.CompletedTask;
        }

        public void Dispose()
        {
        }
    }
}
