using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Controllers;
using BookmarkImportClient.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NUnit.Framework;

namespace BookmarkImportClient.Web.Tests
{
    [TestFixture]
    public class DiagnosticsControllerTests
    {
        [Test]
        public void Index_ShowsDatabaseTestUnavailableForInMemoryProvider()
        {
            var controller = CreateController(new Dictionary<string, string>
            {
                ["BookmarkStore:Provider"] = "InMemory"
            });

            var result = controller.Index() as ViewResult;

            Assert.That(result, Is.Not.Null);
            var model = result.Model as DiagnosticsViewModel;
            Assert.That(model.CanTestDatabase, Is.False);
            Assert.That(model.BookmarkStoreProvider, Is.EqualTo("InMemory"));
        }

        [Test]
        public async Task TestDatabaseConnection_WhenSqlServerIsNotConfigured_ReturnsFailureWithoutConnecting()
        {
            var controller = CreateController(new Dictionary<string, string>
            {
                ["BookmarkStore:Provider"] = "InMemory"
            });

            var result = await controller.TestDatabaseConnection(CancellationToken.None) as ViewResult;

            Assert.That(result, Is.Not.Null);
            Assert.That(result.ViewName, Is.EqualTo("Index"));
            var model = result.Model as DiagnosticsViewModel;
            Assert.That(model.ConnectionSucceeded, Is.False);
            Assert.That(model.Message, Does.Contain("requires the SqlServer"));
        }

        private static DiagnosticsController CreateController(IDictionary<string, string> settings)
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(settings)
                .Build();
            return new DiagnosticsController(configuration, NullLogger<DiagnosticsController>.Instance);
        }
    }
}
