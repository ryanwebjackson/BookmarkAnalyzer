using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<CookiePolicyOptions>(options =>
{
    // This lambda determines whether user consent for non-essential cookies is needed for a given request.
    options.CheckConsentNeeded = context => true;
    options.MinimumSameSitePolicy = SameSiteMode.Lax;
});

builder.Services.AddControllersWithViews();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.IsEssential = false;
});
builder.Services.AddSingleton<BookmarkDataProcessor.NetscapeBookmarkFileLoader>();
builder.Services.AddSingleton<BookmarkDataProcessor.BookmarkAnalysisService>();
var bookmarkStoreProvider = builder.Configuration["BookmarkStore:Provider"] ?? "InMemory";
switch (bookmarkStoreProvider.Trim().ToLowerInvariant())
{
    case "inmemory":
        builder.Services.AddSingleton<BookmarkImportClient.Web.Services.UploadedBookmarkStore>();
        builder.Services.AddSingleton<BookmarkImportClient.Web.Services.IUploadedBookmarkStore>(
            services => services.GetRequiredService<BookmarkImportClient.Web.Services.UploadedBookmarkStore>());
        break;
    case "sqlserver":
        var connectionString = builder.Configuration["ConnectionStrings:BookmarkStore"];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new System.InvalidOperationException(
                "BookmarkStore:Provider is SqlServer, but ConnectionStrings:BookmarkStore is not configured.");
        }

        builder.Services.AddSingleton<BookmarkImportClient.Web.Services.IUploadedBookmarkStore>(
            new BookmarkImportClient.Web.Services.SqlServerUploadedBookmarkStore(connectionString));
        break;
    default:
        throw new System.InvalidOperationException(
            $"Unsupported BookmarkStore:Provider '{bookmarkStoreProvider}'. Use InMemory or SqlServer.");
}

var app = builder.Build();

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

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

// Allow tests to access the Program class gor this web service project:
public partial class Program { }
