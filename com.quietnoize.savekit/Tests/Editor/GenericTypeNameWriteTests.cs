namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using QuietNoize.SaveKit.Serialization;
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Type names written into saves and into the Inspector data must not carry assembly
    /// information, otherwise they break when an assembly is renamed or versioned differently.
    /// </summary>
    internal sealed class GenericTypeNameWriteTests
    {
        [Serializable]
        private sealed class Holder
        {
            public SerializedValue Value;
        }

        private const string ListOfInt = "System.Collections.Generic.List`1[[System.Int32]]";
        private const string DictStringInt = "System.Collections.Generic.Dictionary`2[[System.String],[System.Int32]]";

        [Test]
        public void SerializedValue_GenericObject_WritesPortableTypeName()
        {
            SerializedValue value = SerializedValue.FromObject(new ResolverBox<int> { Value = 3 });

            Assert.AreEqual(
                TypeResolver.GetPortableName(typeof(ResolverBox<int>)),
                value.TypeName);
            StringAssert.DoesNotContain("Version=", value.TypeName);
        }

        [Test]
        public void SerializedValue_GenericObject_SurvivesJsonRoundTrip()
        {
            SerializedValue value = SerializedValue.FromObject(new ResolverBox<int> { Value = 3 });

            string json = JsonSaveSerializer.ToJson(new Holder { Value = value }, false);
            object restored = JsonSaveSerializer.FromJson<Holder>(json).Value.ToObject();

            Assert.IsInstanceOf<ResolverBox<int>>(restored);
            Assert.AreEqual(3, ((ResolverBox<int>)restored).Value);
        }

        [Test]
        public void SerializedValue_SavedWithFullName_StillLoads()
        {
            // Saves written before portable names were introduced carry assembly information.
            SerializedValue value = SerializedValue.FromObject(new ResolverBox<int> { Value = 3 });
            string json = JsonSaveSerializer.ToJson(new Holder { Value = value }, false)
                .Replace(
                    TypeResolver.GetPortableName(typeof(ResolverBox<int>)),
                    typeof(ResolverBox<int>).FullName.Replace("\"", "\\\""));

            object restored = JsonSaveSerializer.FromJson<Holder>(json).Value.ToObject();

            Assert.IsInstanceOf<ResolverBox<int>>(restored);
        }

        [Test]
        public void CollectionSnapshot_WritesPortableCollectionType()
        {
            var snapshot = new CollectionSnapshot("Numbers", new List<int> { 1, 2 });

            string json = JsonSaveSerializer.ToJson(snapshot, false);

            StringAssert.Contains(ListOfInt, json);
            StringAssert.DoesNotContain("Version=", json);
        }

        [Test]
        public void CollectionSnapshot_PortableCollectionType_SurvivesJsonRoundTrip()
        {
            var snapshot = new CollectionSnapshot("Numbers", new List<int> { 1, 2 });

            string json = JsonSaveSerializer.ToJson(snapshot, false);
            object restored = JsonSaveSerializer.FromJson<CollectionSnapshot>(json).Value;

            Assert.IsInstanceOf<List<int>>(restored);
            CollectionAssert.AreEqual(new[] { 1, 2 }, (List<int>)restored);
        }

        [Test]
        public void DictionarySnapshot_WritesPortableDictionaryType()
        {
            var snapshot = new DictionarySnapshot("Stats", new Dictionary<string, int> { ["a"] = 1 });

            string json = JsonSaveSerializer.ToJson(snapshot, false);

            StringAssert.Contains(DictStringInt, json);
            StringAssert.DoesNotContain("Version=", json);
        }

        [Test]
        public void DictionarySnapshot_PortableDictionaryType_SurvivesJsonRoundTrip()
        {
            var snapshot = new DictionarySnapshot("Stats", new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 });

            string json = JsonSaveSerializer.ToJson(snapshot, false);
            object restored = JsonSaveSerializer.FromJson<DictionarySnapshot>(json).Value;

            Assert.IsInstanceOf<Dictionary<string, int>>(restored);
            Assert.AreEqual(2, ((Dictionary<string, int>)restored).Count);
            Assert.AreEqual(1, ((Dictionary<string, int>)restored)["a"]);
        }

        [Test]
        public void MemberSerializer_GenericMember_WritesPortableTypeName()
        {
            var member = new MemberSerializer("Box", typeof(ResolverBox<int>));

            string json = JsonSaveSerializer.ToJson(member, false);

            StringAssert.Contains(TypeResolver.GetPortableName(typeof(ResolverBox<int>)), json);
            StringAssert.DoesNotContain("Version=", json);
            Assert.AreEqual(typeof(ResolverBox<int>), member.MemberType);
        }

        [Test]
        public void MemberSerializerDefinition_GenericMember_WritesPortableTypeName()
        {
            var member = new MemberSerializerDefinition("Items", typeof(List<int>));

            string json = JsonSaveSerializer.ToJson(member, false);

            StringAssert.Contains(ListOfInt, json);
            StringAssert.DoesNotContain("Version=", json);
            Assert.AreEqual(typeof(List<int>), member.MemberType);
        }

        [Test]
        public void NonGenericTypes_KeepTheirFullName()
        {
            // Plain types must be written exactly as before so nothing changes for them.
            Assert.AreEqual(typeof(int).FullName, SerializedValue.FromObject(5).TypeName);
            Assert.AreEqual(
                typeof(ResolverOuter<int>.Inner).FullName.Split('[')[0],
                TypeResolver.GetPortableName(typeof(ResolverOuter<int>.Inner)).Split('[')[0]);
        }
    }
}
