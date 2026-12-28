using System;
using Microsoft.AspNetCore.Http;

namespace BookmarkImportClient.Web.Helpers;

public class SessionHelper
{
    public static string GetSessionUploadKey(HttpContext httpContext)
    {
        var sessionUploadKey = httpContext.Session.GetString(Constants.SessionKey);
        if (string.IsNullOrEmpty(sessionUploadKey))
        {
            sessionUploadKey = System.Guid.NewGuid().ToString("N");
            httpContext.Session.SetString(Constants.SessionKey, sessionUploadKey);
        }
        return sessionUploadKey;
    }
}
