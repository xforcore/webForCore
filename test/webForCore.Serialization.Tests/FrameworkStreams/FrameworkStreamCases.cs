// webForCore: the object graphs of the .NET Framework wire-format fixtures (#156), compiled into Serialization.Tests
// (.NET 10, the BinaryFormatter port) and into tools/serialization/FrameworkStreams (.NET Framework 4.8, Microsoft's
// BinaryFormatter), which writes FrameworkStreams/<name>.bin. Each graph is made the same way on both runtimes, so
// what one runtime reads is compared with the graph that runtime makes. Only .NET Framework types are used: a type of
// this assembly would have another assembly name on each side.
#nullable disable
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Web;

namespace WebForCore.Serialization.Tests
{
    public sealed class FrameworkStreamCase
    {
        public FrameworkStreamCase(string name, Func<object> create, bool portWrites = true, Type readThrows = null)
        {
            Name = name;
            Create = create;
            PortWrites = portWrites;
            ReadThrows = readThrows;
        }

        // FrameworkStreams/<Name>.bin.
        public string Name { get; }

        public Func<object> Create { get; }

        // False for what .NET can't have (System.Empty): only read.
        public bool PortWrites { get; }

        // The exception reading the stream throws, on .NET Framework and so on the port.
        public Type ReadThrows { get; }

        public override string ToString() => Name;
    }

    public static class FrameworkStreamCases
    {
        private static Type ListT() => typeof(List<>).GetGenericArguments()[0];

        private static MethodInfo ArrayIndexOf2() =>
            typeof(Array).GetMethods().Single(m => m.Name == "IndexOf" && m.IsGenericMethodDefinition && m.GetParameters().Length == 2);

