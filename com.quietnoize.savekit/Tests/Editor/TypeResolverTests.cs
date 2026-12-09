namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal;
    using System;
    using UnityEngine;

    internal sealed class TypeResolverTests
    {
        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void Resolve_NullOrWhitespace_ReturnsNull(string typeName)
        {
            Assert.IsNull(TypeResolver.Resolve(typeName));
        }

        [Test]
        public void Resolve_BclType_ReturnsExpectedType()
        {
            Assert.AreEqual(typeof(int), TypeResolver.Resolve("System.Int32"));
            Assert.AreEqual(typeof(string), TypeResolver.Resolve("System.String"));
        }

        [Test]
        public void Resolve_UnityEngineType_ReturnsExpectedType()
        {
            Assert.AreEqual(typeof(Vector3), TypeResolver.Resolve("UnityEngine.Vector3"));
            Assert.AreEqual(typeof(GameObject), TypeResolver.Resolve("UnityEngine.GameObject"));
        }

        [Test]
        public void Resolve_SaveKitType_ReturnsExpectedType()
        {
            Assert.AreEqual(typeof(SaveManager), TypeResolver.Resolve("QuietNoize.SaveKit.SaveManager"));
        }

        [Test]
        public void Resolve_AssemblyQualifiedName_ReturnsExpectedType()
        {
            Type resolved = TypeResolver.Resolve(typeof(SaveInfo).AssemblyQualifiedName);

            Assert.AreEqual(typeof(SaveInfo), resolved);
        }

        [Test]
        public void Resolve_ArrayType_ReturnsArrayType()
        {
            Assert.AreEqual(typeof(int[]), TypeResolver.Resolve("System.Int32[]"));
            Assert.AreEqual(typeof(Vector3[]), TypeResolver.Resolve("UnityEngine.Vector3[]"));
        }

        [Test]
        public void Resolve_UnknownType_ReturnsNull()
        {
            Assert.IsNull(TypeResolver.Resolve("NonExistent.Namespace.FakeType"));
        }

        [Test]
        public void Resolve_UnknownArrayElementType_ReturnsNull()
        {
            Assert.IsNull(TypeResolver.Resolve("NonExistent.Namespace.FakeType[]"));
        }

        [Test]
        public void Resolve_RepeatedCalls_ReturnSameCachedType()
        {
            Type first = TypeResolver.Resolve("UnityEngine.Quaternion");
            Type second = TypeResolver.Resolve("UnityEngine.Quaternion");

            Assert.IsNotNull(first);
            Assert.AreSame(first, second);
        }
    }
}
