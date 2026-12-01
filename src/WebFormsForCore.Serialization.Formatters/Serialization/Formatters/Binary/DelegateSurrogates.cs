// webForCore: delegates in .NET Framework's wire format (#234).
//
// .NET's delegates throw from GetObjectData ("Serializing delegates is not supported on this platform"), and .NET's
// DelegateSerializationHolder doesn't read what .NET Framework wrote. .NET Framework writes a delegate (an event
// handler field, an EventHandler<T> in session state, WF3's activity handlers) as a System.DelegateSerializationHolder
// (mscorlib) with a "Delegate" chain of System.DelegateSerializationHolder+DelegateEntry records, one per delegate of
// the invocation list from the last to the first, each target as "target<n>" and each method as "method<n>" (a
// MemberInfoSerializationHolder, #156). The surrogates below write exactly that, under mscorlib's names, and the
// reader binds those names to DelegateHolder and DelegateEntry (DelegateSurrogates.BindHolder), which make the delegate
// with Delegate.CreateDelegate, as the holder's GetRealObject does. Reference: microsoft/referencesource
//   mscorlib/system/multicastdelegate.cs (GetObjectData), mscorlib/system/delegateserializationholder.cs
// First written for workflowForCore (xforcore/workflowForCore, src/Shared/DelegateSerialization.cs), whose WF3
// serializes delegates on every While iteration, state transition and persisted instance.

using System.Reflection;
using System.Runtime.Serialization;

#pragma warning disable SYSLIB0050, SYSLIB0051 // FormatterServices, ISerializable: what the BinaryFormatter port is made of

namespace WebFormsForCore.Serialization.Formatters.Binary
{
    internal static class DelegateSurrogates
    {
        internal const string HolderTypeName = "System.DelegateSerializationHolder";
        internal const string EntryTypeName = "System.DelegateSerializationHolder+DelegateEntry";

        private static readonly DelegateSurrogate s_delegate = new DelegateSurrogate();
        private static readonly EntrySurrogate s_entry = new EntrySurrogate();

        // writing: a delegate is written as its holder; it is read as the holder, an IObjectReference, so it has no
        // surrogate for reading. The entries go both ways.
        internal static ISerializationSurrogate? GetSurrogate(Type type, bool writing)
        {
            if (writing && typeof(Delegate).IsAssignableFrom(type) && type != typeof(Delegate) && type != typeof(MulticastDelegate))
            {
                return s_delegate;
            }
            if (type == typeof(DelegateEntry))
            {
                return s_entry;
            }
            return null;
        }

        // The holder's and the entry's names as .NET Framework writes them: the port's classes read them.
        internal static Type? BindHolder(string? assemblyName, string typeName)
        {
            if (typeName != HolderTypeName && typeName != EntryTypeName)
            {
                return null;
            }
            if (assemblyName != null && !ReflectionSurrogates.IsMscorlib(assemblyName))
            {
                return null;
            }
            return typeName == HolderTypeName ? typeof(DelegateHolder) : typeof(DelegateEntry);
        }

        // The mscorlib name of a port class that stands in for one, for a null member declared as it (BinaryObjectInfo).
        internal static string? FrameworkTypeName(Type type) => type == typeof(DelegateEntry) ? EntryTypeName : null;

        // .NET's own DelegateSerializationHolder, what a stream's names resolve to on .NET without BindHolder.
        internal static bool IsRuntimeHolder(Type type) =>
            (type.FullName == HolderTypeName || type.FullName == EntryTypeName) && type.Assembly == typeof(object).Assembly;