        public static readonly FrameworkStreamCase[] All =
        {
            // UnitySerializationHolder, RuntimeTypeUnity (4)
            new FrameworkStreamCase("type-string", () => typeof(string)),
            new FrameworkStreamCase("type-void", () => typeof(void)),
            new FrameworkStreamCase("type-array", () => typeof(int[])),
            new FrameworkStreamCase("type-array-2d", () => typeof(int[,])),
            new FrameworkStreamCase("type-jagged", () => typeof(string[][])),
            new FrameworkStreamCase("type-pointer", () => typeof(int).MakePointerType()),
            new FrameworkStreamCase("type-byref", () => typeof(int).MakeByRefType()),
            new FrameworkStreamCase("type-nested", () => typeof(Environment.SpecialFolder)),
            new FrameworkStreamCase("type-nullable", () => typeof(int?)),
            new FrameworkStreamCase("type-generic", () => typeof(Dictionary<string, List<int>>)),
            new FrameworkStreamCase("type-generic-definition", () => typeof(Dictionary<,>)),
            new FrameworkStreamCase("type-generic-nested", () => typeof(Dictionary<string, int>.KeyCollection)),
            new FrameworkStreamCase("type-system", () => typeof(NameValueCollection)),
            new FrameworkStreamCase("type-system-web", () => typeof(HttpCookie)),
            new FrameworkStreamCase("type-generic-system-web", () => typeof(List<HttpCookie>[])),
            // GenericParameterTypeUnity (7) and PartialInstantiationTypeUnity (8)
            new FrameworkStreamCase("type-generic-parameter", () => ListT()),
            new FrameworkStreamCase("type-generic-parameter-array", () => ListT().MakeArrayType()),
            new FrameworkStreamCase("type-method-generic-parameter", () => typeof(Array).GetMethod("Empty").GetGenericArguments()[0]),
            new FrameworkStreamCase("type-partial", () => typeof(Dictionary<,>).MakeGenericType(typeof(string), ListT())),
            new FrameworkStreamCase("type-generic-definition-array", () => typeof(List<>).MakeArrayType()),
            // One object, referenced twice, and the issue's shape: types among other values.
            new FrameworkStreamCase("type-graph", () => new object[] { typeof(string), "text", typeof(string), 42, typeof(Uri), null }),

            // MemberInfoSerializationHolder
            new FrameworkStreamCase("method", () => typeof(object).GetMethod("ToString")),
            new FrameworkStreamCase("method-overload", () => typeof(string).GetMethod("Concat", new[] { typeof(string), typeof(string) })),
            new FrameworkStreamCase("method-static-overload", () => typeof(Math).GetMethod("Abs", new[] { typeof(decimal) })),
            new FrameworkStreamCase("method-byref", () => typeof(int).GetMethod("TryParse", new[] { typeof(string), typeof(int).MakeByRefType() })),
            new FrameworkStreamCase("method-params", () => typeof(string).GetMethod("Format", new[] { typeof(IFormatProvider), typeof(string), typeof(object[]) })),
            new FrameworkStreamCase("method-generic-definition", () => typeof(Array).GetMethod("AsReadOnly")),
            new FrameworkStreamCase("method-generic-instance", () => typeof(Array).GetMethod("AsReadOnly").MakeGenericMethod(typeof(int))),
            new FrameworkStreamCase("method-generic-overload", () => ArrayIndexOf2()),
            // An instance of an overloaded generic method: .NET Framework's MemberInfoSerializationHolder calls MakeGenericMethod
            // before the type arguments are read, and throws.
            new FrameworkStreamCase("method-generic-overload-instance", () => ArrayIndexOf2().MakeGenericMethod(typeof(string)), readThrows: typeof(ArgumentNullException)),
            new FrameworkStreamCase("method-on-generic-type", () => typeof(Dictionary<string, int>).GetMethod("TryGetValue")),
            new FrameworkStreamCase("method-reflected-type", () => typeof(ArgumentNullException).GetMethod("GetType")),
            new FrameworkStreamCase("method-system-web", () => typeof(HttpCookie).GetMethod("ToString")),
            new FrameworkStreamCase("method-nonpublic", () => typeof(Version).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)),
            new FrameworkStreamCase("constructor", () => typeof(string).GetConstructor(new[] { typeof(char), typeof(int) })),
            new FrameworkStreamCase("constructor-generic-type", () => typeof(List<int>).GetConstructor(new[] { typeof(int) })),
            new FrameworkStreamCase("field", () => typeof(string).GetField("Empty")),
            new FrameworkStreamCase("field-const", () => typeof(int).GetField("MaxValue")),
            new FrameworkStreamCase("field-enum", () => typeof(DayOfWeek).GetField("Friday")),
            new FrameworkStreamCase("property", () => typeof(string).GetProperty("Length")),
            new FrameworkStreamCase("property-indexer", () => typeof(List<int>).GetProperty("Item")),
            new FrameworkStreamCase("property-system-web", () => typeof(HttpCookie).GetProperty("Value")),
            new FrameworkStreamCase("property-overload", () => typeof(NameValueCollection).GetProperty("Item", new[] { typeof(int) })),
            new FrameworkStreamCase("event", () => typeof(AppDomain).GetEvent("AssemblyLoad")),

            // The other unity types
            new FrameworkStreamCase("dbnull", () => DBNull.Value),
            new FrameworkStreamCase("missing", () => Missing.Value),
            new FrameworkStreamCase("assembly-mscorlib", () => typeof(object).Assembly),
            new FrameworkStreamCase("assembly-system-web", () => typeof(HttpCookie).Assembly),
            new FrameworkStreamCase("module-mscorlib", () => typeof(object).Module),
            new FrameworkStreamCase("module-system-web", () => typeof(HttpCookie).Module),
#if NETFRAMEWORK
            new FrameworkStreamCase("empty", () => EmptyUnity.Instance, portWrites: false),
#else
            new FrameworkStreamCase("empty", () => throw new NotSupportedException(".NET has no System.Empty"), portWrites: false),
#endif

