namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Data;
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections;
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using UnityEngine.TestTools;
    using Object = UnityEngine.Object;

    /// <summary>
    /// A tombstone is what keeps a destroyed object destroyed after the next load.
    /// </summary>
    internal sealed class TombstoneTests : SaveKitPlayModeTestBase
    {
        private static TombstoneSaveHandler FindTombstone(string id)
        {
            if (!IdentifierBase.TryGetIdentifierById<IdentifierBase>(id, out IdentifierBase identifier))
                return null;

            return identifier.GetComponent<TombstoneSaveHandler>();
        }

        // ---- Created when a save object is destroyed -------------------------------

        [UnityTest]
        public IEnumerator DestroyingSaveObject_LeavesTombstoneUnderTheSameId()
        {
            string name = SaveKitTestUtil.UniqueName("Door");
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(name, 4, out _);
            string id = handler.GetComponent<IdentifierBase>().Id;
            Assert.AreEqual(name, id);

            Object.Destroy(handler.gameObject);
            yield return null;

            Assert.IsTrue(
                IdentifierBase.TryGetIdentifierById<IdentifierBase>(id, out IdentifierBase identifier),
                "The id must still be registered after the object is destroyed."
            );

            Assert.IsNotNull(identifier.GetComponent<TombstoneSaveHandler>(), "Expected a tombstone.");
            Assert.IsNull(
                identifier.GetComponent<GameObjectSaveHandler>(),
                "The old save handler must be gone."
            );
        }

        [UnityTest]
        public IEnumerator DestroyingSaveObject_WithGuidIdentifier_KeepsTheSameGuid()
        {
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(
                SaveKitTestUtil.UniqueName("GuidDoor"),
                0,
                out _,
                typeof(GuidIdentifier)
            );

            string id = handler.GetComponent<IdentifierBase>().Id;
            Assert.IsTrue(Guid.TryParse(id, out _));

            Object.Destroy(handler.gameObject);
            yield return null;

            TombstoneSaveHandler tombstone = FindTombstone(id);
            Assert.IsNotNull(tombstone);
            Assert.IsTrue(tombstone.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.AreEqual(id, snapshot.Id);
        }

        [UnityTest]
        public IEnumerator Tombstone_Snapshot_IsMarkedDestroyed()
        {
            string name = SaveKitTestUtil.UniqueName("Door");
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(name, 4, out _);

            Object.Destroy(handler.gameObject);
            yield return null;

            TombstoneSaveHandler tombstone = FindTombstone(name);
            Assert.IsNotNull(tombstone);

            Assert.IsTrue(tombstone.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.AreEqual(name, snapshot.Id);
            Assert.IsTrue(snapshot.IsDestroyed);
            Assert.IsFalse(snapshot.IsEnabled);
            Assert.AreEqual(4, snapshot.Order);
            Assert.That(snapshot.Name, Is.Null.Or.Empty);
            Assert.That(snapshot.PrefabPath, Is.Null.Or.Empty);
            Assert.That(snapshot.ComponentSnapshots, Is.Null.Or.Empty);
        }

        [UnityTest]
        public IEnumerator Tombstone_IsHiddenFromTheHierarchy()
        {
            string name = SaveKitTestUtil.UniqueName("Door");
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(name, 0, out _);

            Object.Destroy(handler.gameObject);
            yield return null;

            TombstoneSaveHandler tombstone = FindTombstone(name);

            Assert.IsNotNull(tombstone);
            Assert.AreNotEqual(
                HideFlags.None,
                tombstone.gameObject.hideFlags & HideFlags.HideInHierarchy
            );
        }

        // ---- Survives saving -------------------------------------------------------

        [UnityTest]
        public IEnumerator Tombstone_Snapshot_StaysDestroyedAfterJsonRoundTrip()
        {
            string name = SaveKitTestUtil.UniqueName("Door");
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(name, 6, out _);

            Object.Destroy(handler.gameObject);
            yield return null;

            Assert.IsTrue(FindTombstone(name).TryGetSnapshot(out GameObjectSnapshot snapshot));

            var game = new GameSnapshot(
                "test_save",
                new[] { "Level1" },
                new[] { new SceneSnapshot("Level1", new[] { snapshot }) },
                null
            );

            string json = JsonSaveSerializer.ToJson(game);
            GameSnapshot restored = JsonSaveSerializer.FromJson<GameSnapshot>(json);

            GameObjectSnapshot restoredObject = restored.SceneSnapshots[0].GameObjectSnapshots[0];
            Assert.AreEqual(name, restoredObject.Id);
            Assert.IsTrue(restoredObject.IsDestroyed);
            Assert.AreEqual(6, restoredObject.Order);
        }

        // ---- The factory used when loading a save that contains destroyed objects --

        [UnityTest]
        public IEnumerator Create_RegistersTombstoneUnderTheGivenId()
        {
            string id = SaveKitTestUtil.UniqueName("Gone");

            TombstoneSaveHandler tombstone = TombstoneSaveHandler.Create(typeof(StringIdentifier), id, 3, SceneManager.GetActiveScene().name);
            Track(tombstone.gameObject);

            Assert.AreSame(tombstone, FindTombstone(id));
            Assert.AreEqual(id + "_Tombstone", tombstone.gameObject.name);
            Assert.AreEqual(3, tombstone.Order);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Create_WithGuidIdentifier_UsesTheGivenGuid()
        {
            string id = Guid.NewGuid().ToString("D");

            TombstoneSaveHandler tombstone = TombstoneSaveHandler.Create(typeof(GuidIdentifier), id, 0, SceneManager.GetActiveScene().name);
            Track(tombstone.gameObject);

            Assert.AreSame(tombstone, FindTombstone(id));
            Assert.IsTrue(tombstone.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.AreEqual(id, snapshot.Id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Create_ForARegularScene_StaysInThatScene()
        {
            string id = SaveKitTestUtil.UniqueName("Gone");
            Scene scene = SceneManager.GetActiveScene();

            TombstoneSaveHandler tombstone = TombstoneSaveHandler.Create(typeof(StringIdentifier), id, 0, scene.name);
            Track(tombstone.gameObject);
            yield return null;

            Assert.AreEqual(scene, tombstone.gameObject.scene);
        }

        [UnityTest]
        public IEnumerator Create_ForDontDestroyOnLoad_MovesTheTombstoneThere()
        {
            // The tombstone of an object that lived in DontDestroyOnLoad must live there too,
            // or it would be thrown away together with the next scene.
            string id = SaveKitTestUtil.UniqueName("Gone");

            TombstoneSaveHandler tombstone = TombstoneSaveHandler.Create(typeof(StringIdentifier), id, 0, "DontDestroyOnLoad");
            Track(tombstone.gameObject);
            yield return null;

            Assert.AreEqual("DontDestroyOnLoad", tombstone.gameObject.scene.name);
            Assert.AreSame(tombstone, FindTombstone(id));
        }

        [UnityTest]
        public IEnumerator Create_ThenDestroy_UnregistersTheId()
        {
            string id = SaveKitTestUtil.UniqueName("Gone");
            TombstoneSaveHandler tombstone = TombstoneSaveHandler.Create(typeof(StringIdentifier), id, 0, SceneManager.GetActiveScene().name);

            Object.Destroy(tombstone.gameObject);
            yield return null;

            Assert.IsNull(FindTombstone(id));
        }
    }
}
