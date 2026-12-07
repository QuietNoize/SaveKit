namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.TestTools.Utils;

    internal sealed class SerializedValueTests
    {
        [Serializable]
        private sealed class Holder
        {
            public SerializedValue Value;
        }

        // Pushes the value through JSON exactly like a real save file does.
        private static SerializedValue Persist(SerializedValue value)
        {
            string json = JsonSaveSerializer.ToJson(new Holder { Value = value }, false);
            return JsonSaveSerializer.FromJson<Holder>(json).Value;
        }

        [Test]
        public void FromObject_Null_ProducesEmptyValue()
        {
            SerializedValue value = SerializedValue.FromObject(null);

            Assert.IsNull(value.TypeName);
            Assert.IsNull(value.Json);
            Assert.IsNull(value.ToObject());
        }

        [Test]
        public void Null_SurvivesJsonRoundTrip()
        {
            SerializedValue restored = Persist(SerializedValue.FromObject(null));

            Assert.IsNull(restored.ToObject());
        }

        [TestCase(42)]
        [TestCase(-7)]
        [TestCase(3.5f)]
        [TestCase("hello")]
        [TestCase("")]
        [TestCase(true)]
        public void Primitives_SurviveJsonRoundTrip(object value)
        {
            object restored = Persist(SerializedValue.FromObject(value)).ToObject();

            Assert.AreEqual(value.GetType(), restored.GetType());
            Assert.AreEqual(value, restored);
        }

        [Test]
        public void String_WithQuotesNewlinesAndCyrillic_SurvivesJsonRoundTrip()
        {
            const string text = "Привет, \"мир\"\nвторая строка\t\\ и слэш";

            object restored = Persist(SerializedValue.FromObject(text)).ToObject();

            Assert.AreEqual(text, restored);
        }

        [Test]
        public void TypeName_IsAssemblyQualified()
        {
            SerializedValue value = SerializedValue.FromObject(5);

            Assert.AreEqual(typeof(int).AssemblyQualifiedName, value.TypeName);
        }

        [Test]
        public void UnityStructs_SurviveJsonRoundTrip()
        {
            var position = new Vector3(1.5f, -2f, 3.25f);
            var rotation = Quaternion.Euler(10f, 20f, 30f);

            object restoredPosition = Persist(SerializedValue.FromObject(position)).ToObject();
            object restoredRotation = Persist(SerializedValue.FromObject(rotation)).ToObject();

            Assert.That(
                (Vector3)restoredPosition,
                Is.EqualTo(position).Using(new Vector3EqualityComparer(0.0001f))
            );

            Assert.That(
                (Quaternion)restoredRotation,
                Is.EqualTo(rotation).Using(new QuaternionEqualityComparer(0.0001f))
            );
        }

        [Test]
        public void Enum_SurvivesJsonRoundTrip()
        {
            object restored = Persist(SerializedValue.FromObject(TestMood.Angry)).ToObject();

            Assert.AreEqual(TestMood.Angry, restored);
        }

        [Test]
        public void NestedStruct_SurvivesJsonRoundTrip()
        {
            var inventory = new TestInventory
            {
                Gold = 250,
                Tags = new[] { "sword", "щит" },
                Anchor = new Vector3(1f, 2f, 3f)
            };

            var restored = (TestInventory)Persist(SerializedValue.FromObject(inventory)).ToObject();

            Assert.AreEqual(250, restored.Gold);
            CollectionAssert.AreEqual(inventory.Tags, restored.Tags);
            Assert.That(
                restored.Anchor,
                Is.EqualTo(inventory.Anchor).Using(new Vector3EqualityComparer(0.0001f))
            );
        }

        [Test]
        public void NestedClass_WithList_SurvivesJsonRoundTrip()
        {
            var quest = new TestQuest
            {
                Title = "Find the key",
                Progress = 3,
                Notes = new List<string> { "first", "второй" }
            };

            var restored = (TestQuest)Persist(SerializedValue.FromObject(quest)).ToObject();

            Assert.AreEqual("Find the key", restored.Title);
            Assert.AreEqual(3, restored.Progress);
            CollectionAssert.AreEqual(quest.Notes, restored.Notes);
        }

        [Test]
        public void Array_AsSingleValue_SurvivesJsonRoundTrip()
        {
            var restored = (int[])Persist(SerializedValue.FromObject(new[] { 1, 2, 3 })).ToObject();

            CollectionAssert.AreEqual(new[] { 1, 2, 3 }, restored);
        }

        [Test]
        public void ToObject_UnknownType_ThrowsTypeLoadException()
        {
            // Simulates a save that references a class which was renamed or deleted.
            string json =
                "{\"Value\":{\"m_type\":\"Missing.Namespace.GoneType, MissingAssembly\"," +
                "\"m_json\":\"{}\"}}";

            SerializedValue value = JsonSaveSerializer.FromJson<Holder>(json).Value;

            Assert.Throws<TypeLoadException>(() => value.ToObject());
        }

        // ---- Persisted format ------------------------------------------------------
        // These strings are what existing save files on players' disks look like.
        // If one of these tests starts failing, a field was renamed and old saves break.

        [Test]
        public void PersistedFormat_Int_CanStillBeRead()
        {
            // {"Value":{"m_type":"System.Int32","m_json":"{\"Value\":42}"}}
            string json =
                "{\"Value\":{\"m_type\":\"System.Int32\"," +
                "\"m_json\":\"{\\\"Value\\\":42}\"}}";

            SerializedValue value = JsonSaveSerializer.FromJson<Holder>(json).Value;

            Assert.AreEqual(42, value.ToObject());
        }

        [Test]
        public void PersistedFormat_String_CanStillBeRead()
        {
            string json =
                "{\"Value\":{\"m_type\":\"System.String\"," +
                "\"m_json\":\"{\\\"Value\\\":\\\"abc\\\"}\"}}";

            SerializedValue value = JsonSaveSerializer.FromJson<Holder>(json).Value;

            Assert.AreEqual("abc", value.ToObject());
        }

        [Test]
        public void PersistedFormat_Vector3_CanStillBeRead()
        {
            string json =
                "{\"Value\":{\"m_type\":\"UnityEngine.Vector3, UnityEngine.CoreModule\"," +
                "\"m_json\":\"{\\\"Value\\\":{\\\"x\\\":1.0,\\\"y\\\":2.0,\\\"z\\\":3.0}}\"}}";

            SerializedValue value = JsonSaveSerializer.FromJson<Holder>(json).Value;

            Assert.That(
                (Vector3)value.ToObject(),
                Is.EqualTo(new Vector3(1f, 2f, 3f)).Using(new Vector3EqualityComparer(0.0001f))
            );
        }
    }
}
