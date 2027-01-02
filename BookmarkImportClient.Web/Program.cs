using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using BookmarkDataProcessor;
using BookmarkImportClient.Web.Mappers;
using BookmarkImportClient.Web.Services.UploadedBookmarkStore;
using BookmarkImportClient.Web.Services;
using BookmarkImportClient.Web.Data;
using System.IO;
using System;
using Sentry;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog from appsettings.json
builder.Host.UseSerilog((context, configuration) =>
    configuration.ReadFrom.Configuration(context.Configuration));

builder.Services.Configure<CookiePolicyOptions>(options =>
{
    // This lambda determines whether user consent for non-essential cookies is needed for a given request.
    options.CheckConsentNeeded = context => true;
    options.MinimumSameSitePolicy = SameSiteMode.Lax;
});

var identityDatabasePath = builder.Configuration["Authentication:DatabasePath"];
if (string.IsNullOrWhiteSpace(identityDatabasePath))
{
    identityDatabasePath = Path.Combine(builder.Environment.ContentRootPath, "App_Data", "bookmark-auth.db");
}
else if (!Path.IsPathRooted(identityDatabasePath))
{
    identityDatabasePath = Path.Combine(builder.Environment.ContentRootPath, identityDatabasePath);
}

Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(identityDatabasePath))!);
var dataProtectionKeysPath = builder.Configuration["Authentication:DataProtectionKeysPath"];
if (string.IsNullOrWhiteSpace(dataProtectionKeysPath))
{
    dataProtectionKeysPath = Path.Combine(
        Path.GetDirectoryName(Path.GetFullPath(identityDatabasePath))!,
        "DataProtection-Keys");
}
else if (!Path.IsPathRooted(dataProtectionKeysPath))
{
    dataProtectionKeysPath = Path.Combine(builder.Environment.ContentRootPath, dataProtectionKeysPath);
}

Directory.CreateDirectory(dataProtectionKeysPath);
builder.Services
    .AddDataProtection()
    .SetApplicationName("BookmarkAnalyzer")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlite(new SqliteConnectionStringBuilder
    {
        DataSource = identityDatabasePath
    }.ToString()));
builder.Services
    .AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 12;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
var googleClientId = builder.Configuration["Authentication:Google:ClientId"];
var googleClientSecret = builder.Configuration["Authentication:Google:ClientSecret"];
if (string.IsNullOrWhiteSpace(googleClientId) != string.IsNullOrWhiteSpace(googleClientSecret))
{
    throw new InvalidOperationException(
        "Google authentication requires both Authentication:Google:ClientId and Authentication:Google:ClientSecret.");
}

if (!string.IsNullOrWhiteSpace(googleClientId))
{
    builder.Services.AddAuthentication()
        .AddGoogle("Google", "Google", options =>
        {
            options.ClientId = googleClientId;
            options.ClientSecret = googleClientSecret;
            options.SignInScheme = IdentityConstants.ExternalScheme;
            options.Scope.Add("email");
            options.Scope.Add("profile");
            options.ClaimActions.MapJsonKey("email_verified", "email_verified");
        });
}

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = ".BookmarkAnalyzer.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromHours(12);
    options.SlidingExpiration = true;
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/Login";
});
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.IsEssential = false;
});

// Register services for dependency injection:
builder.Services.AddSingleton<NetscapeBookmarkFileLoader>();
// TieredBookmarkStore singleton? Yes, if its dependencies are singletons.
builder.Services.AddSingleton<IUploadedBookmarkStore>(
    services => services.GetRequiredService<TieredBookmarkStore>());
builder.Services.AddSingleton<ICacheUploadedBookmarkStore, CacheUploadedBookmarkStore>();
// SQL Server is a soft dependency -- The web app should be able to start and run without it.
var connectionString = builder.Configuration["ConnectionStrings:BookmarkStore"];
if (!string.IsNullOrWhiteSpace(connectionString))
{
    builder.Services.AddSingleton(new SqlServerUploadedBookmarkStore(connectionString));
    builder.Services.AddSingleton<ISqlServerUploadedBookmarkStore>(sp =>
        sp.GetRequiredService<SqlServerUploadedBookmarkStore>());
}
else
{
    // Purposefully leaving Console.WriteLine here, because ILogger
    // isn't registered by the DI container yet at this point in the code.
    builder.Logging.AddConsole();
    Console.WriteLine("WARNING: ConnectionStrings:BookmarkStore not configured. SQL tier disabled, using File only.");
    builder.Services.AddSingleton<ISqlServerUploadedBookmarkStore, NullSqlServerUploadedBookmarkStore>();
}
builder.Services.AddSingleton<IFileUploadedBookmarkStore, FileUploadedBookmarkStore>();
builder.Services.AddScoped<BookmarkValidator>();
builder.Services.AddSingleton<IBookmarkDataMapper, BookmarkDataMapper>();
builder.Services.AddSingleton<BookmarkAnalysisService>();

builder.UseSentry(o =>
{
    o.Dsn = builder.Configuration["Sentry:Dsn"];
    // When configuring for the first time, to see what the SDK is doing:
    o.Debug = builder.Environment.IsDevelopment();
    // Set TracesSampleRate to 1.0 to capture 100%
    // of transactions for tracing.
    // We recommend adjusting this value in production
    o.TracesSampleRate = builder.Environment.IsProduction() ? 0.1 : 1.0;
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    await database.Database.EnsureCreatedAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseCookiePolicy();
app.UseRouting();
app.UseSession();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Allow tests to access the Program class gor this web service project:
public partial class Program { }
