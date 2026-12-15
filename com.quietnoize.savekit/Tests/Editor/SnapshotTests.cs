namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Identity;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;
    using UnityEngine.TestTools.Utils;

    internal sealed class SnapshotTests
    {
        private static readonly string IntType = typeof(int).FullName;
        private static readonly string ListType = typeof(List<int>).FullName;

        // ---- ValueSnapshot ---------------------------------------------------------

        [Test]
        public void ValueSnapshot_ReturnsWhatWasStored()
        {
            var snapshot = new ValueSnapshot("Health", 75);

            Assert.AreEqual("Health", snapshot.Name);
            Assert.AreEqual(75, snapshot.Value);
        }

        [Test]
        public void ValueSnapshot_Null_ReturnsNull()
        {
            var snapshot = new ValueSnapshot("Label", null);

            Assert.IsNull(snapshot.Value);
        }

        // ---- CollectionSnapshot ----------------------------------------------------

        [Test]
        public void CollectionSnapshot_Null_IsMarkedNull()
        {
            var snapshot = new CollectionSnapshot("Numbers", null);

            Assert.IsTrue(snapshot.IsNull);
            Assert.IsNull(snapshot.Value);
        }

        [Test]
        public void CollectionSnapshot_List_RestoresList()
        {
            var snapshot = new CollectionSnapshot("Numbers", new List<int> { 4, 5, 6 });

            Assert.IsFalse(snapshot.IsNull);
            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, (List<int>)snapshot.Value);
        }

        [Test]
        public void CollectionSnapshot_String_IsRejected()
        {
            // A string is IEnumerable<char>, but it must be treated as a single value.
            Assert.Throws<ArgumentException>(() =>
                new CollectionSnapshot("Label", "abc"));
        }

        [Test]
        public void CollectionSnapshot_NonCollection_IsRejected()
        {
            Assert.Throws<ArgumentException>(() =>
                new CollectionSnapshot("Health", 5));
        }

        // ---- DictionarySnapshot ----------------------------------------------------

        [Test]
        public void DictionarySnapshot_Null_IsMarkedNull()
        {
            var snapshot = new DictionarySnapshot("Stats", null);

            Assert.IsTrue(snapshot.IsNull);
            Assert.IsNull(snapshot.Value);
        }

        [Test]
        public void DictionarySnapshot_Dictionary_RestoresDictionary()
        {
            var source = new Dictionary<string, int> { ["a"] = 1, ["b"] = 2 };
            var snapshot = new DictionarySnapshot("Stats", source);

            Assert.IsFalse(snapshot.IsNull);
            var restored = (Dictionary<string, int>)snapshot.Value;
            Assert.AreEqual(2, restored.Count);
            Assert.AreEqual(1, restored["a"]);
            Assert.AreEqual(2, restored["b"]);
        }

        [Test]
        public void DictionarySnapshot_NonDictionary_IsRejected()
        {
            Assert.Throws<ArgumentException>(() =>
                new DictionarySnapshot("Numbers", new List<int> { 1, 2 }));
        }

        [Test]
        public void DictionarySnapshot_NonCollection_IsRejected()
        {
            Assert.Throws<ArgumentException>(() =>
                new DictionarySnapshot("Health", 5));
        }

        // ---- Whole save round trip -------------------------------------------------

        private static GameSnapshot BuildSampleGame()
        {
            var members = new MemberSnapshotBase[]
            {
                new ValueSnapshot("Health", 75),
                new ValueSnapshot("Target", new Vector3(1f, 2f, 3f)),
                new CollectionSnapshot("Numbers", new List<int> { 4, 5, 6 }),
                new CollectionSnapshot("Scores", null),
                new DictionarySnapshot("Stats", new Dictionary<string, int> { ["hp"] = 10, ["mp"] = 5 }),
                new DictionarySnapshot("Extra", null)
            };

            var component = new ComponentSnapshot(
                typeof(SaveKitTestBehaviour).FullName,
                2u,
                false,
                members,
                0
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
                new[] { new SceneSnapshot("Level1", new[] { alive, destroyed }) },
                null
            );
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GameSnapshot_SurvivesJsonRoundTrip(bool prettyPrint)
        {
            string json = JsonSaveSerializer.ToJson(BuildSampleGame(), prettyPrint);
            GameSnapshot restored = JsonSaveSerializer.FromJson<GameSnapshot>(json);

            Assert.AreEqual(GameIdentity.Version, restored.GameVersion);
            Assert.AreEqual(GameIdentity.Identifier, restored.GameIdentifier);
            Assert.AreEqual(GameIdentity.Name, restored.GameName);

            SaveInfo info = restored.ToSaveInfo("slot_roundtrip.json");
            Assert.AreEqual("slot_roundtrip", info.SaveTitle);
            Assert.AreEqual(GameIdentity.Developer, info.GameDeveloper);
            Assert.AreEqual(GameIdentity.Name, info.GameName);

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
            Assert.AreEqual("Prefabs/Chest", chest.PrefabGuid);
            Assert.AreEqual(3, chest.Order);
            Assert.AreEqual(1, chest.ComponentSnapshots.Length);

            ComponentSnapshot component = chest.ComponentSnapshots[0];
            Assert.AreEqual(typeof(SaveKitTestBehaviour).FullName, component.Type);
            Assert.AreEqual(2u, component.LocalNumber);
            Assert.IsFalse(component.IsEnabled);
            Assert.AreEqual(6, component.Members.Length);

            // The polymorphic member list must keep the concrete snapshot types.
            Assert.IsInstanceOf<ValueSnapshot>(component.Members[0]);
            Assert.IsInstanceOf<ValueSnapshot>(component.Members[1]);
            Assert.IsInstanceOf<CollectionSnapshot>(component.Members[2]);
            Assert.IsInstanceOf<CollectionSnapshot>(component.Members[3]);
            Assert.IsInstanceOf<DictionarySnapshot>(component.Members[4]);
            Assert.IsInstanceOf<DictionarySnapshot>(component.Members[5]);

            Assert.AreEqual("Health", component.Members[0].Name);
            Assert.AreEqual(75, component.Members[0].Value);

            Assert.That(
                (Vector3)component.Members[1].Value,
                Is.EqualTo(new Vector3(1f, 2f, 3f)).Using(new Vector3EqualityComparer(0.0001f))
            );

            CollectionAssert.AreEqual(new[] { 4, 5, 6 }, (List<int>)component.Members[2].Value);
            Assert.IsNull(component.Members[3].Value);
            var stats = (Dictionary<string, int>)component.Members[4].Value;
            Assert.AreEqual(10, stats["hp"]);
            Assert.AreEqual(5, stats["mp"]);
            Assert.IsNull(component.Members[5].Value);

            // Destroyed object (tombstone)
            GameObjectSnapshot door = scene.GameObjectSnapshots[1];
            Assert.AreEqual("door-7", door.Id);
            Assert.IsTrue(door.IsDestroyed);
            Assert.IsFalse(door.IsEnabled);
            Assert.That(door.ComponentSnapshots, Is.Null.Or.Empty);
        }

        // ---- Game info and metadata ------------------------------------------------

        private static GameSnapshot BuildEmptyGame(object metadata)
        {
            return new GameSnapshot(
                new[] { "Level1" },
                new[] { new SceneSnapshot("Level1", Array.Empty<GameObjectSnapshot>()) },
                metadata
            );
        }

        [Test]
        public void GameSnapshot_RecordsCurrentGameVersionAndIdentifier()
        {
            GameSnapshot game = BuildEmptyGame(null);

            Assert.AreEqual(GameIdentity.Version, game.GameVersion);
            Assert.AreEqual(GameIdentity.Identifier, game.GameIdentifier);
            Assert.AreEqual(GameIdentity.Name, game.GameName);

            SaveInfo info = game.ToSaveInfo("dir/slot_01.json");
            Assert.AreEqual("slot_01", info.SaveTitle);
            Assert.AreEqual("dir/slot_01.json", info.FilePath);
            Assert.AreEqual(GameIdentity.Developer, info.GameDeveloper);
            Assert.AreEqual(GameIdentity.Name, info.GameName);
        }

        [Test]
        public void GameSnapshot_WithoutMetadata_ReportsNone()
        {
            GameSnapshot game = BuildEmptyGame(null);

            SaveInfo info = game.ToSaveInfo("test.json");

            Assert.IsNull(game.Metadata);
            Assert.IsFalse(info.TryGetMetadata(out TestSaveMetadata metadata));
            Assert.IsNull(metadata);
        }

        [Test]
        public void GameSnapshot_Metadata_IsReturnedAsStored()
        {
            var stored = new TestSaveMetadata { Title = "Chapter 1", PlaytimeSeconds = 3600 };

            GameSnapshot game = BuildEmptyGame(stored);

            SaveInfo info = game.ToSaveInfo("test.json");

            Assert.AreSame(stored, game.Metadata);
            Assert.AreSame(stored, info.GetMetadata<TestSaveMetadata>());
            Assert.IsTrue(info.TryGetMetadata(out TestSaveMetadata viaTry));
            Assert.AreSame(stored, viaTry);
        }

        [Test]
        public void GameSnapshot_Metadata_SurvivesJsonRoundTrip()
        {
            var stored = new TestSaveMetadata { Title = "Chapter 1", PlaytimeSeconds = 3600 };

            string json = JsonSaveSerializer.ToJson(BuildEmptyGame(stored));
            GameSnapshot restored = JsonSaveSerializer.FromJson<GameSnapshot>(json);

            // The concrete metadata type must come back, not just a bag of fields.
            Assert.IsInstanceOf<TestSaveMetadata>(restored.Metadata);

            TestSaveMetadata metadata = restored.ToSaveInfo("test.json").GetMetadata<TestSaveMetadata>();
            Assert.AreEqual("Chapter 1", metadata.Title);
            Assert.AreEqual(3600, metadata.PlaytimeSeconds);
        }

        [Test]
        public void GameSnapshot_GetMetadata_OfAnotherType_Throws()
        {
            GameSnapshot game = BuildEmptyGame(new TestSaveMetadata());

            SaveInfo info = game.ToSaveInfo("test.json");

            Assert.Throws<InvalidCastException>(() => info.GetMetadata<string>());
        }

        [Test]
        public void GameSnapshot_TryGetMetadata_OfAnotherType_ReturnsFalse()
        {
            GameSnapshot game = BuildEmptyGame(new TestSaveMetadata());

            SaveInfo info = game.ToSaveInfo("test.json");

            Assert.IsFalse(info.TryGetMetadata(out string metadata));
            Assert.IsNull(metadata);
        }

        [Test]
        public void GameSnapshot_PolymorphicTypesAreStoredByNamespaceAndClass()
        {
            // Unity stores [SerializeReference] types by assembly + namespace + class name.
            // Moving or renaming these types makes every existing save unreadable.
            string json = JsonSaveSerializer.ToJson(BuildSampleGame(), false);

            StringAssert.Contains("ValueSnapshot", json);
            StringAssert.Contains("CollectionSnapshot", json);
            StringAssert.Contains("DictionarySnapshot", json);
            StringAssert.Contains("QuietNoize.SaveKit.Internal.Data", json);

            Assert.AreEqual("QuietNoize.SaveKit", typeof(ValueSnapshot).Assembly.GetName().Name);
        }
    }
}
