// webForCore's own code (webForCore.Compat, optional; see AppDomain.cs).
//
// .NET Framework's System.AppDomainSetup, as code compiled against .NET Framework's mscorlib finds it. .NET keeps only
// ApplicationBase and TargetFrameworkName. AppDomain.SetupInformation returns one describing the application as ASP.NET
// on .NET Framework described each application's domain: ApplicationBase the application's folder, PrivateBinPath its
// assemblies' folder (bin_dotnet under webForCore, relative to ApplicationBase), PrivateBinPathProbe "*" (only the
// private path is probed), ConfigurationFile its Web.config. Libraries read these to find the application's assemblies
// or its configuration file (Autofac.Configuration 3.x). Outside an ASP.NET application (no
// ".appPath" in the domain's data, which webForCore's host sets) it describes the process: its base directory, and the
// .NET application's own configuration file.
//
// Setting a property changes this copy only, as setting one on .NET Framework's SetupInformation copy did; with no
// domains to create, nothing reads a new AppDomainSetup.
using System.Collections.Generic;
using System.IO;

namespace System
{
    public sealed class AppDomainSetup
    {
        public AppDomainSetup()
        {
        }

        internal static AppDomainSetup ForCurrentApplication()
        {
            var setup = new AppDomainSetup();
            string baseDirectory = AppContext.BaseDirectory;
            string appPath = AppDomain.CurrentDomain.GetData(".appPath") as string;
            setup.ApplicationName = AppDomain.CurrentDomain.GetData(".appId") as string ?? AppDomain.CurrentDomain.FriendlyName;
            setup.TargetFrameworkName = AppContext.TargetFrameworkName;
            if (!string.IsNullOrEmpty(appPath))
            {
                // An ASP.NET application: its folder, and its assemblies' folder (bin_dotnet) under it.
                setup.ApplicationBase = appPath;
                string relative = Path.GetRelativePath(appPath, baseDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                setup.PrivateBinPath = relative == "." || relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? null : relative;
                setup.PrivateBinPathProbe = setup.PrivateBinPath != null ? "*" : null;
                setup.ConfigurationFile = Path.Combine(appPath, "web.config");
            }
            else
            {
                setup.ApplicationBase = baseDirectory;
                setup.ConfigurationFile = AppContext.GetData("APP_CONFIG_FILE") as string;
            }
            setup.ShadowCopyFiles = "false";
            return setup;
        }

        public string ApplicationBase { get; set; }
        public string ApplicationName { get; set; }
        public string CachePath { get; set; }
        public string ConfigurationFile { get; set; }
        public bool DisallowApplicationBaseProbing { get; set; }
        public bool DisallowBindingRedirects { get; set; }
        public bool DisallowCodeDownload { get; set; }
        public bool DisallowPublisherPolicy { get; set; }
        public string DynamicBase { get; set; }
        public string LicenseFile { get; set; }
        public LoaderOptimization LoaderOptimization { get; set; }
        public string[] AppDomainInitializerArguments { get; set; }
        public string AppDomainManagerAssembly { get; set; }
        public string AppDomainManagerType { get; set; }
        public string[] PartialTrustVisibleAssemblies { get; set; }
        public string PrivateBinPath { get; set; }
        public string PrivateBinPathProbe { get; set; }
        public bool SandboxInterop { get; set; }
        public string ShadowCopyDirectories { get; set; }
        public string ShadowCopyFiles { get; set; }
        public string TargetFrameworkName { get; set; }

        private byte[] _configurationBytes;

        public byte[] GetConfigurationBytes() => _configurationBytes == null ? null : (byte[])_configurationBytes.Clone();
        public void SetConfigurationBytes(byte[] value) => _configurationBytes = value;
        public void SetCompatibilitySwitches(IEnumerable<string> switches)
        {
        }
        public void SetNativeFunction(string functionName, int functionVersion, IntPtr functionPointer)
        {
        }
    }
}
