using System.Security.Claims;

namespace BookmarkImportClient.Web.Tests
{
    internal static class TestUser
    {
        public static ClaimsPrincipal WithId(string userId) =>
            new(new ClaimsIdentity(new[] { new Claim(ClaimTypes.NameIdentifier, userId) }, "Test"));
    }
}
