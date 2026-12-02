// webForCore's own code: webForCore.Compat's mscorlib facade (src/WebFormsForCore.Compat.Facade).
//
// Adds to the facade project's compiled mscorlib.dll (which has its identity, file version and public signing from
// Roslyn, and no types) the type forwards of .NET's own mscorlib facade: every exported type, nested ones under their
// parent, to the same assembly, except System.AppDomain and System.AppDomainSetup, which go to WebFormsForCore.Compat
// (its identity read from the built assembly). Forwards already there are replaced, so it can run again on its own
// output. It writes webForCore's own build output; it changes no other assembly.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Mono.Cecil;

namespace WebFormsForCore.Build
{
	public static class MscorlibFacade
	{
		public static readonly string[] Redirected = { "System.AppDomain", "System.AppDomainSetup" };

		// facade: the compiled mscorlib.dll (rewritten in place); netMscorlib: .NET's mscorlib.dll; compat: the built
		// WebFormsForCore.Compat.dll.
		public static int Run(string facade, string netMscorlib, string compat)
		{
			var compatName = AssemblyDefinition.ReadAssembly(compat).Name;
			var source = ModuleDefinition.ReadModule(netMscorlib);
			var assembly = AssemblyDefinition.ReadAssembly(new MemoryStream(File.ReadAllBytes(facade)));
			var module = assembly.MainModule;

			module.ExportedTypes.Clear();
			var compatReference = Reference(module, new AssemblyNameReference(compatName.Name, compatName.Version) { PublicKeyToken = compatName.PublicKeyToken });
			var copies = new Dictionary<ExportedType, ExportedType>();
			int redirected = 0;
			foreach (var type in source.ExportedTypes)
			{
				ExportedType copy;
				if (type.DeclaringType != null)
				{
					var parent = copies[type.DeclaringType];
					copy = new ExportedType(type.Namespace, type.Name, module, parent.Scope) { Attributes = type.Attributes, DeclaringType = parent };
				}
				else
				{
					bool ours = Redirected.Contains(type.FullName);
					if (ours) redirected++;
					var scope = ours ? compatReference : Reference(module, (AssemblyNameReference)type.Scope);
					copy = new ExportedType(type.Namespace, type.Name, module, scope) { Attributes = type.Attributes };
				}
				copies[type] = copy;
				module.ExportedTypes.Add(copy);
			}
			if (redirected != Redirected.Length)
			{
				Console.Error.WriteLine($"mscorlibfacade: {netMscorlib} doesn't forward {string.Join(" and ", Redirected)}.");
				return 1;
			}
			assembly.Write(facade);
			Console.WriteLine($"mscorlibfacade: {module.ExportedTypes.Count} type forwards ({redirected} to {compatName.Name}) from {netMscorlib}");
			return 0;
		}

		// The module's reference to that assembly, added once.
		static AssemblyNameReference Reference(ModuleDefinition module, AssemblyNameReference name)
		{
			var existing = module.AssemblyReferences.FirstOrDefault(r => r.Name == name.Name);
			if (existing != null) return existing;
			var reference = new AssemblyNameReference(name.Name, name.Version) { PublicKeyToken = name.PublicKeyToken, Culture = name.Culture };
			module.AssemblyReferences.Add(reference);
			return reference;
		}
	}
}