        // MulticastDelegate.GetObjectData: the invocation list from the last delegate to the first.
        private sealed class DelegateSurrogate : ISerializationSurrogate
        {
            public void GetObjectData(object obj, SerializationInfo info, StreamingContext context)
            {
                Delegate[] list = ((Delegate)obj).GetInvocationList();
                info.FullTypeName = HolderTypeName;
                info.AssemblyName = FrameworkSurrogates.Mscorlib;
                DelegateEntry? previous = null;
                int index = 0;
                for (int i = list.Length; --i >= 0;)
                {
                    Delegate d = list[i];
                    MethodInfo method = d.Method;
                    if (method.DeclaringType == null)
                    {
                        // As .NET Framework: a dynamic method, or a global one.
                        throw new SerializationException("Serialization of global methods (including implicit serialization via the use of asynchronous delegates) is not supported.");
                    }
                    Type type = d.GetType();
                    Type reflected = method.ReflectedType!;
                    var entry = new DelegateEntry
                    {
                        type = ReflectionSurrogates.FrameworkFullName(type),
                        assembly = ReflectionSurrogates.FrameworkAssemblyName(type),
                        target = d.Target,
                        targetTypeAssembly = ReflectionSurrogates.FrameworkAssemblyName(reflected),
                        targetTypeName = ReflectionSurrogates.FrameworkFullName(reflected),
                        methodName = method.Name,
                    };
                    if (info.MemberCount == 0)
                    {
                        info.AddValue("Delegate", entry, typeof(object));
                    }
                    if (entry.target != null)
                    {
                        string targetName = "target" + index;
                        info.AddValue(targetName, entry.target);
                        entry.target = targetName;
                    }
                    info.AddValue("method" + index, method);
                    if (previous != null)
                    {
                        previous.delegateEntry = entry;
                    }
                    previous = entry;
                    index++;
                }
            }

            public object SetObjectData(object obj, SerializationInfo info, StreamingContext context, ISurrogateSelector? selector) =>
                throw new NotSupportedException();
        }

        // DelegateSerializationHolder+DelegateEntry's fields, in its declaration order.
        private sealed class EntrySurrogate : ISerializationSurrogate
        {
            public void GetObjectData(object obj, SerializationInfo info, StreamingContext context)
            {
                var entry = (DelegateEntry)obj;
                info.FullTypeName = EntryTypeName;
                info.AssemblyName = FrameworkSurrogates.Mscorlib;
                info.AddValue("type", entry.type, typeof(string));
                info.AddValue("assembly", entry.assembly, typeof(string));
                info.AddValue("target", entry.target, typeof(object));
                info.AddValue("targetTypeAssembly", entry.targetTypeAssembly, typeof(string));
                info.AddValue("targetTypeName", entry.targetTypeName, typeof(string));
                info.AddValue("methodName", entry.methodName, typeof(string));
                // Declared as the field is, so that a null one is typed DelegateEntry too (BinaryTypeConverter).
                info.AddValue("delegateEntry", entry.delegateEntry, typeof(DelegateEntry));
            }

            public object SetObjectData(object obj, SerializationInfo info, StreamingContext context, ISurrogateSelector? selector)
            {
                // By member name, as .NET Framework reads the entry's fields.
                var entry = (DelegateEntry)obj;
                foreach (SerializationEntry member in info)
                {
                    switch (member.Name)
                    {
                        case "type": entry.type = (string?)member.Value; break;
                        case "assembly": entry.assembly = (string?)member.Value; break;
                        case "target": entry.target = member.Value; break;
                        case "targetTypeAssembly": entry.targetTypeAssembly = (string?)member.Value; break;
                        case "targetTypeName": entry.targetTypeName = (string?)member.Value; break;
                        case "methodName": entry.methodName = (string?)member.Value; break;
                        case "delegateEntry": entry.delegateEntry = (DelegateEntry?)member.Value; break;
                    }
                }
                return entry;
            }
        }
    }

    // .NET Framework's System.DelegateSerializationHolder+DelegateEntry: the same fields, which the stream names.
    [Serializable]
    internal sealed class DelegateEntry
    {
        internal string? type;
        internal string? assembly;
        internal object? target;
        internal string? targetTypeAssembly;
        internal string? targetTypeName;
        internal string? methodName;
        internal DelegateEntry? delegateEntry;
    }

