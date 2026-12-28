using BookmarkImportClient.Web.Controllers;
using BookmarkImportClient.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NUnit.Framework;
using Moq;
using BookmarkImportClient.Web.Services;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class HomeControllerTests
    {
        private HomeController _controller = null!;

        [SetUp]
        public void SetUp()
        {
            var bookmarkStore = new Mock<IUploadedBookmarkStore>().Object;
            _controller = new HomeController(bookmarkStore);
            _controller.ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    TraceIdentifier = "test-trace-id-123"
                }
            };
        }

        /// <summary>
        /// Behavior: <see cref="HomeController.Error"/> returns a View with an
        /// <see cref="ErrorViewModel"/> whose RequestId comes from
        /// <c>Activity.Current?.Id ?? HttpContext.TraceIdentifier</c>.
        /// Assumption: when there is no current Activity, RequestId falls back
        /// to HttpContext.TraceIdentifier. If the controller is changed to use a
        /// different RequestId source, this test documents the previous behavior.
        /// </summary>
        [Test]
        public void Error_ReturnsViewWithRequestIdFromTraceIdentifier()
        {
            var result = _controller.Error();

            Assert.That(result, Is.InstanceOf<ViewResult>());
            var viewResult = (ViewResult)result;

            Assert.That(viewResult.Model, Is.InstanceOf<ErrorViewModel>());
            var model = (ErrorViewModel)viewResult.Model!;

            Assert.That(model.RequestId, Is.EqualTo("test-trace-id-123"));
            Assert.That(model.ShowRequestId, Is.True);
        }
    }
}
