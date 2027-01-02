using System;
using System.Collections.Generic;
using System.Data;
using System.Threading;
using System.Threading.Tasks;
using BookmarkImportClient.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace BookmarkImportClient.Web.Controllers
{
    [Authorize]
    public class DiagnosticsController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<DiagnosticsController> _logger;

        public DiagnosticsController(
            IConfiguration configuration,
            ILogger<DiagnosticsController> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        [HttpGet]
        public IActionResult Index()
        {
            return View(CreateViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TestDatabaseConnection(CancellationToken cancellationToken)
        {
            var model = CreateViewModel();
            if (!model.CanTestDatabase)
            {
                model.ConnectionSucceeded = false;
                model.Message = "Database connection testing requires the SqlServer bookmark store provider and a configured connection string.";
                return View("Index", model);
            }

            try
            {
                //TODO: Pull this code out into a shared helper class. [Refactoring]
                using var connection = new SqlConnection(
                    _configuration.GetConnectionString("BookmarkStore"));
                await connection.OpenAsync(cancellationToken);

                using var command = connection.CreateCommand();
                command.CommandType = CommandType.Text;
                command.CommandText = "SELECT 1;";
                await command.ExecuteScalarAsync(cancellationToken);

                model.ConnectionSucceeded = true;
                model.Message = "The database connection succeeded.";
            }
            catch (SqlException exception)
            {
                _logger.LogError(exception, "Database connection diagnostics failed.");
                model.ConnectionSucceeded = false;
                model.Message = "The database connection failed. Check the server configuration and application logs.";
            }
            catch (ArgumentException exception)
            {
                _logger.LogError(exception, "Database connection diagnostics failed because the connection string is invalid.");
                model.ConnectionSucceeded = false;
                model.Message = "The database connection failed. Check the server configuration and application logs.";
            }
            catch (InvalidOperationException exception)
            {
                _logger.LogError(exception, "Database connection diagnostics could not open the configured connection.");
                model.ConnectionSucceeded = false;
                model.Message = "The database connection failed. Check the server configuration and application logs.";
            }

            return View("Index", model);
        }

        private DiagnosticsViewModel CreateViewModel()
        {
            var hasConnectionString = !string.IsNullOrWhiteSpace(
                _configuration.GetConnectionString("BookmarkStore"));

            return new DiagnosticsViewModel
            {
                //TODO: Inject the TieredBookmarkStore,
                // and use it to check which data providers exist.
                BookmarkStoreProviders = hasConnectionString
                    ? new List<string> { "SqlServer", "InMemory" }
                    : new List<string> { "InMemory" },
                CanTestDatabase = hasConnectionString
            };
        }
    }
}
