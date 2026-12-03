namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;
    using UnityEngine.TestTools.Utils;

    internal sealed class SnapshotTests
    {
        private static readonly string IntType = typeof(int).AssemblyQualifiedName;
        private static readonly string ListType = typeof(List<int>).AssemblyQualifiedName;

        // ---- ValueSnapshot ---------------------------------------------------------

        [Test]
        public void ValueSnapshot_ReturnsWhatWasStored()
        {
            var snapshot = new ValueSnapshot("Health", IntType, 75);

            Assert.AreEqual("Health", snapshot.Name);
            Assert.AreEqual(IntType, snapshot.FieldType);
            Assert.AreEqual(75, snapshot.Value);
        }

        [Test]
        public void ValueSnapshot_Null_ReturnsNull()
        {
            var snapshot = new ValueSnapshot("Label", typeof(string).AssemblyQualifiedName, null);

            Assert.IsNull(snapshot.Value);
        }

        // ---- CollectionSnapshot ----------------------------------------------------

        [Test]
        public void CollectionSnapshot_Null_IsMarkedNull()
        {
            var snapshot = new CollectionSnapshot("Numbers", ListType, null);

            Assert.IsTrue(snapshot.IsNull);
            Assert.IsNull(snapshot.Value);
        }

        [Test]
        public void CollectionSnapshot_List_RestoresList()
        {
            var snapshot = new CollectionSnapshot("Numbers", ListType, new List<int> { 4, 5, 6 });

            Assert.IsFalse(snapshot.IsNull);
            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, (List<int>)snapshot.Value);
        }

        [Test]
        public void CollectionSnapshot_String_IsRejected()
        {
            // A string is IEnumerable<char>, but it must be treated as a single value.
            Assert.Throws<ArgumentException>(() =>
                new CollectionSnapshot("Label", typeof(string).AssemblyQualifiedName, "abc"));
        }

        [Test]
        public void CollectionSnapshot_NonCollection_IsRejected()
        {
            Assert.Throws<ArgumentException>(() =>
                new CollectionSnapshot("Health", IntType, 5));
        }

        // ---- Whole save round trip -------------------------------------------------

        private static GameSnapshot BuildSampleGame()
        {
            var members = new MemberSnapshotBase[]
            {
                new ValueSnapshot("Health", IntType, 75),
                new ValueSnapshot("Target", typeof(Vector3).AssemblyQualifiedName, new Vector3(1f, 2f, 3f)),
                new CollectionSnapshot("Numbers", ListType, new List<int> { 4, 5, 6 }),
                new CollectionSnapshot("Scores", typeof(int[]).AssemblyQualifiedName, null)
            };

            var component = new ComponentSnapshot(
                typeof(SaveKitTestBehaviour).AssemblyQualifiedName,
                2u,
                false,
                members
            );

            var alive = new GameObjectSnapshot(
                "Chest", "chest-1", false, true, "Prefabs/Chest", 3,
                new[] { component }
            );

            var destroyed = new GameObjectSnapshot(
                string.Empty, "door-7", true, false, string.Empty, 0,
                Array.Empty<ComponentSnapshot>()
            );

            return new GameSnapshot(
                new[] { "Level1", "DontDestroyOnLoad" },
                new[] { new SceneSnapshot("Level1", new[] { alive, destroyed }) }
            );
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GameSnapshot_SurvivesJsonRoundTrip(bool prettyPrint)
        {
            string json = JsonSaveSerializer.ToJson(BuildSampleGame(), prettyPrint);
            GameSnapshot restored = JsonSaveSerializer.FromJson<GameSnapshot>(json);

            CollectionAssert.AreEqual(
                new[] { "Level1", "DontDestroyOnLoad" },
                restored.ActiveScenes
            );

            Assert.AreEqual(1, restored.SceneSnapshots.Length);
            SceneSnapshot scene = restored.SceneSnapshots[0];
            Assert.AreEqual("Level1", scene.Name);
            Assert.AreEqual(2, scene.GameObjectSnapshots.Length);

            // Alive object
            GameObjectSnapshot chest = scene.GameObjectSnapshots[0];
            Assert.AreEqual("Chest", chest.Name);
            Assert.AreEqual("chest-1", chest.Id);
            Assert.IsFalse(chest.IsDestroyed);
            Assert.IsTrue(chest.IsEnabled);
            Assert.AreEqual("Prefabs/Chest", chest.PrefabPath);
            Assert.AreEqual(3, chest.Order);
            Assert.AreEqual(1, chest.ComponentSnapshots.Length);

            ComponentSnapshot component = chest.ComponentSnapshots[0];
            Assert.AreEqual(typeof(SaveKitTestBehaviour).AssemblyQualifiedName, component.Type);
            Assert.AreEqual(2u, component.LocalNumber);
            Assert.IsFalse(component.IsEnabled);
            Assert.AreEqual(4, component.Members.Length);

            // The polymorphic member list must keep the concrete snapshot types.
            Assert.IsInstanceOf<ValueSnapshot>(component.Members[0]);
            Assert.IsInstanceOf<ValueSnapshot>(component.Members[1]);
            Assert.IsInstanceOf<CollectionSnapshot>(component.Members[2]);
            Assert.IsInstanceOf<CollectionSnapshot>(component.Members[3]);

            Assert.AreEqual("Health", component.Members[0].Name);
            Assert.AreEqual(75, component.Members[0].Value);

            Assert.That(
                (Vector3)component.Members[1].Value,
                Is.EqualTo(new Vector3(1f, 2f, 3f)).Using(new Vector3EqualityComparer(0.0001f))
            );

            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, (List<int>)component.Members[2].Value);
            Assert.IsNull(component.Members[3].Value);

            // Destroyed object (tombstone)
            GameObjectSnapshot door = scene.GameObjectSnapshots[1];
            Assert.AreEqual("door-7", door.Id);
            Assert.IsTrue(door.IsDestroyed);
            Assert.IsFalse(door.IsEnabled);
            Assert.That(door.ComponentSnapshots, Is.Null.Or.Empty);
        }

        [Test]
        public void GameSnapshot_PolymorphicTypesAreStoredByNamespaceAndClass()
        {
            // Unity stores [SerializeReference] types by assembly + namespace + class name.
            // Moving or renaming these types makes every existing save unreadable.
            string json = JsonSaveSerializer.ToJson(BuildSampleGame(), false);

            StringAssert.Contains("ValueSnapshot", json);
            StringAssert.Contains("CollectionSnapshot", json);
            StringAssert.Contains("QuietNoize.SaveKit.Internal.Data", json);

            Assert.AreEqual("QuietNoize.SaveKit", typeof(ValueSnapshot).Assembly.GetName().Name);
        }
    }
}