            // CompareInfo (#57): what a CaseInsensitiveComparer carries (a default NameValueCollection's comparer).
            new FrameworkStreamCase("compareinfo", () => new object[] { CultureInfo.GetCultureInfo("de-DE").CompareInfo, CultureInfo.InvariantCulture.CompareInfo }),
            new FrameworkStreamCase("caseinsensitivecomparer", () => new object[] { new System.Collections.CaseInsensitiveComparer(CultureInfo.GetCultureInfo("tr-TR")), System.Collections.CaseInsensitiveComparer.DefaultInvariant }),

            // DelegateSerializationHolder (#234): a static method, an instance method with its target, a multicast
            // delegate (entries from the last to the first) and a generic delegate type, whose generic argument is named
            // with its assembly. Methods of .NET Framework types only, as everywhere in this file.
            new FrameworkStreamCase("delegate-static", () => new object[] { (Func<string, string, string>)string.Concat }),
            new FrameworkStreamCase("delegate-instance", () => new object[] { (Func<string, bool>)"Ada".StartsWith }),
            new FrameworkStreamCase("delegate-multicast", () => new object[] { (Func<object, object, bool>)Delegate.Combine((Func<object, object, bool>)object.Equals, (Func<object, object, bool>)object.ReferenceEquals) }),
            new FrameworkStreamCase("delegate-generic", () => new object[] { (Comparison<string>)string.CompareOrdinal }),
        };

        // What a runtime read is the graph it makes: the same reflection object (or DBNull, Missing, an equal CompareInfo, a
        // CaseInsensitiveComparer of the same culture), or an array of them.
        public static bool Matches(object expected, object actual)
        {
            if (expected is object[] expectedArray)
            {
                if (!(actual is object[] actualArray) || actualArray.Length != expectedArray.Length)
                {
                    return false;
                }
                for (int i = 0; i < expectedArray.Length; i++)
                {
                    if (!(expectedArray[i] == null ? actualArray[i] == null : actualArray[i] != null && Matches(expectedArray[i], actualArray[i])))
                    {
                        return false;
                    }
                }
                return true;
            }
            if (expected is System.Collections.CaseInsensitiveComparer expectedComparer)
            {
                // Turkish upper-cases i to a dotted capital I; the invariant culture to I.
                return actual is System.Collections.CaseInsensitiveComparer actualComparer
                    && Math.Sign(expectedComparer.Compare("i", "I")) == Math.Sign(actualComparer.Compare("i", "I"));
            }
            if (expected is Delegate expectedDelegate)
            {
                // The same methods in the same order, on equal targets (a read delegate's target is a copy).
                if (!(actual is Delegate actualDelegate) || actual.GetType() != expected.GetType())
                {
                    return false;
                }
                Delegate[] expectedList = expectedDelegate.GetInvocationList(), actualList = actualDelegate.GetInvocationList();
                return expectedList.Length == actualList.Length && expectedList.Zip(actualList, (e, a) =>
                    e.Method.Equals(a.Method) && Equals(e.Target, a.Target)).All(same => same);
            }
            return Equals(expected, actual);
        }
    }

#if NETFRAMEWORK
    // What System.Empty.GetObjectData writes (UnitySerializationHolder.GetUnitySerializationInfo(info, EmptyUnity, null,
    // null)): System.Empty is internal to mscorlib, and only COM interop's VT_EMPTY variant makes one.
    [Serializable]
    public sealed class EmptyUnity : System.Runtime.Serialization.ISerializable
    {
        public static readonly EmptyUnity Instance = new EmptyUnity();

        public void GetObjectData(System.Runtime.Serialization.SerializationInfo info, System.Runtime.Serialization.StreamingContext context)
        {
            info.FullTypeName = "System.UnitySerializationHolder";
            info.AssemblyName = typeof(object).Assembly.FullName;
            info.AddValue("Data", null, typeof(string));
            info.AddValue("UnityType", 1);
            info.AddValue("AssemblyName", string.Empty);
        }
    }
#endif
}
