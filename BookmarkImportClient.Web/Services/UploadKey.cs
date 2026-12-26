using System;
using System.Security.Claims;

namespace BookmarkImportClient.Web.Services
{
    public static class UploadKey
    {
        // Uploads belong to the signed-in account, so they can be found again after the session is lost.
        public static string GetUploadKey(this ClaimsPrincipal user)
        {
            var userId = user?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                throw new InvalidOperationException("The signed-in user has no user ID claim.");
            }

            return userId;
        }
    }
}
