#if NETCOREAPP
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading;
using Control = System.Web.UI.Control;
using AttributeCollection = System.ComponentModel.AttributeCollection;

namespace WebFormsForCore
{
	// webForCore: controls' attributes for a control whose attributes name a type .NET can't load (#257).
	// Prebuilt .NET Framework controls name their designers and editors by type: [Designer(typeof(XDesigner))], where
	// XDesigner derives from System.Design's ControlDesigner, and [Editor(typeof(XEditor), typeof(UITypeEditor))].
	// .NET has no System.Design, so building such an attribute throws (TypeLoadException, FileNotFoundException for
	// System.Design 2.0.0.0), and TypeDescriptor.GetAttributes, which the page parser and code generator call on every
	// control type (ControlBuilderAttribute, PartialCachingAttribute, ParseChildrenAttribute, ...), threw for the whole
	// type: the page failed to compile. On .NET Framework those attributes only matter to a designer (Visual Studio).
	// This provider answers as .NET's reflection provider does, and, only when that throws for a type that can't be
	// loaded, builds the type's attributes one by one and leaves out those that can't be built.
	internal sealed class DesignTimeAttributesTypeDescriptionProvider : TypeDescriptionProvider
	{
		static int registered;
		static readonly ConditionalWeakTable<Type, AttributeCollection> attributes = new ConditionalWeakTable<Type, AttributeCollection>();

		DesignTimeAttributesTypeDescriptionProvider(TypeDescriptionProvider parent) : base(parent) { }

		// Once, for System.Web.UI.Control and the types that derive from it.
		internal static void Register()
		{
			if (Interlocked.Exchange(ref registered, 1) != 0) return;
			TypeDescriptor.AddProvider(new DesignTimeAttributesTypeDescriptionProvider(TypeDescriptor.GetProvider(typeof(Control))), typeof(Control));
		}

		public override ICustomTypeDescriptor GetTypeDescriptor(Type objectType, object instance)
		{
			var descriptor = base.GetTypeDescriptor(objectType, instance);
			var type = objectType ?? instance?.GetType();
			return type == null ? descriptor : new Descriptor(descriptor, type);
		}

		sealed class Descriptor : CustomTypeDescriptor
		{
			readonly Type type;

			internal Descriptor(ICustomTypeDescriptor parent, Type type) : base(parent) { this.type = type; }

			public override AttributeCollection GetAttributes()
			{
				try {
					return base.GetAttributes();
				} catch (Exception ex) when (IsTypeNotFound(ex)) {
					return attributes.GetValue(type, Build);
				}
			}
		}

		// .NET's reflection provider: the type's own attributes, then those of its base types and interfaces whose TypeId
		// isn't there yet.
		static AttributeCollection Build(Type type)
		{
			var list = new List<Attribute>();
			var ids = new HashSet<object>();
			void Add(Type t)
			{
				foreach (var attribute in DeclaredAttributes(t)) {
					if (ids.Add(attribute.TypeId)) list.Add(attribute);
				}
			}
			for (var t = type; t != null; t = t.BaseType) Add(t);
			foreach (var i in type.GetInterfaces()) Add(i);
			return new AttributeCollection(list.ToArray());
		}

		static IEnumerable<Attribute> DeclaredAttributes(Type type)
		{
			try {
				return Attribute.GetCustomAttributes(type, typeof(Attribute), false);
			} catch (Exception ex) when (IsTypeNotFound(ex)) {
				var list = new List<Attribute>();
				foreach (var data in type.GetCustomAttributesData()) {
					try {
						list.Add(Create(data));
					} catch (Exception e) when (IsTypeNotFound(e)) {
						// A design-time attribute naming a type .NET doesn't have: left out, as a designer-less host would.
					}
				}
				return list;
			}
		}

		static Attribute Create(CustomAttributeData data)
		{
			var arguments = new object[data.ConstructorArguments.Count];
			for (int i = 0; i < arguments.Length; i++) arguments[i] = Value(data.ConstructorArguments[i]);
			var attribute = (Attribute)data.Constructor.Invoke(arguments);
			foreach (var named in data.NamedArguments) {
				var value = Value(named.TypedValue);
				if (named.IsField) ((FieldInfo)named.MemberInfo).SetValue(attribute, value);
				else ((PropertyInfo)named.MemberInfo).SetValue(attribute, value);
			}
			return attribute;
		}

		static object Value(CustomAttributeTypedArgument argument)
		{
			if (argument.Value is ReadOnlyCollection<CustomAttributeTypedArgument> items) {
				var array = Array.CreateInstance(argument.ArgumentType.GetElementType(), items.Count);
				for (int i = 0; i < items.Count; i++) array.SetValue(Value(items[i]), i);
				return array;
			}
			if (argument.ArgumentType.IsEnum && argument.Value != null) return Enum.ToObject(argument.ArgumentType, argument.Value);
			return argument.Value;
		}

		static bool IsTypeNotFound(Exception ex)
		{
			while (ex is TargetInvocationException && ex.InnerException != null) ex = ex.InnerException;
			return ex is TypeLoadException || ex is FileNotFoundException || ex is FileLoadException;
		}
	}
}
#endif
