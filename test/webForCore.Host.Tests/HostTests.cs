using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using WebForCoreGate;
using Xunit;

namespace HostTests
{
    // webforcore-host (#56) with test/webForCore.Host.Sample, and on its own. One class: the tests share the sample's
    // folder (its compilation output), so they run one at a time.
    public partial class HostTests
    {
        const string Sample = "webForCore.Host.Sample";
        static readonly string Repository = WebForCoreHost.Repository(Path.Combine("test", Sample));
        static readonly string SampleDirectory = Path.Combine(Repository, "test", Sample);

        static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        sealed class Running : IDisposable
        {
            readonly StringBuilder output = new StringBuilder();
            public Process Process { get; }
            public Uri Address { get; }
            public HttpClient Client { get; }

            readonly string tempDirectory;

            public Running(ProcessStartInfo start, Uri address, string tempDirectory = null)
            {
                this.tempDirectory = tempDirectory;
                Address = address;
                Process = Process.Start(start);
                Process.OutputDataReceived += (s, e) => { lock (output) output.AppendLine(e.Data); };
                Process.ErrorDataReceived += (s, e) => { lock (output) output.AppendLine(e.Data); };
                Process.BeginOutputReadLine();
                Process.BeginErrorReadLine();
                Client = new HttpClient { BaseAddress = address, Timeout = TimeSpan.FromSeconds(120) };
            }

            public string Output { get { lock (output) return output.ToString(); } }

            // The first answer that isn't a refused connection (the host or the application is up).
            public async Task<HttpResponseMessage> GetAsync(string path)
            {
                var deadline = DateTime.UtcNow.AddSeconds(90);
                while (true)
                {
                    try { return await Client.GetAsync(path); }
                    catch (HttpRequestException) when (DateTime.UtcNow < deadline && !Process.HasExited) { await Task.Delay(250); }
                }
            }

            // The failure message for an answer a test didn't expect (#204): its status and the error it names first
            // (ASP.NET's error page is long, and the host's output longer), then, on Linux, how many inotify instances
            // the user's processes hold against the limit, since a shared machine that has used them up fails a worker's
            // first request with 500 ("Failed to start monitoring changes", #107); then the page and the host's output.
            public string Unexpected(string path, HttpResponseMessage response, string body)
            {
                var message = new StringBuilder($"{(int)response.StatusCode} {response.StatusCode} for {path}");
                var title = Regex.Match(body, "<title>(.*?)</title>", RegexOptions.Singleline);
                if (title.Success) message.Append($": {WebUtility.HtmlDecode(title.Groups[1].Value.Trim())}");
                var details = Regex.Match(body, "Exception Details: </b>(.*?)<br>", RegexOptions.Singleline);
                if (details.Success) message.Append($"\nException: {WebUtility.HtmlDecode(Regex.Replace(details.Groups[1].Value, "<[^>]*>", "").Trim())}");
                return Explain(message.ToString(), $"--- the answer ---\n{body}");
            }

            // A failure message: what failed, then, on Linux, the user's inotify instances (a worker whose initialization
            // page fails for want of one is warm at once, and the overlap a recycle test expects is shorter), then the
            // host's output.
            public string Explain(string failure, string detail = null)
            {
                var message = new StringBuilder(failure);
                if (OperatingSystem.IsLinux()) message.Append($"\n{InotifyInstances()}");
                if (detail != null) message.Append($"\n{detail}");
                message.Append($"\n--- the host's output ---\n{Output}");
                return message.ToString();
            }

            static string InotifyInstances()
            {
                int held = 0;
                foreach (var process in System.IO.Directory.EnumerateDirectories("/proc"))
                {
                    if (!int.TryParse(Path.GetFileName(process), out _)) continue;
                    // Only the user's own processes' descriptors can be read; a process can exit meanwhile.
                    try
                    {
                        foreach (var fd in System.IO.Directory.EnumerateFileSystemEntries(Path.Combine(process, "fd")))
                            if (new FileInfo(fd).LinkTarget == "anon_inode:inotify") held++;
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                }
                // The limit of the user namespace the tests run in (fs.inotify.max_user_instances in the initial one).
                string limit;
                try { limit = File.ReadAllText("/proc/sys/user/max_inotify_instances").Trim(); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { limit = "?"; }
                return $"inotify instances held by this user's processes now: {held} of {limit}";
            }

            public async Task WaitForOutput(string text, TimeSpan within)
            {
                var deadline = DateTime.UtcNow + within;
                while (!Output.Contains(text) && DateTime.UtcNow < deadline) await Task.Delay(200);
                Assert.Contains(text, Output);
            }

            public void Dispose()
            {
                Client.Dispose();
                if (!Process.HasExited)
                {
                    Process.Kill(entireProcessTree: true);
                    Process.WaitForExit(10000);
                }
                Process.Dispose();
                if (tempDirectory != null) WebForCoreHost.DeleteTempDirectory(tempDirectory);
            }
        }

        // IIS's rapid-fail protection: after this many workers fail within the interval, no more are started, and
        // requests get 503.
        [Fact]
        public async Task RapidFailProtectionStopsStartingWorkers()
        {
            var folder = Directory.CreateTempSubdirectory("webforcore-rapidfail-");
            try
            {
                // Not an application: each worker exits at once.
                File.WriteAllText(Path.Combine(folder.FullName, "Broken.dll"), "not an assembly");
                var address = new Uri($"http://127.0.0.1:{FreePort()}");
                var start = WebForCoreHost.StartInfo(Repository, folder.FullName, "Broken", new Dictionary<string, string>
                {
                    ["Kestrel__Endpoints__Http__Url"] = address.ToString(),
                    ["WebForCore__Host__RapidFailProtectionMaxCrashes"] = "3",
                    ["WebForCore__Host__QueueTimeout"] = "00:00:30",
                }, out var temp);
                start.ArgumentList[2] = "Broken.dll";
                using var host = new Running(start, address, temp);
                var response = await host.GetAsync("/");
                Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
                await host.WaitForOutput("Rapid-fail protection: 3 worker failures", TimeSpan.FromSeconds(30));
                Assert.Contains("Started worker 3 ", host.Output);
                Assert.DoesNotContain("Started worker 4 ", host.Output);
                // Later requests too, without starting workers.
                Assert.Equal(HttpStatusCode.ServiceUnavailable, (await host.Client.GetAsync("/")).StatusCode);
                Assert.DoesNotContain("Started worker 4 ", host.Output);
            }
            finally
            {
                folder.Delete(recursive: true);
            }
        }

        // A worker never outlives its host: when the host ends (here, killed), the worker's stdin closes and it stops.
        [Fact]
        public async Task WorkersStopWhenTheHostEnds()
        {
            var address = new Uri($"http://127.0.0.1:{FreePort()}");
            var start = WebForCoreHost.StartInfo(Repository, SampleDirectory, Sample, new Dictionary<string, string>
            {
                ["Kestrel__Endpoints__Http__Url"] = address.ToString(),
            }, out var temp);
            using var host = new Running(start, address, temp);
            var response = await host.GetAsync("/Default.aspx");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var match = Regex.Match(await response.Content.ReadAsStringAsync(), @"process=(\d+);");
            Assert.True(match.Success);
            using var worker = Process.GetProcessById(int.Parse(match.Groups[1].Value));

            host.Process.Kill(entireProcessTree: false);
            Assert.True(worker.WaitForExit(30000), "the worker was still running 30 s after its host ended");
        }

        // IIS's integrated pipeline resolves the types of <system.webServer><modules> before Application_Start, and a type
        // name without its assembly makes ASP.NET load the bin folder's assemblies (<add assembly="*"/>) to look for it. So
        // an application finds every bin assembly loaded at start, even when BuildManager's preStartInitList.web cache spares
        // it the bin scan for PreApplicationStartMethods, as on every start after the first. SmartStoreNET registers its
        // administration's routes from the loaded assemblies, and SmartStore.Admin is referenced by nothing: from the second
        // start on, /admin was its 404 page, because webForCore resolved the modules' types after Application_Start.
        [Fact]
        public async Task EveryStartFindsTheBinFolderLoadedInApplicationStart()
        {
            var address = new Uri($"http://127.0.0.1:{FreePort()}");
            var start = WebForCoreHost.StartInfo(Repository, SampleDirectory, Sample, new Dictionary<string, string>
            {
                ["Kestrel__Endpoints__Http__Url"] = address.ToString(),
            }, out var temp);
            using var host = new Running(start, address, temp);
            var response = await host.GetAsync("/BinOnly.aspx");
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(body.StartsWith("loaded at start: True;", StringComparison.Ordinal), host.Unexpected("/BinOnly.aspx", response, body));
            var firstProcess = body.Substring(body.IndexOf("process=", StringComparison.Ordinal));

            for (int restart = 1; restart <= 2; restart++)
            {
                Assert.Equal(HttpStatusCode.OK, (await host.Client.GetAsync("/Restart.aspx")).StatusCode);
                // The next worker answers once the old one has handed over.
                var deadline = DateTime.UtcNow.AddSeconds(60);
                do
                {
                    await Task.Delay(500);
                    response = await host.Client.GetAsync("/BinOnly.aspx");
                    body = await response.Content.ReadAsStringAsync();
                }
                while (DateTime.UtcNow < deadline && (response.StatusCode != HttpStatusCode.OK || body.EndsWith(firstProcess, StringComparison.Ordinal)));
                Assert.True(body.StartsWith("loaded at start: True;", StringComparison.Ordinal), host.Unexpected($"/BinOnly.aspx after restart {restart}", response, body));
                firstProcess = body.Substring(body.IndexOf("process=", StringComparison.Ordinal));
            }
        }

        // #241: an application whose plugin manager copies its plugin assemblies to Temporary ASP.NET Files before it starts,
        // renaming a copy in use out of the way, then loads them and compiles pages against them (PluginManager.cs, as
        // nopCommerce's and SmartStoreNET's do), restarts while a request goes on: each time, its next worker replaces the
        // copy, and the copy a worker has loaded can be renamed, as on .NET Framework. On Windows .NET's loader kept the
        // copy open without delete sharing, so after nopCommerce's installer restart the rename failed ("being used by
        // another process"); webForCore now loads such assemblies from a shadow copy (AssemblyLoaderNetCore.LoadProbed).
        [Fact]
        public async Task AfterARestartThePluginManagerCanReplaceTheOldWorkersPluginCopies()
        {
            var address = new Uri($"http://127.0.0.1:{FreePort()}");
            var start = WebForCoreHost.StartInfo(Repository, SampleDirectory, Sample, new Dictionary<string, string>
            {
                ["Kestrel__Endpoints__Http__Url"] = address.ToString(),
            }, out var temp);
            using var host = new Running(start, address, temp);
            var response = await host.GetAsync("/Plugin.aspx");
            var body = await response.Content.ReadAsStringAsync();
            const string Expected = "plugin: ok (copied; self-rename ok), host plugin";
            Assert.True(body == Expected, host.Unexpected("/Plugin.aspx", response, body));

            for (int restart = 1; restart <= 3; restart++)
            {
                // The restart is known while its request goes on (3 s); the page is asked for meanwhile.
                var restarting = host.Client.GetAsync("/RestartSlow.aspx");
                await Task.Delay(500);
                response = await host.Client.GetAsync("/Plugin.aspx");
                body = await response.Content.ReadAsStringAsync();
                // Replaced as nopCommerce's plugin manager does it: copied over, or renamed out of the way and copied.
                if (body != Expected && body != "plugin: ok (renamed and copied; self-rename ok), host plugin")
                {
                    var status = await (await host.Client.GetAsync("/PluginStatus.aspx")).Content.ReadAsStringAsync();
                    Assert.Fail(host.Unexpected($"/Plugin.aspx after restart {restart} ({status})", response, body));
                }
                Assert.Equal(HttpStatusCode.OK, (await restarting).StatusCode);
            }
        }

        // Without webforcore-host (dotnet run), the application serves its own endpoints, and a restart stops the process
        // (for whatever started it to start it again).
        [Fact]
        public async Task AnApplicationRunOnItsOwnStopsWhenItRestarts()
        {
            var address = new Uri($"http://127.0.0.1:{FreePort()}");
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = SampleDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.ArgumentList.Add($"bin_dotnet/{Sample}.dll");
            start.ArgumentList.Add("--urls");
            start.ArgumentList.Add(address.ToString());
            using var app = new Running(start, address);
            var response = await app.GetAsync("/Default.aspx");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Contains($"process={app.Process.Id};", await response.Content.ReadAsStringAsync());

            Assert.Equal(HttpStatusCode.OK, (await app.Client.GetAsync("/Restart.aspx")).StatusCode);
            Assert.True(app.Process.WaitForExit(60000), "the application was still running 60 s after it restarted");
            Assert.Contains("restarted outside webforcore-host: stopping the process", app.Output);
        }

        // A process without a locale has the invariant culture, which IIS never has: the application warns when it starts,
        // unless <globalization> gives requests a culture (the sample's Web.config doesn't) (#97).
        [NotOnWindowsTheory("the culture comes from the user's locale, not LC_ALL")]
        [InlineData("C", true)]
        [InlineData("en_US.UTF-8", false)]
        public async Task AnApplicationWithoutALocaleWarnsOfTheInvariantCulture(string locale, bool warns)
        {
            var address = new Uri($"http://127.0.0.1:{FreePort()}");
            var start = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = SampleDirectory,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            start.ArgumentList.Add($"bin_dotnet/{Sample}.dll");
            start.ArgumentList.Add("--urls");
            start.ArgumentList.Add(address.ToString());
            start.Environment["LC_ALL"] = locale;
            using var app = new Running(start, address);
            Assert.Equal(HttpStatusCode.OK, (await app.GetAsync("/Default.aspx")).StatusCode);
            const string warning = "runs with the invariant culture";
            if (warns) await app.WaitForOutput(warning, TimeSpan.FromSeconds(30));
            else
            {
                await app.WaitForOutput("Started application", TimeSpan.FromSeconds(30));
                await Task.Delay(1000);
                Assert.DoesNotContain(warning, app.Output);
            }
        }
    }

    // A theory that is skipped on Windows, with the reason, where the code under test takes Windows' own path.
    public sealed class NotOnWindowsTheoryAttribute : TheoryAttribute
    {
        public NotOnWindowsTheoryAttribute(string reason)
        {
            if (OperatingSystem.IsWindows()) Skip = "Windows: " + reason;
        }
    }
}
