namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.TestTools.Utils;

    internal sealed class SerializedDictionaryTests
    {
        [Serializable]
        private sealed class Holder
        {
            public SerializedDictionary Dictionary;
        }

        // Serialize -> JSON -> deserialize, using the concrete runtime type like DictionarySnapshot does.
        private static object RoundTrip(object source)
        {
            var dictionary = new SerializedDictionary((IEnumerable)source);

            string json = JsonSaveSerializer.ToJson(new Holder { Dictionary = dictionary }, false);
            SerializedDictionary restored = JsonSaveSerializer.FromJson<Holder>(json).Dictionary;

            return restored.ToDictionary(source.GetType().FullName);
        }

        // ---- Standard dictionaries -------------------------------------------------

        [Test]
        public void StringIntDictionary_KeepsEntries()
        {
            var source = new Dictionary<string, int>
            {
                ["gold"] = 100,
                ["keys"] = 3,
                ["level"] = 5
            };

            object restored = RoundTrip(source);

            Assert.IsInstanceOf<Dictionary<string, int>>(restored);
            var result = (Dictionary<string, int>)restored;
            Assert.AreEqual(3, result.Count);
            Assert.AreEqual(100, result["gold"]);
            Assert.AreEqual(3, result["keys"]);
            Assert.AreEqual(5, result["level"]);
        }

        [Test]
        public void IntStringDictionary_KeepsEntries()
        {
            var source = new Dictionary<int, string>
            {
                [1] = "one",
                [2] = null,
                [42] = "привет"
            };

            object restored = RoundTrip(source);

            Assert.IsInstanceOf<Dictionary<int, string>>(restored);
            var result = (Dictionary<int, string>)restored;
            Assert.AreEqual(3, result.Count);
            Assert.AreEqual("one", result[1]);
            Assert.IsNull(result[2]);
            Assert.AreEqual("привет", result[42]);
        }

        [Test]
        public void EmptyDictionary_StaysEmpty()
        {
            object restored = RoundTrip(new Dictionary<string, int>());

            Assert.IsInstanceOf<Dictionary<string, int>>(restored);
            Assert.IsEmpty((Dictionary<string, int>)restored);
        }

        [Test]
        public void Dictionary_OfEnumToVector3_SurvivesRoundTrip()
        {
            var source = new Dictionary<TestMood, Vector3>
            {
                [TestMood.Calm] = Vector3.up,
                [TestMood.Angry] = new Vector3(1f, 2f, 3f)
            };

            var restored = (Dictionary<TestMood, Vector3>)RoundTrip(source);

            Assert.AreEqual(2, restored.Count);
            Assert.That(restored[TestMood.Calm], Is.EqualTo(Vector3.up).Using(new Vector3EqualityComparer(0.0001f)));
            Assert.That(restored[TestMood.Angry], Is.EqualTo(source[TestMood.Angry]).Using(new Vector3EqualityComparer(0.0001f)));
        }

        [Test]
        public void Dictionary_OfNestedStructs_SurvivesRoundTrip()
        {
            var source = new Dictionary<string, TestInventory>
            {
                ["p1"] = new TestInventory { Gold = 1, Tags = new[] { "x" } },
                ["p2"] = new TestInventory { Gold = 2, Tags = new[] { "y", "z" } }
            };

            var restored = (Dictionary<string, TestInventory>)RoundTrip(source);

            Assert.AreEqual(2, restored.Count);
            Assert.AreEqual(2, restored["p2"].Gold);
            CollectionAssert.AreEqual(new[] { "y", "z" }, restored["p2"].Tags);
        }

        [Test]
        public void Dictionary_OfNullableInts_KeepsNulls()
        {
            var source = new Dictionary<string, int?>
            {
                ["a"] = 1,
                ["b"] = null,
                ["c"] = 3
            };

            var restored = (Dictionary<string, int?>)RoundTrip(source);

            Assert.AreEqual(3, restored.Count);
            Assert.AreEqual(1, restored["a"]);
            Assert.IsNull(restored["b"]);
            Assert.AreEqual(3, restored["c"]);
        }

        // ---- Other dictionary types ------------------------------------------------

        [Test]
        public void SortedDictionary_KeepsSortedEntries()
        {
            var source = new SortedDictionary<int, string>
            {
                [3] = "three",
                [1] = "one",
                [2] = "two"
            };

            object restored = RoundTrip(source);

            Assert.IsInstanceOf<SortedDictionary<int, string>>(restored);
            var result = (SortedDictionary<int, string>)restored;
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, result.Keys);
            Assert.AreEqual("two", result[2]);
        }

        [Test]
        public void Hashtable_KeepsEntries()
        {
            var source = new Hashtable
            {
                ["a"] = 1,
                [2] = "two"
            };

            object restored = RoundTrip(source);

            Assert.IsInstanceOf<Hashtable>(restored);
            var result = (Hashtable)restored;
            Assert.AreEqual(2, result.Count);
            Assert.AreEqual(1, result["a"]);
            Assert.AreEqual("two", result[2]);
        }

        [Test]
        public void InterfaceTypeName_IDictionaryGeneric_IsRestoredAsDictionary()
        {
            var dict = new SerializedDictionary(new Dictionary<string, int> { ["a"] = 1 });

            object restored = dict.ToDictionary(typeof(IDictionary<string, int>).FullName);

            Assert.IsInstanceOf<Dictionary<string, int>>(restored);
            Assert.AreEqual(1, ((Dictionary<string, int>)restored)["a"]);
        }

        [Test]
        public void InterfaceTypeName_IReadOnlyDictionary_IsRestoredAsDictionary()
        {
            var dict = new SerializedDictionary(new Dictionary<string, int> { ["a"] = 1 });

            object restored = dict.ToDictionary(typeof(IReadOnlyDictionary<string, int>).FullName);

            Assert.IsInstanceOf<Dictionary<string, int>>(restored);
            Assert.AreEqual(1, ((Dictionary<string, int>)restored)["a"]);
        }

        [Test]
        public void InterfaceTypeName_NonGenericIDictionary_IsRestoredAsHashtable()
        {
            var dict = new SerializedDictionary(new Hashtable { ["a"] = 1 });

            object restored = dict.ToDictionary(typeof(IDictionary).FullName);

            Assert.IsInstanceOf<Hashtable>(restored);
            Assert.AreEqual(1, ((Hashtable)restored)["a"]);
        }

        // ---- Things that must fail loudly ------------------------------------------

        [Test]
        public void NonDictionaryType_IsNotSupported()
        {
            var dict = new SerializedDictionary(new Dictionary<string, int>());

            Assert.Throws<NotSupportedException>(() =>
                dict.ToDictionary(typeof(List<int>).FullName));
        }

        [Test]
        public void UnknownDictionaryType_ThrowsTypeLoadException()
        {
            var dict = new SerializedDictionary(new Dictionary<string, int>());

            Assert.Throws<TypeLoadException>(() =>
                dict.ToDictionary("Missing.Namespace.GoneDictionary, MissingAssembly"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void EmptyDictionaryTypeName_Throws(string typeName)
        {
            var dict = new SerializedDictionary(new Dictionary<string, int>());

            Assert.Throws<ArgumentException>(() => dict.ToDictionary(typeName));
        }

        [Test]
        public void NullDictionary_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new SerializedDictionary(null));
        }

        [Test]
        public void NonDictionaryInConstructor_Throws()
        {
            Assert.Throws<ArgumentException>(() => new SerializedDictionary(new[] { 1, 2, 3 }));
        }

        [Test]
        public void NullValue_ForNonNullableValueType_Throws()
        {
            var dict = new SerializedDictionary(new Hashtable { ["a"] = null });

            Assert.Throws<InvalidOperationException>(() =>
                dict.ToDictionary(typeof(Dictionary<string, int>).FullName));
        }

        [Test]
        public void KeyOfWrongType_Throws()
        {
            var dict = new SerializedDictionary(new Dictionary<string, int> { ["x"] = 1 });

            Assert.Throws<InvalidCastException>(() =>
                dict.ToDictionary(typeof(Dictionary<int, int>).FullName));
        }

        [Test]
        public void ValueOfWrongType_Throws()
        {
            var dict = new SerializedDictionary(new Dictionary<string, string> { ["x"] = "abc" });

            Assert.Throws<InvalidCastException>(() =>
                dict.ToDictionary(typeof(Dictionary<string, int>).FullName));
        }

        [Test]
        public void Entries_ExposesOneEntryPerPair()
        {
            var dict = new SerializedDictionary(new Dictionary<string, int>
            {
                ["a"] = 10,
                ["b"] = 20,
                ["c"] = 30
            });

            Assert.AreEqual(3, dict.Entries.Count);
        }
    }
}
