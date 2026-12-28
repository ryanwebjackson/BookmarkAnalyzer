using System;
using System.Security.Claims;

namespace BookmarkImportClient.Web.Services
{
    // TODO: Move this to an "Extensions" namespace and directory/folder. [Refactoring note]
    public static class UploadKey
    {
        /// <summary>
        /// Uploads belong to the signed-in account, so they can be found again after the ASP.NET session is lost.
        /// </summary>
        /// <param name="user"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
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
