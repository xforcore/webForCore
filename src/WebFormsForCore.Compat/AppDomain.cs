// webForCore's own code (webForCore.Compat, optional; docs/MIGRATING.md, "Old .NET Framework DLLs that call AppDomain
// members .NET removed").
//
// .NET Framework's System.AppDomain, as code compiled against .NET Framework's mscorlib finds it: the package's mscorlib
// facade sends System.AppDomain here, and every other type where .NET's own facade does. .NET has one domain per
// process, and its own AppDomain keeps the members that still mean something there. This class has .NET Framework 4.8's
// public members: those .NET's AppDomain has call it, and those .NET removed do what they did in the one domain:
// DefineDynamicAssembly is AssemblyBuilder.DefineDynamicAssembly (Reflection.Emit's dynamic assemblies no longer belong
// to a domain), the overloads that take evidence or permission sets ignore them (.NET has no code access security),
// SetupInformation describes the application (AppDomainSetup), and CreateDomain throws as .NET's does.
//
// Members whose signatures name types .NET doesn't have (ActivationContext, ApplicationIdentity, ApplicationTrust,
// AppDomainManager, CrossAppDomainDelegate, PolicyLevel, StrongName, SecurityContextSource) aren't here: code that
// calls them fails as it does without this package.
//
// A known limit: .NET's Thread.GetDomain() returns .NET's AppDomain, so code compiled against .NET Framework that calls
// it doesn't find it once this package is there (MissingMethodException); docs/MIGRATING.md says which libraries do.
extern alias core;

using System.Collections.Generic;
using AssemblyHashAlgorithm = System.Configuration.Assemblies.AssemblyHashAlgorithm;
using System.Globalization;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.Remoting;
using System.Security;
using System.Security.Policy;
using System.Security.Principal;
using CoreDomain = core::System.AppDomain;

namespace System
{
    public sealed class AppDomain : MarshalByRefObject
    {
        private static readonly AppDomain s_current = new AppDomain();

        private AppDomain()
        {
        }

        private static CoreDomain Core => CoreDomain.CurrentDomain;

        public static AppDomain CurrentDomain => s_current;

        // ---- Events: the domain's own ----

        public event AssemblyLoadEventHandler AssemblyLoad { add => Core.AssemblyLoad += value; remove => Core.AssemblyLoad -= value; }
        public event ResolveEventHandler AssemblyResolve { add => Core.AssemblyResolve += value; remove => Core.AssemblyResolve -= value; }
        public event EventHandler DomainUnload { add => Core.DomainUnload += value; remove => Core.DomainUnload -= value; }
        public event EventHandler<Runtime.ExceptionServices.FirstChanceExceptionEventArgs> FirstChanceException { add => Core.FirstChanceException += value; remove => Core.FirstChanceException -= value; }
        public event EventHandler ProcessExit { add => Core.ProcessExit += value; remove => Core.ProcessExit -= value; }
        public event ResolveEventHandler ReflectionOnlyAssemblyResolve { add => Core.ReflectionOnlyAssemblyResolve += value; remove => Core.ReflectionOnlyAssemblyResolve -= value; }
        public event ResolveEventHandler ResourceResolve { add => Core.ResourceResolve += value; remove => Core.ResourceResolve -= value; }
        public event ResolveEventHandler TypeResolve { add => Core.TypeResolve += value; remove => Core.TypeResolve -= value; }
        public event UnhandledExceptionEventHandler UnhandledException { add => Core.UnhandledException += value; remove => Core.UnhandledException -= value; }

        // ---- Properties ----

        public string BaseDirectory => Core.BaseDirectory;
        public string DynamicDirectory => Core.DynamicDirectory;
        public string FriendlyName => Core.FriendlyName;
        public int Id => Core.Id;
        public bool IsFullyTrusted => Core.IsFullyTrusted;
        public bool IsHomogenous => Core.IsHomogenous;
        public PermissionSet PermissionSet => Core.PermissionSet;
        public string RelativeSearchPath => Core.RelativeSearchPath;
        public bool ShadowCopyFiles => Core.ShadowCopyFiles;
        // .NET Framework's default domain had no evidence a caller could use; .NET has no code access security.
        public Evidence Evidence => null;
        // A new AppDomainSetup each time, as .NET Framework returned a copy.
        public AppDomainSetup SetupInformation => AppDomainSetup.ForCurrentApplication();

        public static bool MonitoringIsEnabled { get => CoreDomain.MonitoringIsEnabled; set => CoreDomain.MonitoringIsEnabled = value; }
        public long MonitoringSurvivedMemorySize => Core.MonitoringSurvivedMemorySize;
        public static long MonitoringSurvivedProcessMemorySize => CoreDomain.MonitoringSurvivedProcessMemorySize;
        public long MonitoringTotalAllocatedMemorySize => Core.MonitoringTotalAllocatedMemorySize;
        public TimeSpan MonitoringTotalProcessorTime => Core.MonitoringTotalProcessorTime;

        // ---- Domains: one per process on .NET ----

