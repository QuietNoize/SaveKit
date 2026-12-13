namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System.Collections.Generic;
    using System.Text.RegularExpressions;
    using UnityEngine;
    using UnityEngine.TestTools;

    internal sealed class MemberSerializerTests
    {
        private GameObject m_go;
        private SaveKitTestBehaviour m_behaviour;

        [SetUp]
        public void SetUp()
        {
            m_go = new GameObject("MemberSerializerTests");
            m_behaviour = m_go.AddComponent<SaveKitTestBehaviour>();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_go != null)
                Object.DestroyImmediate(m_go);
        }

        private static MemberSerializer For<T>(string name)
        {
            return new MemberSerializer(name, typeof(T));
        }

        // ---- Reading ---------------------------------------------------------------

        [Test]
        public void GetValue_ReadsPublicField()
        {
            m_behaviour.Health = 42;

            Assert.AreEqual(42, For<int>("Health").GetValue(m_behaviour));
        }

        [Test]
        public void GetValue_ReadsPrivateSerializedField()
        {
            m_behaviour.Secret = "treasure";

            Assert.AreEqual("treasure", For<string>("m_secret").GetValue(m_behaviour));
        }

        [Test]
        public void GetValue_ReadsProperty()
        {
            m_behaviour.PropertyValue = 17;

            Assert.AreEqual(17, For<int>("PropertyValue").GetValue(m_behaviour));
        }

        [Test]
        public void GetValue_FindsPrivateFieldDeclaredInBaseClass()
        {
            var derived = m_go.AddComponent<SaveKitTestDerivedBehaviour>();
            derived.Secret = "from base";

            Assert.AreEqual("from base", For<string>("m_secret").GetValue(derived));
        }

        // ---- Dirty tracking --------------------------------------------------------

        [Test]
        public void IsDirty_UnchangedValue_IsFalse()
        {
            MemberSerializer serializer = For<int>("Health");
            serializer.OnAwake(m_behaviour);

            Assert.IsFalse(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_ChangedValue_IsTrue()
        {
            MemberSerializer serializer = For<int>("Health");
            serializer.OnAwake(m_behaviour);

            m_behaviour.Health = 1;

            Assert.IsTrue(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_ChangedBackToInitialValue_IsFalse()
        {
            MemberSerializer serializer = For<int>("Health");
            serializer.OnAwake(m_behaviour);

            m_behaviour.Health = 1;
            m_behaviour.Health = 100;

            Assert.IsFalse(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_UnchangedString_IsFalse()
        {
            MemberSerializer serializer = For<string>("Label");
            serializer.OnAwake(m_behaviour);

            Assert.IsFalse(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_NonNullCollection_IsAlwaysDirty()
        {
            // Collections are not compared element by element, so they are always saved.
            MemberSerializer serializer = For<List<int>>("Numbers");
            serializer.OnAwake(m_behaviour);

            Assert.IsTrue(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_Array_IsAlwaysDirty()
        {
            MemberSerializer serializer = For<int[]>("Scores");
            serializer.OnAwake(m_behaviour);

            Assert.IsTrue(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_NullCollectionThatStaysNull_IsStillDirty()
        {
            // The decision is made by the declared member type, not by the current value,
            // so a collection is saved even when it is null both at start and at save time.
            m_behaviour.Numbers = null;

            MemberSerializer serializer = For<List<int>>("Numbers");
            serializer.OnAwake(m_behaviour);

            Assert.IsTrue(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_NullCollection_IsSavedAsNullSnapshot()
        {
            m_behaviour.Numbers = null;

            MemberSerializer serializer = For<List<int>>("Numbers");
            serializer.OnAwake(m_behaviour);

            object value = serializer.GetValue(m_behaviour);

            Assert.IsTrue(serializer.IsDirty(value));
            Assert.IsInstanceOf<CollectionSnapshot>(serializer.ToSnapshot(value));
            Assert.IsNull(serializer.ToSnapshot(value).Value);
        }

        [Test]
        public void IsDirty_NullableThatStaysNull_IsFalse()
        {
            MemberSerializer serializer = For<int?>("Bonus");
            serializer.OnAwake(m_behaviour);

            Assert.IsFalse(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        [Test]
        public void IsDirty_NullableThatGetsAValue_IsTrue()
        {
            MemberSerializer serializer = For<int?>("Bonus");
            serializer.OnAwake(m_behaviour);

            m_behaviour.Bonus = 3;

            Assert.IsTrue(serializer.IsDirty(serializer.GetValue(m_behaviour)));
        }

        // ---- Snapshots -------------------------------------------------------------

        [Test]
        public void ToSnapshot_Int_ProducesValueSnapshot()
        {
            MemberSnapshotBase snapshot = For<int>("Health").ToSnapshot(5);

            Assert.IsInstanceOf<ValueSnapshot>(snapshot);
            Assert.AreEqual("Health", snapshot.Name);
            Assert.AreEqual(5, snapshot.Value);
        }

        [Test]
        public void ToSnapshot_String_ProducesValueSnapshot_NotCollection()
        {
            MemberSnapshotBase snapshot = For<string>("Label").ToSnapshot("abc");

            Assert.IsInstanceOf<ValueSnapshot>(snapshot);
        }

        [Test]
        public void ToSnapshot_List_ProducesCollectionSnapshot()
        {
            MemberSnapshotBase snapshot =
                For<List<int>>("Numbers").ToSnapshot(new List<int> { 1, 2 });

            Assert.IsInstanceOf<CollectionSnapshot>(snapshot);
        }

        [Test]
        public void ToSnapshot_NullList_ProducesNullCollectionSnapshot()
        {
            MemberSnapshotBase snapshot = For<List<int>>("Numbers").ToSnapshot(null);

            Assert.IsInstanceOf<CollectionSnapshot>(snapshot);
            Assert.IsNull(snapshot.Value);
        }

        [Test]
        public void ToSnapshot_Dictionary_ProducesDictionarySnapshot()
        {
            MemberSnapshotBase snapshot =
                For<Dictionary<string, int>>("Stats").ToSnapshot(new Dictionary<string, int> { ["a"] = 1 });

            Assert.IsInstanceOf<DictionarySnapshot>(snapshot);
        }

        [Test]
        public void ToSnapshot_NullDictionary_ProducesNullDictionarySnapshot()
        {
            MemberSnapshotBase snapshot = For<Dictionary<string, int>>("Stats").ToSnapshot(null);

            Assert.IsInstanceOf<DictionarySnapshot>(snapshot);
            Assert.IsNull(snapshot.Value);
        }

        // ---- Applying --------------------------------------------------------------

        [Test]
        public void ApplySnapshot_WritesField()
        {
            MemberSerializer serializer = For<int>("Health");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(55);

            m_behaviour.Health = 1;
            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual(55, m_behaviour.Health);
        }

        [Test]
        public void ApplySnapshot_WritesProperty()
        {
            MemberSerializer serializer = For<int>("PropertyValue");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(9);

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual(9, m_behaviour.PropertyValue);
        }

        [Test]
        public void ApplySnapshot_WritesPrivateSerializedField()
        {
            MemberSerializer serializer = For<string>("m_secret");
            MemberSnapshotBase snapshot = serializer.ToSnapshot("restored");

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual("restored", m_behaviour.Secret);
        }

        [Test]
        public void ApplySnapshot_WritesCollection()
        {
            MemberSerializer serializer = For<List<int>>("Numbers");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(new List<int> { 7, 8, 9 });

            m_behaviour.Numbers = new List<int>();
            serializer.ApplySnapshot(m_behaviour, snapshot);

            CollectionAssert.AreEqual(new[] { 7, 8, 9 }, m_behaviour.Numbers);
        }

        [Test]
        public void ApplySnapshot_NullCollection_SetsNull()
        {
            MemberSerializer serializer = For<List<int>>("Numbers");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(null);

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.IsNull(m_behaviour.Numbers);
        }

        [Test]
        public void ApplySnapshot_WritesDictionary()
        {
            MemberSerializer serializer = For<Dictionary<string, int>>("Stats");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(new Dictionary<string, int> { ["hp"] = 50 });

            m_behaviour.Stats = new Dictionary<string, int>();
            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual(1, m_behaviour.Stats.Count);
            Assert.AreEqual(50, m_behaviour.Stats["hp"]);
        }

        [Test]
        public void ApplySnapshot_NullDictionary_SetsNull()
        {
            MemberSerializer serializer = For<Dictionary<string, int>>("Stats");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(null);

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.IsNull(m_behaviour.Stats);
        }

        [Test]
        public void ApplySnapshot_NullForNullableMember_SetsNull()
        {
            m_behaviour.Bonus = 5;

            MemberSerializer serializer = For<int?>("Bonus");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(null);

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.IsNull(m_behaviour.Bonus);
        }

        [Test]
        public void ApplySnapshot_UnderlyingValueForNullableMember_IsAssigned()
        {
            MemberSerializer serializer = For<int?>("Bonus");
            MemberSnapshotBase snapshot = serializer.ToSnapshot(7);

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual(7, m_behaviour.Bonus);
        }

        [Test]
        public void ApplySnapshot_WritesPrivateFieldDeclaredInBaseClass()
        {
            var derived = m_go.AddComponent<SaveKitTestDerivedBehaviour>();
            MemberSerializer serializer = For<string>("m_secret");
            MemberSnapshotBase snapshot = serializer.ToSnapshot("restored");

            serializer.ApplySnapshot(derived, snapshot);

            Assert.AreEqual("restored", derived.Secret);
        }

        // ---- Bad input must warn and leave the game object alone -------------------

        [Test]
        public void ApplySnapshot_NullSnapshot_WarnsAndDoesNothing()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Snapshot is null"));

            For<int>("Health").ApplySnapshot(m_behaviour, null);

            Assert.AreEqual(100, m_behaviour.Health);
        }

        [Test]
        public void ApplySnapshot_NullForValueType_WarnsAndKeepsCurrentValue()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Cannot assign null"));

            MemberSerializer serializer = For<int>("Health");
            var snapshot = new ValueSnapshot("Health", null);

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual(100, m_behaviour.Health);
        }

        [Test]
        public void ApplySnapshot_ValueOfWrongType_WarnsAndKeepsCurrentValue()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Value type mismatch"));

            MemberSerializer serializer = For<int>("Health");
            var snapshot = new ValueSnapshot("Health", "oops");

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual(100, m_behaviour.Health);
        }

        [Test]
        public void ApplySnapshot_ValueOfWrongTypeForNullableMember_WarnsAndKeepsCurrentValue()
        {
            LogAssert.Expect(LogType.Warning, new Regex("Value type mismatch"));

            m_behaviour.Bonus = 1;

            MemberSerializer serializer = For<int?>("Bonus");
            var snapshot = new ValueSnapshot("Bonus", "oops");

            serializer.ApplySnapshot(m_behaviour, snapshot);

            Assert.AreEqual(1, m_behaviour.Bonus);
        }

        [Test]
        public void MemberThatChangedType_IsSkippedWithWarning()
        {
            // The save says "float", but the field in code is an int now.
            LogAssert.Expect(LogType.Warning, new Regex("changed its type"));

            object value = For<float>("Health").GetValue(m_behaviour);

            Assert.IsNull(value);
        }

        [Test]
        public void MemberThatNoLongerExists_IsSkippedWithWarning()
        {
            // The field was renamed after the save was written.
            LogAssert.Expect(LogType.Warning, new Regex("was not found"));

            MemberSerializer serializer = For<int>("RenamedField");
            MemberSnapshotBase snapshot = new ValueSnapshot("RenamedField", 5);

            Assert.DoesNotThrow(() => serializer.ApplySnapshot(m_behaviour, snapshot));
        }

        [Test]
        public void PropertyWithoutSetter_IsSkippedWithWarning()
        {
            LogAssert.Expect(LogType.Warning, new Regex("must have instance getter and setter"));

            object value = For<int>("ReadOnlyProperty").GetValue(m_behaviour);

            Assert.IsNull(value);
        }
    }
}
