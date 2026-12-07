namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;
    using UnityEngine.TestTools.Utils;

    internal sealed class SerializedCollectionTests
    {
        [Serializable]
        private sealed class Holder
        {
            public SerializedCollection Collection;
        }

        // Serialize -> JSON -> deserialize, using the concrete runtime type like CollectionSnapshot does.
        private static object RoundTrip(object source)
        {
            var collection = new SerializedCollection((IEnumerable)source);

            string json = JsonSaveSerializer.ToJson(new Holder { Collection = collection }, false);
            SerializedCollection restored = JsonSaveSerializer.FromJson<Holder>(json).Collection;

            return restored.ToCollection(source.GetType().AssemblyQualifiedName);
        }

        // ---- Arrays and lists ------------------------------------------------------

        [Test]
        public void IntArray_KeepsTypeAndOrder()
        {
            object restored = RoundTrip(new[] { 3, 1, 2 });

            Assert.IsInstanceOf<int[]>(restored);
            CollectionAssert.AreEqual(new[] { 3, 1, 2 }, (int[])restored);
        }

        [Test]
        public void EmptyArray_StaysEmpty()
        {
            object restored = RoundTrip(new int[0]);

            Assert.IsInstanceOf<int[]>(restored);
            Assert.IsEmpty((int[])restored);
        }

        [Test]
        public void List_KeepsDuplicatesNullsAndOrder()
        {
            var source = new List<string> { "a", null, "a", "привет" };

            object restored = RoundTrip(source);

            Assert.IsInstanceOf<List<string>>(restored);
            CollectionAssert.AreEqual(source, (List<string>)restored);
        }

        [Test]
        public void List_OfVector3_SurvivesRoundTrip()
        {
            var source = new List<Vector3> { Vector3.up, new Vector3(1f, 2f, 3f) };

            var restored = (List<Vector3>)RoundTrip(source);

            Assert.AreEqual(2, restored.Count);
            Assert.That(restored[1], Is.EqualTo(source[1]).Using(new Vector3EqualityComparer(0.0001f)));
        }

        [Test]
        public void List_OfNestedStructs_SurvivesRoundTrip()
        {
            var source = new List<TestInventory>
            {
                new TestInventory { Gold = 1, Tags = new[] { "x" } },
                new TestInventory { Gold = 2, Tags = new[] { "y", "z" } }
            };

            var restored = (List<TestInventory>)RoundTrip(source);

            Assert.AreEqual(2, restored.Count);
            Assert.AreEqual(2, restored[1].Gold);
            CollectionAssert.AreEqual(new[] { "y", "z" }, restored[1].Tags);
        }

        [Test]
        public void Array_OfEnums_SurvivesRoundTrip()
        {
            var source = new[] { TestMood.Sleepy, TestMood.Calm, TestMood.Angry };

            var restored = (TestMood[])RoundTrip(source);

            CollectionAssert.AreEqual(source, restored);
        }

        [Test]
        public void List_OfNullableInts_KeepsNulls()
        {
            var source = new List<int?> { 1, null, 3 };

            var restored = (List<int?>)RoundTrip(source);

            CollectionAssert.AreEqual(source, restored);
        }

        // ---- Other collection types ------------------------------------------------

        [Test]
        public void HashSet_KeepsItems()
        {
            var source = new HashSet<int> { 5, 6, 7 };

            object restored = RoundTrip(source);

            Assert.IsInstanceOf<HashSet<int>>(restored);
            Assert.IsTrue(source.SetEquals((HashSet<int>)restored));
        }

        [Test]
        public void SortedSet_KeepsItems()
        {
            var source = new SortedSet<int> { 3, 1, 2 };

            object restored = RoundTrip(source);

            Assert.IsInstanceOf<SortedSet<int>>(restored);
            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, ((SortedSet<int>)restored).ToArray());
        }

        [Test]
        public void Queue_KeepsDequeueOrder()
        {
            var source = new Queue<string>();
            source.Enqueue("first");
            source.Enqueue("second");
            source.Enqueue("third");

            var restored = (Queue<string>)RoundTrip(source);

            Assert.AreEqual("first", restored.Dequeue());
            Assert.AreEqual("second", restored.Dequeue());
            Assert.AreEqual("third", restored.Dequeue());
        }

        [Test]
        public void Stack_KeepsPopOrder()
        {
            var source = new Stack<int>();
            source.Push(1);
            source.Push(2);
            source.Push(3);

            var restored = (Stack<int>)RoundTrip(source);

            // Enumerating a stack starts at the top, so the restore has to reverse it.
            CollectionAssert.AreEqual(source.ToArray(), restored.ToArray());
            Assert.AreEqual(3, restored.Pop());
            Assert.AreEqual(2, restored.Pop());
            Assert.AreEqual(1, restored.Pop());
        }

        [Test]
        public void LinkedList_KeepsOrder()
        {
            var source = new LinkedList<int>(new[] { 9, 8, 7 });

            var restored = (LinkedList<int>)RoundTrip(source);

            CollectionAssert.AreEqual(new[] { 9, 8, 7 }, restored.ToArray());
        }

        [Test]
        public void InterfaceTypeName_IList_IsRestoredAsList()
        {
            var collection = new SerializedCollection(new[] { 1, 2 });

            object restored = collection.ToCollection(typeof(IList<int>).AssemblyQualifiedName);

            Assert.IsInstanceOf<List<int>>(restored);
        }

        // ---- Things that must fail loudly ------------------------------------------

        [Test]
        public void Dictionary_IsNotSupported()
        {
            var collection = new SerializedCollection(new int[0]);

            Assert.Throws<NotSupportedException>(() =>
                collection.ToCollection(typeof(Dictionary<string, int>).AssemblyQualifiedName));
        }

        [Test]
        public void MultiDimensionalArray_IsNotSupported()
        {
            var collection = new SerializedCollection(new int[0]);

            Assert.Throws<NotSupportedException>(() =>
                collection.ToCollection(typeof(int[,]).AssemblyQualifiedName));
        }

        [Test]
        public void UnknownCollectionType_ThrowsTypeLoadException()
        {
            var collection = new SerializedCollection(new int[0]);

            Assert.Throws<TypeLoadException>(() =>
                collection.ToCollection("Missing.Namespace.GoneCollection, MissingAssembly"));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("   ")]
        public void EmptyCollectionTypeName_Throws(string typeName)
        {
            var collection = new SerializedCollection(new int[0]);

            Assert.Throws<ArgumentException>(() => collection.ToCollection(typeName));
        }

        [Test]
        public void NullItems_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => new SerializedCollection((IEnumerable)null));
        }

        [Test]
        public void NullElement_ForNonNullableValueType_Throws()
        {
            var collection = new SerializedCollection(new object[] { null });

            Assert.Throws<InvalidOperationException>(() =>
                collection.ToCollection(typeof(List<int>).AssemblyQualifiedName));
        }

        [Test]
        public void ElementOfWrongType_Throws()
        {
            // A string was saved, but the collection now expects ints (field type changed).
            var collection = new SerializedCollection(new[] { "x" });

            Assert.Throws<InvalidCastException>(() =>
                collection.ToCollection(typeof(List<int>).AssemblyQualifiedName));
        }

        [Test]
        public void Items_ExposesOneEntryPerElement()
        {
            var collection = new SerializedCollection(new[] { 10, 20, 30 });

            Assert.AreEqual(3, collection.Items.Count);
        }
    }
}
