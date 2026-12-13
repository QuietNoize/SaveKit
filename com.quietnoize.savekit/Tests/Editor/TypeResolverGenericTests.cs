namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal;
    using System;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using UnityEngine;

    [Serializable]
    internal sealed class ResolverBox<T>
    {
        public T Value;
    }

    [Serializable]
    internal sealed class ResolverPair<TKey, TValue>
    {
        public TKey Key;
        public TValue Value;
    }

    internal sealed class ResolverOuter<T>
    {
        internal sealed class Inner { }

        internal sealed class InnerGeneric<TInner> { }
    }

    internal sealed class TypeResolverGenericTests
    {
        [TestCase(typeof(ResolverBox<int>))]
        [TestCase(typeof(ResolverBox<string>))]
        [TestCase(typeof(ResolverBox<Vector3>))]
        [TestCase(typeof(ResolverPair<int, string>))]
        [TestCase(typeof(ResolverBox<ResolverPair<int, string>>))]
        [TestCase(typeof(ResolverBox<List<int>>))]
        [TestCase(typeof(ResolverBox<int[]>))]
        [TestCase(typeof(ResolverBox<int>[]))]
        [TestCase(typeof(ResolverOuter<int>.Inner))]
        [TestCase(typeof(ResolverOuter<string>.InnerGeneric<int>))]
        [TestCase(typeof(Dictionary<string, List<int>>))]
        [TestCase(typeof(int?))]
        [TestCase(typeof(Vector3?))]
        public void Resolve_FullName_ReturnsSameType(Type type)
        {
            Assert.AreEqual(type, TypeResolver.Resolve(type.FullName));
        }

        [TestCase(typeof(ResolverBox<int>))]
        [TestCase(typeof(ResolverBox<Vector3>))]
        [TestCase(typeof(ResolverPair<int, string>))]
        [TestCase(typeof(ResolverBox<ResolverPair<int, string>>))]
        [TestCase(typeof(ResolverBox<List<int>>))]
        [TestCase(typeof(ResolverBox<int[]>))]
        [TestCase(typeof(ResolverBox<int>[]))]
        [TestCase(typeof(ResolverOuter<int>.Inner))]
        [TestCase(typeof(ResolverOuter<string>.InnerGeneric<int>))]
        [TestCase(typeof(Dictionary<string, List<int>>))]
        [TestCase(typeof(int?))]
        [TestCase(typeof(Vector3?))]
        public void Resolve_PortableName_ReturnsSameType(Type type)
        {
            string portable = TypeResolver.GetPortableName(type);

            Assert.AreEqual(type, TypeResolver.Resolve(portable));
        }

        [TestCase(typeof(ResolverBox<int>))]
        [TestCase(typeof(ResolverPair<string, ResolverBox<float>>))]
        [TestCase(typeof(ResolverOuter<int>.Inner))]
        public void Resolve_ToStringName_ReturnsSameType(Type type)
        {
            // Type.ToString() prints generic arguments as Box`1[System.Int32].
            Assert.AreEqual(type, TypeResolver.Resolve(type.ToString()));
        }

        [Test]
        public void GetPortableName_ContainsNoAssemblyInformation()
        {
            string portable = TypeResolver.GetPortableName(
                typeof(ResolverBox<ResolverPair<int, string>>));

            StringAssert.DoesNotContain("Version=", portable);
            StringAssert.DoesNotContain("PublicKeyToken", portable);
            StringAssert.Contains("ResolverBox`1[[", portable);
        }

        [Test]
        public void GetPortableName_NonGenericType_IsFullName()
        {
            Assert.AreEqual("System.Int32", TypeResolver.GetPortableName(typeof(int)));
            Assert.AreEqual("System.Int32[]", TypeResolver.GetPortableName(typeof(int[])));
        }

        [Test]
        public void Resolve_GenericArgumentWithDifferentAssemblyVersion_StillResolves()
        {
            string name = typeof(ResolverBox<int>).FullName;
            string changed = Regex.Replace(name, @"Version=[\d.]+", "Version=9.9.9.9");

            Assert.AreNotEqual(name, changed, "Test premise: FullName must carry a version.");
            Assert.AreEqual(typeof(ResolverBox<int>), TypeResolver.Resolve(changed));
        }

        [Test]
        public void Resolve_GenericArgumentWithDifferentCoreLibraryName_StillResolves()
        {
            string name = typeof(ResolverBox<int>).FullName;
            string changed = Regex.Replace(
                name,
                @"(System\.Int32), [^\]]+",
                "$1, SomeOtherCoreLib, Version=1.0.0.0");

            Assert.AreNotEqual(name, changed, "Test premise: FullName must carry an assembly.");
            Assert.AreEqual(typeof(ResolverBox<int>), TypeResolver.Resolve(changed));
        }

        [Test]
        public void Resolve_GenericArgumentCountMismatch_ReturnsNull()
        {
            string name = typeof(ResolverBox<int>).FullName.Split('[')[0];

            Assert.IsNull(TypeResolver.Resolve(name + "[[System.Int32],[System.Int32]]"));
        }

        [Test]
        public void Resolve_GenericWithUnknownArgument_ReturnsNull()
        {
            string name = typeof(ResolverBox<int>).FullName.Split('[')[0];

            Assert.IsNull(TypeResolver.Resolve(name + "[[NonExistent.Namespace.FakeType]]"));
        }

        [Test]
        public void Resolve_UnknownGenericDefinition_ReturnsNull()
        {
            Assert.IsNull(TypeResolver.Resolve("NonExistent.Namespace.Fake`1[[System.Int32]]"));
        }

        [TestCase("Ns.Box`1[[System.Int32]")]
        [TestCase("Ns.Box`1[[System.Int32]]]")]
        [TestCase("Ns.Box`1[[]]")]
        [TestCase("Ns.Box`1[")]
        [TestCase("Ns.Box`1[[System.Int32],]")]
        public void Resolve_MalformedGenericName_ReturnsNullWithoutThrowing(string name)
        {
            Assert.DoesNotThrow(() => Assert.IsNull(TypeResolver.Resolve(name)));
        }

        [Test]
        public void Resolve_OpenGenericDefinitionWithoutArguments_ReturnsDefinition()
        {
            Type resolved = TypeResolver.Resolve(typeof(ResolverBox<>).FullName);

            Assert.AreEqual(typeof(ResolverBox<>), resolved);
        }

        [Test]
        public void Resolve_UnknownTypeRequestedTwice_StaysNull()
        {
            Assert.IsNull(TypeResolver.Resolve("NonExistent.Namespace.Repeated"));
            Assert.IsNull(TypeResolver.Resolve("NonExistent.Namespace.Repeated"));
        }

        [Test]
        public void Resolve_GenericRepeatedCalls_ReturnSameCachedType()
        {
            string name = typeof(ResolverBox<int>).FullName;

            Assert.AreSame(TypeResolver.Resolve(name), TypeResolver.Resolve(name));
        }
    }
}
