using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace IISGate
{
    // The application runs in a PseudoAppDomain: HttpRuntime.UnloadAppDomain (as a web.config or bin change) restarts it
    // in-process with new static state, while requests keep being served, and the old domain starts unloading.
    [Collection(IISSampleCollection.Name)]
    public class AppDomainTests
    {
        private readonly SampleServer _server;

        public AppDomainTests(SampleServer server)
        {
            _server = server;
        }

        private async Task<(string Domain, int Starts)> Domain()
        {
            var response = await _server.Client.GetAsync("/Domain.aspx");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var match = Regex.Match(await response.Content.ReadAsStringAsync(), @"domain=([0-9a-f-]+);starts=(\d+)");
            Assert.True(match.Success);
            return (match.Groups[1].Value, int.Parse(match.Groups[2].Value));
        }

        // A WebSocket open across a restart: the old domain keeps serving it for <hostingEnvironment shutdownTimeout> (5 s
        // in the sample), then the connection is aborted, as AppDomain.Unload did on IIS, and the domain is collected.
        // Before, the old domain waited for its requests without limit, so a client that stayed kept it alive.
        [Fact]
        public async Task RestartAbortsAWebSocketAfterTheShutdownTimeout()
        {
            await Domain(); // the current start
            int start = Regex.Matches(_server.Output, @"\(start (\d+), in a PseudoAppDomain\)").Select(m => int.Parse(m.Groups[1].Value)).Max();

            using var socket = new ClientWebSocket();
            await socket.ConnectAsync(new UriBuilder(_server.BaseAddress) { Scheme = "ws", Path = "/Echo.ashx" }.Uri, CancellationToken.None);
            Assert.Equal(HttpStatusCode.OK, (await _server.Client.GetAsync("/Restart.aspx")).StatusCode);

            var buffer = new byte[1024];
            var restarted = DateTime.UtcNow;
            bool aborted = false;
            while (!aborted && DateTime.UtcNow - restarted < TimeSpan.FromSeconds(30))
            {
                try
                {
                    await socket.SendAsync(Encoding.UTF8.GetBytes("ping"), WebSocketMessageType.Text, true, CancellationToken.None);
                    var result = await socket.ReceiveAsync(buffer, CancellationToken.None);
                    aborted = result.MessageType == WebSocketMessageType.Close;
                }
                catch (WebSocketException)
                {
                    aborted = true;
                }
                if (!aborted) await Task.Delay(500);
            }
            var elapsed = DateTime.UtcNow - restarted;
            Assert.True(aborted, "the WebSocket stayed open 30 s after the restart");
            Assert.InRange(elapsed, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(20)); // served until the timeout, not beyond

            for (int i = 0; i < 150 && !_server.Output.Contains($"(start {start}) unloaded."); i++)
            {
                await Task.Delay(200);
            }
            Assert.Contains($"(start {start}) unloaded.", _server.Output);
        }

        // Requests /Domain.aspx until it answers from another domain than before, for up to the given time; the last status.
        private async Task<(HttpStatusCode Status, string Domain)> NextDomain(string before, TimeSpan within)
        {
            var until = DateTime.UtcNow + within;
            HttpStatusCode status;
            string domain = before;
            do
            {
                await Task.Delay(200);
                var response = await _server.Client.GetAsync("/Domain.aspx");
                status = response.StatusCode;
                var match = Regex.Match(await response.Content.ReadAsStringAsync(), @"domain=([0-9a-f-]+);");
                if (status == HttpStatusCode.OK && match.Success) domain = match.Groups[1].Value;
            }
            while ((status != HttpStatusCode.OK || domain == before) && DateTime.UtcNow < until);
            return (status, domain);
        }

        // #51: a change in bin or App_Code restarts the application, as on IIS, on every platform. On Linux only web.config
        // did: a deployment that replaced the application's DLLs kept running the old code (found running the smoke
        // test's applications on Linux and Windows: MvcMovie's bin_dotnet, MiniBlog's app_code).
        [Theory]
        [InlineData("bin_dotnet", "restart.gate")]
        [InlineData("App_Code", "DomainState.cs")]
        public async Task BinAndAppCodeChangesRestartTheApplication(string folder, string file)
        {
            var (before, _) = await Domain();
            var path = Path.Combine(_server.SampleDirectory, folder, file);
            if (file.EndsWith(".cs")) File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
            else File.WriteAllText(path, DateTime.UtcNow.ToString("O"));

            var (status, after) = await NextDomain(before, TimeSpan.FromSeconds(20));
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.NotEqual(before, after);
        }

        // #49: changes while the next start is still starting shut that start down too, and the application starts again,
        // as IIS starts another AppDomain. The host kept the stopped start: every request was 503 Server Too Busy until
        // the process restarted (Bonobo Git Server and mojoPortal on Windows, whose writes into bin_dotnet restart them;
        // a deployment copying files does the same).
        [Fact]
        public async Task ChangesWhileTheNextStartStartsEndInARunningStart()
        {
            var (before, _) = await Domain();
            var config = Path.Combine(_server.SampleDirectory, "Web.config");
            for (int i = 0; i < 30; i++)
            {
                File.SetLastWriteTimeUtc(config, DateTime.UtcNow);
                await Task.Delay(100);
            }

            var (status, after) = await NextDomain(before, TimeSpan.FromSeconds(30));
            Assert.Equal(HttpStatusCode.OK, status);
            Assert.NotEqual(before, after);
            await Task.Delay(2000);
            Assert.Equal(HttpStatusCode.OK, (await _server.Client.GetAsync("/Domain.aspx")).StatusCode);
        }

        [Fact]
        public async Task UnloadAppDomainRestartsInProcess()
        {
            var (before, starts) = await Domain();
            Assert.Equal(before, (await Domain()).Domain);
            Assert.Equal(1, starts); // Application_Start once per domain

            // Work in the old domain that leaves its types in the shared framework's caches: data binding over the app's
            // types (TypeDescriptor, a TypeConverter, [MetadataType]), DbProviderFactories, a typed DataSet and its
            // TableAdapters, ASMX (XmlSerializer, SOAP and JSON), ASP.NET AJAX.
            Assert.Contains("Dune|size:L", await _server.Client.GetStringAsync("/data/Binding.aspx"));
            Assert.Contains("updateall=4/False;", await _server.Client.GetStringAsync("/data/TypedDataSet.aspx?reset=1"));
            Assert.Equal(HttpStatusCode.OK, (await _server.Client.GetAsync("/data/Providers.aspx")).StatusCode);
            var soap = new StringContent("<?xml version=\"1.0\"?><soap:Envelope xmlns:soap=\"http://schemas.xmlsoap.org/soap/envelope/\"><soap:Body>"
                + "<GetItem xmlns=\"http://example.com/catalog\"><id>3</id></GetItem></soap:Body></soap:Envelope>", System.Text.Encoding.UTF8, "text/xml");
            soap.Headers.Add("SOAPAction", "\"http://example.com/catalog/GetItem\"");
            Assert.Equal(HttpStatusCode.OK, (await _server.Client.PostAsync("/services/Catalog.asmx", soap)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await _server.Client.PostAsync("/services/Catalog.asmx/GetItem",
                new StringContent("{\"id\":3}", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await _server.Client.GetAsync("/ajax/Panel.aspx")).StatusCode);

            var restart = await _server.Client.GetAsync("/Restart.aspx");
            Assert.Equal(HttpStatusCode.OK, restart.StatusCode);

            string after = before;
            int afterStarts = 0;
            for (int i = 0; i < 100 && after == before; i++)
            {
                await Task.Delay(100);
                (after, afterStarts) = await Domain(); // every request is answered while the old domain shuts down
            }
            Assert.NotEqual(before, after);
            Assert.Equal(1, afterStarts); // the new domain's own static state

            // The old domain shut down, started unloading and is collected: nothing outside it references it any more
            // (the sample checks every 2 seconds; GATE_RECYCLE_CHECK).
            for (int i = 0; i < 300 && !_server.Output.Contains("(start 1) unloaded."); i++)
            {
                await Task.Delay(200);
            }
            Assert.Contains("(start 1) is unloading.", _server.Output);
            Assert.Contains("(start 1) unloaded.", _server.Output);
            Assert.DoesNotContain("has not unloaded", _server.Output);
        }
    }
}