    // What .NET Framework's System.DelegateSerializationHolder does when it is read: the entries and methods become the
    // delegate (GetRealObject).
    [Serializable]
    internal sealed class DelegateHolder : ISerializable, IObjectReference
    {
        private readonly DelegateEntry? _entries;
        private readonly MethodInfo?[]? _methods;

        private DelegateHolder(SerializationInfo info, StreamingContext context)
        {
            _entries = (DelegateEntry?)info.GetValue("Delegate", typeof(object));
            int count = 0;
            for (DelegateEntry? entry = _entries; entry != null; entry = entry.delegateEntry)
            {
                if (entry.target is string targetName)
                {
                    entry.target = info.GetValue(targetName, typeof(object));
                }
                count++;
            }
            // Streams from before .NET Framework 2.0 have no "method<n>": the method is found by name then.
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (SerializationEntry member in info)
            {
                names.Add(member.Name);
            }
            var methods = new MethodInfo?[count];
            for (int i = 0; i < count; i++)
            {
                if (!names.Contains("method" + i))
                {
                    return;
                }
                methods[i] = (MethodInfo?)info.GetValue("method" + i, typeof(object));
            }
            _methods = methods;
        }

        public void GetObjectData(SerializationInfo info, StreamingContext context) =>
            throw new NotSupportedException("The DelegateSerializationHolder object is designed to transmit delegate information only.");

        public object GetRealObject(StreamingContext context)
        {
            var list = new List<DelegateEntry>();
            for (DelegateEntry? entry = _entries; entry != null; entry = entry.delegateEntry)
            {
                list.Add(entry);
            }
            if (list.Count == 1)
            {
                return GetDelegate(list[0], 0);
            }
            // The entries go from the last delegate of the invocation list to the first.
            var delegates = new Delegate[list.Count];
            for (int i = 0; i < list.Count; i++)
            {
                delegates[list.Count - 1 - i] = GetDelegate(list[i], i);
            }
            return Delegate.Combine(delegates)!;
        }

        private Delegate GetDelegate(DelegateEntry entry, int index)
        {
            try
            {
                if (string.IsNullOrEmpty(entry.methodName))
                {
                    throw new SerializationException("Insufficient state to deserialize the object. Missing field 'MethodName'.");
                }
                if (string.IsNullOrEmpty(entry.assembly))
                {
                    throw new SerializationException("Insufficient state to deserialize the object. Missing field 'DelegateAssembly'.");
                }
                if (string.IsNullOrEmpty(entry.targetTypeName))
                {
                    throw new SerializationException("Insufficient state to deserialize the object. Missing field 'TargetTypeName'.");
                }
                Type type = ResolveType(entry.type!, entry.assembly);
                Type targetType = ResolveType(entry.targetTypeName, entry.targetTypeAssembly);
                MethodInfo? method = _methods?[index];
                if (entry.target != null && !targetType.IsInstanceOfType(entry.target))
                {
                    throw new InvalidCastException();
                }
                if (method != null)
                {
                    return entry.target == null
                        ? Delegate.CreateDelegate(type, method)
                        : Delegate.CreateDelegate(type, entry.target, method);
                }
                return entry.target == null
                    ? Delegate.CreateDelegate(type, targetType, entry.methodName)
                    : Delegate.CreateDelegate(type, entry.target, entry.methodName);
            }
            catch (Exception e) when (e is not SerializationException)
            {
                throw new SerializationException(e.Message, e);
            }
        }

        // As .NET Framework's holder: the type by its assembly-qualified name (.NET's mscorlib facade forwards mscorlib's
        // names, as UnitySerializationHolder relies on).
        private static Type ResolveType(string typeName, string? assemblyName) =>
            Type.GetType(string.IsNullOrEmpty(assemblyName) ? typeName : typeName + ", " + assemblyName, throwOnError: true)!;
    }
}
