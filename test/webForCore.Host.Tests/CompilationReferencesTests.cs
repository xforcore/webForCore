using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace HostTests
{
    public partial class HostTests
    {
        // A site that clears <compilation><assemblies> and adds a few of its own (Kudu) still compiles pages that use
        // System.dll's types (and the root web.config's System.Collections.Specialized and System.Text.RegularExpressions
        // imports, System.dll's namespaces too): .NET Framework's BuildManager always references System.Web and Component's assembly,
        // System.dll there; on .NET Component is in System.ComponentModel.Primitives, so webForCore references the System
        // facade too, which brings the assemblies its types are in (#265).
        [Fact]
        public async Task AClearedAssembliesListStillReferencesSystem()
        {
            var temp = Directory.CreateTempSubdirectory("webforcore-refs-").FullName;
            try
            {
                var site = Path.Combine(temp, "site");
                Site.CopyDirectory(Path.Combine(SampleDirectory, "bin_dotnet"), Path.Combine(site, "bin_dotnet"));
                File.WriteAllText(Path.Combine(site, "Web.config"), """
                    <?xml version="1.0" encoding="utf-8"?>
                    <configuration>
                      <system.web>
                        <compilation debug="false" targetFramework="4.8">
                          <assemblies>
                            <clear />
                            <add assembly="System.Core, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" />
                            <add assembly="System.Xml, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" />
                            <add assembly="System.Xml.Linq, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089" />
                          </assemblies>
                        </compilation>
                        <httpRuntime targetFramework="4.8" />
                      </system.web>
                    </configuration>
                    """);
                // System.dll's types on .NET Framework, each in an assembly of its own on .NET.
                File.WriteAllText(Path.Combine(site, "SystemTypes.aspx"), """
                    <%@ Page Language="C#" %><% Response.ContentType = "text/plain"; %>FileVersionInfo=<%= System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(object).Assembly.Location).FileName.Length > 0 %>;Process=<%= System.Diagnostics.Process.GetCurrentProcess().Id > 0 %>;Stopwatch=<%= System.Diagnostics.Stopwatch.IsHighResolution || true %>;
                    """);
                var address = new Uri($"http://127.0.0.1:{FreePort()}");
                var start = new ProcessStartInfo("dotnet")
                {
                    WorkingDirectory = site,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                };
                start.ArgumentList.Add($"bin_dotnet/{Sample}.dll");
                start.ArgumentList.Add("--urls");
                start.ArgumentList.Add(address.ToString());
                var tmp = Path.Combine(temp, "tmp");
                Directory.CreateDirectory(tmp);
                foreach (var variable in new[] { "TMPDIR", "TEMP", "TMP" }) start.Environment[variable] = tmp;
                using var app = new Running(start, address);
                var response = await app.GetAsync("/SystemTypes.aspx");
                var answer = await response.Content.ReadAsStringAsync();
                Assert.True(response.StatusCode == HttpStatusCode.OK, $"{(int)response.StatusCode}: {answer}\n{app.Output}");
                Assert.Equal("FileVersionInfo=True;Process=True;Stopwatch=True;", answer.Trim());
            }
            finally
            {
                try { Directory.Delete(temp, recursive: true); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
            }
        }
    }
}