        public static AppDomain CreateDomain(string friendlyName) => throw NoDomains();
        public static AppDomain CreateDomain(string friendlyName, Evidence securityInfo) => throw NoDomains();
        public static AppDomain CreateDomain(string friendlyName, Evidence securityInfo, AppDomainSetup info) => throw NoDomains();
        public static AppDomain CreateDomain(string friendlyName, Evidence securityInfo, string appBasePath, string appRelativeSearchPath, bool shadowCopyFiles) => throw NoDomains();
        public static void Unload(AppDomain domain) => throw NoDomains();
        public static int GetCurrentThreadId() => Environment.CurrentManagedThreadId;
        public bool IsDefaultAppDomain() => true;
        public bool IsFinalizingForUnload() => Core.IsFinalizingForUnload();

        private static PlatformNotSupportedException NoDomains() =>
            new PlatformNotSupportedException("Secondary AppDomains are not supported on this platform.");

        // ---- Dynamic assemblies: AssemblyBuilder.DefineDynamicAssembly on .NET ----

        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access) =>
            AssemblyBuilder.DefineDynamicAssembly(name, Runnable(access));
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, IEnumerable<CustomAttributeBuilder> assemblyAttributes) =>
            AssemblyBuilder.DefineDynamicAssembly(name, Runnable(access), assemblyAttributes);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, string dir) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, Evidence evidence) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, PermissionSet requiredPermissions, PermissionSet optionalPermissions, PermissionSet refusedPermissions) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, string dir, Evidence evidence) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, string dir, PermissionSet requiredPermissions, PermissionSet optionalPermissions, PermissionSet refusedPermissions) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, Evidence evidence, PermissionSet requiredPermissions, PermissionSet optionalPermissions, PermissionSet refusedPermissions) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, string dir, Evidence evidence, PermissionSet requiredPermissions, PermissionSet optionalPermissions, PermissionSet refusedPermissions) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, string dir, Evidence evidence, PermissionSet requiredPermissions, PermissionSet optionalPermissions, PermissionSet refusedPermissions, bool isSynchronized) =>
            DefineDynamicAssembly(name, access);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, string dir, Evidence evidence, PermissionSet requiredPermissions, PermissionSet optionalPermissions, PermissionSet refusedPermissions, bool isSynchronized, IEnumerable<CustomAttributeBuilder> assemblyAttributes) =>
            DefineDynamicAssembly(name, access, assemblyAttributes);
        public AssemblyBuilder DefineDynamicAssembly(AssemblyName name, AssemblyBuilderAccess access, string dir, bool isSynchronized, IEnumerable<CustomAttributeBuilder> assemblyAttributes) =>
            DefineDynamicAssembly(name, access, assemblyAttributes);

        // .NET Framework's Save (2) and RunAndSave (3) wrote the assembly to disk, which a run-only AssemblyBuilder can't:
        // the assembly runs, and AssemblyBuilder.Save isn't there (as for any .NET code). Run (1) and RunAndCollect (9)
        // are .NET's too.
        private static AssemblyBuilderAccess Runnable(AssemblyBuilderAccess access) =>
            ((int)access & 2) != 0 ? AssemblyBuilderAccess.Run : access;

        // ---- Loading and running assemblies; evidence is ignored ----

        public Assembly[] GetAssemblies() => Core.GetAssemblies();
        public Assembly[] ReflectionOnlyGetAssemblies() => Core.ReflectionOnlyGetAssemblies();
        public Assembly Load(AssemblyName assemblyRef) => Core.Load(assemblyRef);
        public Assembly Load(string assemblyString) => Core.Load(assemblyString);
        public Assembly Load(byte[] rawAssembly) => Core.Load(rawAssembly);
        public Assembly Load(byte[] rawAssembly, byte[] rawSymbolStore) => Core.Load(rawAssembly, rawSymbolStore);
        public Assembly Load(byte[] rawAssembly, byte[] rawSymbolStore, Evidence securityEvidence) => Core.Load(rawAssembly, rawSymbolStore);
        public Assembly Load(AssemblyName assemblyRef, Evidence assemblySecurity) => Core.Load(assemblyRef);
        public Assembly Load(string assemblyString, Evidence assemblySecurity) => Core.Load(assemblyString);

        public int ExecuteAssembly(string assemblyFile) => Core.ExecuteAssembly(assemblyFile);
        public int ExecuteAssembly(string assemblyFile, string[] args) => Core.ExecuteAssembly(assemblyFile, args);
        public int ExecuteAssembly(string assemblyFile, string[] args, byte[] hashValue, AssemblyHashAlgorithm hashAlgorithm) => Core.ExecuteAssembly(assemblyFile, args, hashValue, hashAlgorithm);
        public int ExecuteAssembly(string assemblyFile, Evidence assemblySecurity) => Core.ExecuteAssembly(assemblyFile);
        public int ExecuteAssembly(string assemblyFile, Evidence assemblySecurity, string[] args) => Core.ExecuteAssembly(assemblyFile, args);
        public int ExecuteAssembly(string assemblyFile, Evidence assemblySecurity, string[] args, byte[] hashValue, AssemblyHashAlgorithm hashAlgorithm) => Core.ExecuteAssembly(assemblyFile, args, hashValue, hashAlgorithm);
        public int ExecuteAssemblyByName(string assemblyName) => Core.ExecuteAssemblyByName(assemblyName);
        public int ExecuteAssemblyByName(string assemblyName, params string[] args) => Core.ExecuteAssemblyByName(assemblyName, args);
        public int ExecuteAssemblyByName(AssemblyName assemblyName, params string[] args) => Core.ExecuteAssemblyByName(assemblyName, args);
        public int ExecuteAssemblyByName(string assemblyName, Evidence assemblySecurity) => Core.ExecuteAssemblyByName(assemblyName);
        public int ExecuteAssemblyByName(string assemblyName, Evidence assemblySecurity, params string[] args) => Core.ExecuteAssemblyByName(assemblyName, args);
        public int ExecuteAssemblyByName(AssemblyName assemblyName, Evidence assemblySecurity, params string[] args) => Core.ExecuteAssemblyByName(assemblyName, args);

        // ---- Creating instances; evidence is ignored ----

        public ObjectHandle CreateInstance(string assemblyName, string typeName) => Core.CreateInstance(assemblyName, typeName);
        public ObjectHandle CreateInstance(string assemblyName, string typeName, object[] activationAttributes) => Core.CreateInstance(assemblyName, typeName, activationAttributes);
        public ObjectHandle CreateInstance(string assemblyName, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes) =>
            Core.CreateInstance(assemblyName, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);
        public ObjectHandle CreateInstance(string assemblyName, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes, Evidence securityAttributes) =>
            Core.CreateInstance(assemblyName, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);
        public object CreateInstanceAndUnwrap(string assemblyName, string typeName) => Core.CreateInstanceAndUnwrap(assemblyName, typeName);
        public object CreateInstanceAndUnwrap(string assemblyName, string typeName, object[] activationAttributes) => Core.CreateInstanceAndUnwrap(assemblyName, typeName, activationAttributes);
        public object CreateInstanceAndUnwrap(string assemblyName, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes) =>
            Core.CreateInstanceAndUnwrap(assemblyName, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);
        public object CreateInstanceAndUnwrap(string assemblyName, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes, Evidence securityAttributes) =>
            Core.CreateInstanceAndUnwrap(assemblyName, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);
        public ObjectHandle CreateInstanceFrom(string assemblyFile, string typeName) => Core.CreateInstanceFrom(assemblyFile, typeName);
        public ObjectHandle CreateInstanceFrom(string assemblyFile, string typeName, object[] activationAttributes) => Core.CreateInstanceFrom(assemblyFile, typeName, activationAttributes);
        public ObjectHandle CreateInstanceFrom(string assemblyFile, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes) =>
            Core.CreateInstanceFrom(assemblyFile, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);
        public ObjectHandle CreateInstanceFrom(string assemblyFile, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes, Evidence securityAttributes) =>
            Core.CreateInstanceFrom(assemblyFile, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);
        public object CreateInstanceFromAndUnwrap(string assemblyFile, string typeName) => Core.CreateInstanceFromAndUnwrap(assemblyFile, typeName);
        public object CreateInstanceFromAndUnwrap(string assemblyFile, string typeName, object[] activationAttributes) => Core.CreateInstanceFromAndUnwrap(assemblyFile, typeName, activationAttributes);
        public object CreateInstanceFromAndUnwrap(string assemblyFile, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes) =>
            Core.CreateInstanceFromAndUnwrap(assemblyFile, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);
        public object CreateInstanceFromAndUnwrap(string assemblyFile, string typeName, bool ignoreCase, BindingFlags bindingAttr, Binder binder, object[] args, CultureInfo culture, object[] activationAttributes, Evidence securityAttributes) =>
            Core.CreateInstanceFromAndUnwrap(assemblyFile, typeName, ignoreCase, bindingAttr, binder, args, culture, activationAttributes);

        // ---- Data, paths and policy ----

        public object GetData(string name) => Core.GetData(name);
        public void SetData(string name, object data) => Core.SetData(name, data);
        public void SetData(string name, object data, IPermission permission) => Core.SetData(name, data);
        public bool? IsCompatibilitySwitchSet(string value) => Core.IsCompatibilitySwitchSet(value);
        public string ApplyPolicy(string assemblyName) => Core.ApplyPolicy(assemblyName);
        public void SetPrincipalPolicy(PrincipalPolicy policy) => Core.SetPrincipalPolicy(policy);
        public void SetThreadPrincipal(IPrincipal principal) => Core.SetThreadPrincipal(principal);
        public void AppendPrivatePath(string path) => Core.AppendPrivatePath(path);
        public void ClearPrivatePath() => Core.ClearPrivatePath();
        public void ClearShadowCopyPath() => Core.ClearShadowCopyPath();
        public void SetCachePath(string path) => Core.SetCachePath(path);
        public void SetDynamicBase(string path) => Core.SetDynamicBase(path);
        public void SetShadowCopyFiles() => Core.SetShadowCopyFiles();
        public void SetShadowCopyPath(string path) => Core.SetShadowCopyPath(path);

        public override object InitializeLifetimeService() => null;
        public override string ToString() => Core.ToString();
    }
}
