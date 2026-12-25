using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace BookmarkImportClient.Web.Tests
{
    public static class TestUserHelper
    {
        public const string TestUserId = "test-user-id";

        public static ClaimsPrincipal CreateUser(string userId = TestUserId)
        {
            return new ClaimsPrincipal(new ClaimsIdentity(
                new[] { new Claim(ClaimTypes.NameIdentifier, userId) },
                authenticationType: "Test"));
        }

        public static TController WithTestUser<TController>(
            this TController controller,
            string userId = TestUserId)
            where TController : ControllerBase
        {
            controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = CreateUser(userId)
                }
            };

            return controller;
        }

        public static TController WithTestUserAndSession<TController>(
    this TController controller,
    ISession session,
    string userId = TestUserId)
    where TController : ControllerBase
{
    controller.ControllerContext = new ControllerContext
    {
        HttpContext = new DefaultHttpContext
        {
            User = CreateUser(userId),
            Session = session
        }
    };

    return controller;
    }
        
    }
}
