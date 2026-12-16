using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using NUnit.Framework;

namespace BookmarkImportClient.Web.UAT
{
    // Runs once for the whole UAT run and sets BaseUrl for the tests.
    // If UAT_BASE_URL is set, the tests use that site. Otherwise the web app is started locally.
    [SetUpFixture]
    public class AppFixture
    {
        public static string BaseUrl { get; private set; }

        private Process _appProcess;
        private string _localAppDataDirectory;
        private readonly StringBuilder _appOutput = new StringBuilder();

        [OneTimeSetUp]
        public async Task StartAppAsync()
        {
            var externalUrl = Environment.GetEnvironmentVariable("UAT_BASE_URL");
            if (!string.IsNullOrWhiteSpace(externalUrl))
            {
                BaseUrl = externalUrl.TrimEnd('/');
                return;
            }

            var repoRoot = FindRepoRoot();
            BaseUrl = $"http://127.0.0.1:{GetFreePort()}";
            _localAppDataDirectory = Path.Combine(
                Path.GetTempPath(),
                $"bookmark-analyzer-uat-{Guid.NewGuid():N}");

            var startInfo = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = repoRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false
            };
            startInfo.ArgumentList.Add("run");
            startInfo.ArgumentList.Add("--project");
            startInfo.ArgumentList.Add(Path.Combine(repoRoot, "BookmarkImportClient.Web"));
            startInfo.ArgumentList.Add("-c");
            startInfo.ArgumentList.Add("Release");
            startInfo.ArgumentList.Add("--no-launch-profile");
            startInfo.Environment["ASPNETCORE_URLS"] = BaseUrl;
            startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
            startInfo.Environment["Authentication__DatabasePath"] =
                Path.Combine(_localAppDataDirectory, "bookmark-auth.db");
            startInfo.Environment["Authentication__DataProtectionKeysPath"] =
                Path.Combine(_localAppDataDirectory, "DataProtection-Keys");

            _appProcess = new Process { StartInfo = startInfo };
            _appProcess.OutputDataReceived += (_, e) => AppendOutput(e.Data);
            _appProcess.ErrorDataReceived += (_, e) => AppendOutput(e.Data);
            _appProcess.Start();
            _appProcess.BeginOutputReadLine();
            _appProcess.BeginErrorReadLine();

            await WaitUntilRespondingAsync();
        }

        [OneTimeTearDown]
        public void StopApp()
        {
            try
            {
                if (_appProcess != null && !_appProcess.HasExited)
                {
                    _appProcess.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
                // The process already exited.
            }

            _appProcess?.Dispose();
            _appProcess = null;
            if (_localAppDataDirectory != null && Directory.Exists(_localAppDataDirectory))
            {
                Directory.Delete(_localAppDataDirectory, recursive: true);
                _localAppDataDirectory = null;
            }
        }

        private void AppendOutput(string line)
        {
            if (line == null)
            {
                return;
            }

            lock (_appOutput)
            {
                _appOutput.AppendLine(line);
            }
        }

        private string GetOutput()
        {
            lock (_appOutput)
            {
                return _appOutput.ToString();
            }
        }

        private async Task WaitUntilRespondingAsync()
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var deadline = DateTime.UtcNow.AddSeconds(120);

            while (DateTime.UtcNow < deadline)
            {
                if (_appProcess.HasExited)
                {
                    var exitCode = _appProcess.ExitCode;
                    StopApp();
                    Assert.Fail($"The web app exited early with code {exitCode}.{Environment.NewLine}{GetOutput()}");
                }

                try
                {
                    var response = await client.GetAsync(BaseUrl + "/");
                    if (response.IsSuccessStatusCode)
                    {
                        return;
                    }
                }
                catch (HttpRequestException)
                {
                    // Not up yet.
                }
                catch (TaskCanceledException)
                {
                    // Not up yet.
                }

                await Task.Delay(1000);
            }

            var output = GetOutput();
            StopApp();
            Assert.Fail($"The web app did not respond within 120 seconds.{Environment.NewLine}{output}");
        }

        private static string FindRepoRoot()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "AccountBookmarkSync.sln")))
            {
                dir = dir.Parent;
            }

            if (dir == null)
            {
                throw new InvalidOperationException(
                    "Could not find AccountBookmarkSync.sln above " + AppContext.BaseDirectory);
            }

            return dir.FullName;
        }

        private static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}
