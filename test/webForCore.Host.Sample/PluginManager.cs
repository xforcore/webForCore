using System;
using System.IO;
using System.Reflection;
using System.Web;
using System.Web.Compilation;

[assembly: PreApplicationStartMethod(typeof(HostSample.PluginManager), nameof(HostSample.PluginManager.Initialize))]

namespace HostSample
{
    // #241: what nopCommerce 3.90's PluginManager (and SmartStoreNET's) does before the application starts, in full
    // trust: copy each plugin assembly to the domain's dynamic directory (Temporary ASP.NET Files); if the copy there is in
    // use, rename it out of the way (Windows allows renaming a loaded assembly) and copy again; load the copy and add it
    // to the assemblies pages compile against. After a restart the previous worker has loaded the copy. Plugin.aspx,
    // which is compiled against it, reports how it went.
    public static class PluginManager
    {
        public static string Status = "not run";

        public static void Initialize()
        {
            try
            {
                var plugin = new FileInfo(Path.Combine(AppContext.BaseDirectory, "plugins", "HostPlugin.dll"));
                var copy = new FileInfo(Path.Combine(AppDomain.CurrentDomain.DynamicDirectory ?? HttpRuntime.CodegenDir, plugin.Name));
                string how = "copied";
                try
                {
                    File.Copy(plugin.FullName, copy.FullName, true);
                }
                catch (IOException)
                {
                    try
                    {
                        File.Move(copy.FullName, copy.FullName + Guid.NewGuid().ToString("N") + ".old");
                    }
                    catch (IOException exc)
                    {
                        throw new IOException(copy.FullName + " rename failed, cannot initialize plugin", exc);
                    }
                    File.Copy(plugin.FullName, copy.FullName, true);
                    how = "renamed and copied";
                }
                var assembly = Assembly.Load(AssemblyName.GetAssemblyName(copy.FullName));
                BuildManager.AddReferencedAssembly(assembly);
                // And, as on .NET Framework, the copy this worker has just loaded can be renamed.
                string self;
                try
                {
                    File.Move(copy.FullName, copy.FullName + ".probe");
                    File.Move(copy.FullName + ".probe", copy.FullName);
                    self = "self-rename ok";
                }
                catch (IOException ex)
                {
                    self = "self-rename failed: " + ex.Message;
                }
                Status = "ok (" + how + "; " + self + ")";
            }
            catch (Exception ex)
            {
                Status = ex.GetType().Name + ": " + ex.Message + (ex.InnerException != null ? " <- " + ex.InnerException.Message : "");
            }
        }
    }
}
