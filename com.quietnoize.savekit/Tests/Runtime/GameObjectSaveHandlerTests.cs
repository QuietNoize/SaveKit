namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Data;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using QuietNoize.SaveKit.Serialization;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.RegularExpressions;
    using UnityEngine;
    using UnityEngine.TestTools;
    using UnityEngine.TestTools.Utils;

    internal sealed class GameObjectSaveHandlerTests : SaveKitPlayModeTestBase
    {
        private GameObjectSaveHandler CreateHandler(
            string name,
            int order,
            out SaveKitTestBehaviour behaviour,
            params string[] selectedMembers)
        {
            GameObjectSaveHandler handler = SaveKitTestUtil.CreateSaveObject(
                name,
                order,
                out behaviour,
                null,
                selectedMembers
            );

            Track(handler.gameObject);
            return handler;
        }

        // ---- Snapshot content ------------------------------------------------------

        [UnityTest]
        public IEnumerator Snapshot_ContainsIdentityAndFlags()
        {
            string name = SaveKitTestUtil.UniqueName("Hero");
            GameObjectSaveHandler handler = CreateHandler(name, 5, out _, "Health");

            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));

            Assert.AreEqual(name, snapshot.Name);
            Assert.AreEqual(name, snapshot.Id);
            Assert.IsFalse(snapshot.IsDestroyed);
            Assert.IsTrue(snapshot.IsEnabled);
            Assert.AreEqual(5, snapshot.Order);
            Assert.AreEqual(1, snapshot.ComponentSnapshots.Length);
            Assert.AreEqual(
                typeof(SaveKitTestBehaviour).AssemblyQualifiedName,
                snapshot.ComponentSnapshots[0].Type
            );
            yield return null;
        }

        [UnityTest]
        public IEnumerator Snapshot_ReflectsInactiveGameObject()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out _, "Health");

            handler.gameObject.SetActive(false);

            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.IsFalse(snapshot.IsEnabled);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Snapshot_UnchangedObject_HasNoMembers()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out _, "Health", "Label");

            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.IsEmpty(snapshot.ComponentSnapshots[0].Members);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Snapshot_ChangedMember_IsIncludedWithItsValue()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour behaviour, "Health", "Label");

            behaviour.Health = 42;

            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));

            MemberSnapshotBase[] members = snapshot.ComponentSnapshots[0].Members;
            Assert.AreEqual(1, members.Length);
            Assert.AreEqual("Health", members[0].Name);
            Assert.AreEqual(42, members[0].Value);
            yield return null;
        }

        // ---- Full round trip -------------------------------------------------------

        [UnityTest]
        public IEnumerator SaveThroughJson_ThenApply_RestoresEveryKindOfMember()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"),
                1,
                out SaveKitTestBehaviour b,
                "Health", "Label", "IsAlert", "Target", "Mood", "Inventory", "Numbers", "Scores");

            // State to save
            b.Health = 42;
            b.Label = "Привет";
            b.IsAlert = true;
            b.Target = new Vector3(1f, 2f, 3f);
            b.Mood = TestMood.Angry;
            b.Inventory = new TestInventory
            {
                Gold = 250,
                Tags = new[] { "sword", "shield" },
                Anchor = new Vector3(4f, 5f, 6f)
            };
            b.Numbers = new List<int> { 7, 8, 9 };
            b.Scores = new[] { 10, 20 };

            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.AreEqual(8, snapshot.ComponentSnapshots[0].Members.Length);

            var game = new GameSnapshot(
                "test_save",
                new[] { "Level1" },
                new[] { new SceneSnapshot("Level1", new[] { snapshot }) },
                null
            );

            GameSnapshot restored = JsonSaveSerializer.FromJson<GameSnapshot>(
                JsonSaveSerializer.ToJson(game)
            );

            // Wreck the live state, as if the game had moved on since the save.
            b.Health = 0;
            b.Label = "garbage";
            b.IsAlert = false;
            b.Target = Vector3.zero;
            b.Mood = TestMood.Sleepy;
            b.Inventory = default;
            b.Numbers = new List<int> { -1 };
            b.Scores = new int[0];

            handler.ApplyComponentSnapshots(
                restored.SceneSnapshots[0].GameObjectSnapshots[0].ComponentSnapshots
            );

            var vectors = new Vector3EqualityComparer(0.0001f);

            Assert.AreEqual(42, b.Health);
            Assert.AreEqual("Привет", b.Label);
            Assert.IsTrue(b.IsAlert);
            Assert.That(b.Target, Is.EqualTo(new Vector3(1f, 2f, 3f)).Using(vectors));
            Assert.AreEqual(TestMood.Angry, b.Mood);
            Assert.AreEqual(250, b.Inventory.Gold);
            CollectionAssert.AreEqual(new[] { "sword", "shield" }, b.Inventory.Tags);
            Assert.That(b.Inventory.Anchor, Is.EqualTo(new Vector3(4f, 5f, 6f)).Using(vectors));
            CollectionAssert.AreEqual(new[] { 7, 8, 9 }, b.Numbers);
            CollectionAssert.AreEqual(new[] { 10, 20 }, b.Scores);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Apply_RestoresDisabledComponent()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour b, "Health");

            b.enabled = false;
            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));

            b.enabled = true;
            handler.ApplyComponentSnapshots(snapshot.ComponentSnapshots);

            Assert.IsFalse(b.enabled);
            yield return null;
        }

        // ---- Load hooks ------------------------------------------------------------

        [UnityTest]
        public IEnumerator Apply_CallsPreLoadBeforeAndPostLoadAfterTheValuesAreWritten()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour b, "Health");

            b.Health = 42;
            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));

            b.Health = 10;
            handler.ApplyComponentSnapshots(snapshot.ComponentSnapshots);

            Assert.AreEqual(1, b.PreLoadCalls);
            Assert.AreEqual(1, b.PostLoadCalls);
            Assert.AreEqual(10, b.HealthAtPreLoad, "OnPreLoad must run before values are restored.");
            Assert.AreEqual(42, b.HealthAtPostLoad, "OnPostLoad must run after values are restored.");
            yield return null;
        }

        // ---- Two components of the same type ---------------------------------------

        [UnityTest]
        public IEnumerator TwoComponentsOfTheSameType_AreRestoredByLocalNumber()
        {
            GameObject go = Track(SaveKitTestUtil.BeginSaveObject(SaveKitTestUtil.UniqueName("Twins")));

            var first = go.AddComponent<SaveKitTestBehaviour>();
            var second = go.AddComponent<SaveKitTestBehaviour>();

            GameObjectSaveHandler handler = SaveKitTestUtil.FinishSaveObject(
                go,
                0,
                SaveKitTestUtil.CreateDefinition(first, 0, "Health"),
                SaveKitTestUtil.CreateDefinition(second, 1, "Health")
            );

            first.Health = 11;
            second.Health = 22;

            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.AreEqual(2, snapshot.ComponentSnapshots.Length);
            Assert.AreEqual(0u, snapshot.ComponentSnapshots[0].LocalNumber);
            Assert.AreEqual(1u, snapshot.ComponentSnapshots[1].LocalNumber);

            first.Health = 0;
            second.Health = 0;

            handler.ApplyComponentSnapshots(snapshot.ComponentSnapshots);

            Assert.AreEqual(11, first.Health);
            Assert.AreEqual(22, second.Health);
            yield return null;
        }

        // ---- Components that went missing ------------------------------------------

        [UnityTest]
        public IEnumerator Apply_ComponentThatWasRemoved_IsAddedBackAndRestored()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour b, "Health");

            b.Health = 42;
            Assert.IsTrue(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));

            UnityEngine.Object.Destroy(b);
            yield return null;
            Assert.IsNull(handler.GetComponent<SaveKitTestBehaviour>());

            handler.ApplyComponentSnapshots(snapshot.ComponentSnapshots);

            var restored = handler.GetComponent<SaveKitTestBehaviour>();
            Assert.IsNotNull(restored, "The missing component must be added back.");
            Assert.AreEqual(42, restored.Health);
        }

        [UnityTest]
        public IEnumerator Apply_WithoutSnapshots_WarnsAndChangesNothing()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour b, "Health");

            LogAssert.Expect(LogType.Warning, new Regex("No component snapshots"));
            handler.ApplyComponentSnapshots(null);

            LogAssert.Expect(LogType.Warning, new Regex("No component snapshots"));
            handler.ApplyComponentSnapshots(Array.Empty<ComponentSnapshot>());

            Assert.AreEqual(100, b.Health);
            yield return null;
        }

        // ---- Missing identifier ----------------------------------------------------

        [UnityTest]
        public IEnumerator Snapshot_WithoutIdentifier_FailsWithAnError()
        {
            var go = new GameObject(SaveKitTestUtil.UniqueName("NoId"));
            var handler = go.AddComponent<GameObjectSaveHandler>();

            LogAssert.Expect(LogType.Error, new Regex("missing identifier"));

            Assert.IsFalse(handler.TryGetSnapshot(out GameObjectSnapshot snapshot));
            Assert.IsNull(snapshot.Id);

            // Destroying it cannot leave a tombstone either, because there is no id to keep.
            LogAssert.Expect(LogType.Error, new Regex("Cannot create tombstone"));
            UnityEngine.Object.Destroy(go);
            yield return null;
        }

        // ---- Old saves that no longer match the code -------------------------------

        [UnityTest]
        public IEnumerator Apply_ComponentTypeThatNoLongerExists_WarnsAndContinues()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour b, "Health");

            var stale = new ComponentSnapshot(
                "Gone.Namespace.GoneComponent, GoneAssembly",
                0u,
                true,
                new MemberSnapshotBase[0]
            );

            LogAssert.Expect(LogType.Warning, new Regex("could not be found"));

            Assert.DoesNotThrow(() => handler.ApplyComponentSnapshots(new[] { stale }));
            Assert.AreEqual(100, b.Health);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Apply_ComponentThatIsNotRegisteredForSaving_WarnsAndContinues()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour b, "Health");

            // Local number 9 was never registered on this handler.
            var unregistered = new ComponentSnapshot(
                typeof(SaveKitTestBehaviour).AssemblyQualifiedName,
                9u,
                true,
                new MemberSnapshotBase[0]
            );

            LogAssert.Expect(LogType.Warning, new Regex("not registered for saving"));

            Assert.DoesNotThrow(() => handler.ApplyComponentSnapshots(new[] { unregistered }));
            Assert.AreEqual(100, b.Health);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Apply_SnapshotMemberWithNoMatchingSerializer_IsSkipped_AndTheRestIsRestored()
        {
            GameObjectSaveHandler handler = CreateHandler(
                SaveKitTestUtil.UniqueName("Hero"), 0, out SaveKitTestBehaviour b, "Health", "Label");

            var members = new MemberSnapshotBase[]
            {
                new ValueSnapshot("RenamedLongAgo", typeof(int).AssemblyQualifiedName, 5),
                new ValueSnapshot("Health", typeof(int).AssemblyQualifiedName, 42)
            };

            var snapshot = new ComponentSnapshot(
                typeof(SaveKitTestBehaviour).AssemblyQualifiedName, 0u, true, members);

            // A snapshot member with no matching serializer (for example the field was
            // deselected or renamed) is skipped, and the remaining members are still applied.
            handler.ApplyComponentSnapshots(new[] { snapshot });

            Assert.AreEqual(42, b.Health);
            yield return null;
        }
    }
}
