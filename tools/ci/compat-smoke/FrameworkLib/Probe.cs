using System;
using System.Reflection;
using System.Reflection.Emit;
using System.Text;

namespace FrameworkLib
{
    // What the DLLs webForCore.Compat is for call: members of AppDomain and AppDomainSetup that .NET removed, and one
    // that .NET kept (GetAssemblies). Each line is "name: value", or the exception's type.
    public static class Probe
    {
        public static string Report()
        {
            var text = new StringBuilder();
            Line(text, "DefineDynamicAssembly", () => AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("Compat.Dynamic"), AssemblyBuilderAccess.Run).GetName().Name);
            // RunAndSave, which .NET doesn't have: a run-only assembly.
            Line(text, "DefineDynamicAssembly RunAndSave", () => AppDomain.CurrentDomain.DefineDynamicAssembly(new AssemblyName("Compat.Saved"), AssemblyBuilderAccess.RunAndSave).GetName().Name);
            Line(text, "ApplicationBase", () => AppDomain.CurrentDomain.SetupInformation.ApplicationBase);
            Line(text, "PrivateBinPath", () => AppDomain.CurrentDomain.SetupInformation.PrivateBinPath);
            Line(text, "PrivateBinPathProbe", () => AppDomain.CurrentDomain.SetupInformation.PrivateBinPathProbe);
            Line(text, "ConfigurationFile", () => AppDomain.CurrentDomain.SetupInformation.ConfigurationFile);
            Line(text, "appPath", () => (string)AppDomain.CurrentDomain.GetData(".appPath"));
            Line(text, "GetAssemblies", () => AppDomain.CurrentDomain.GetAssemblies().Length > 0 ? "yes" : "none");
            Line(text, "CreateDomain", () => AppDomain.CreateDomain("other").FriendlyName);
            // The known limit (docs/MIGRATING.md): .NET's Thread.GetDomain() returns .NET's AppDomain, not this one.
            Line(text, "Thread.GetDomain", () => System.Threading.Thread.GetDomain().FriendlyName);
            return text.ToString();
        }

        // In a method of its own: a missing member fails the method that calls it when it is compiled.
        private static void Line(StringBuilder text, string name, Func<string> value)
        {
            string result;
            try { result = value() ?? "(null)"; }
            catch (Exception e) { result = e.GetType().Name; }
            text.Append(name).Append(": ").Append(result).Append('\n');
        }
    }
}
