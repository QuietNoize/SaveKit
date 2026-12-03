namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Identification;
    using System;
    using System.Collections;
    using System.Text.RegularExpressions;
    using UnityEngine;
    using UnityEngine.TestTools;
    using Object = UnityEngine.Object;

    internal sealed class IdentifierTests : SaveKitPlayModeTestBase
    {
        // ---- StringIdentifier ------------------------------------------------------

        [UnityTest]
        public IEnumerator StringIdentifier_UsesGameObjectName()
        {
            string name = SaveKitTestUtil.UniqueName("Crate");

            var identifier = Track(new GameObject(name)).AddComponent<StringIdentifier>();

            Assert.AreEqual(name, identifier.Id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StringIdentifier_SameNames_GetNumericSuffix()
        {
            string name = SaveKitTestUtil.UniqueName("Crate");

            var first = Track(new GameObject(name)).AddComponent<StringIdentifier>();
            var second = Track(new GameObject(name)).AddComponent<StringIdentifier>();
            var third = Track(new GameObject(name)).AddComponent<StringIdentifier>();

            Assert.AreEqual(name, first.Id);
            Assert.AreEqual(name + " (1)", second.Id);
            Assert.AreEqual(name + " (2)", third.Id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator StringIdentifier_IgnoresUnityDuplicateSuffix()
        {
            string baseName = SaveKitTestUtil.UniqueName("Crate");

            var identifier = Track(new GameObject(baseName + " (3)")).AddComponent<StringIdentifier>();

            Assert.AreEqual(baseName, identifier.Id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Identifier_CanBeFoundById()
        {
            string name = SaveKitTestUtil.UniqueName("Crate");
            var identifier = Track(new GameObject(name)).AddComponent<StringIdentifier>();

            bool found = IdentifierBase.TryGetIdentifierById<StringIdentifier>(name, out var result);

            Assert.IsTrue(found);
            Assert.AreSame(identifier, result);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Identifier_UnknownId_IsNotFound()
        {
            bool found = IdentifierBase.TryGetIdentifierById<StringIdentifier>(
                SaveKitTestUtil.UniqueName("Nothing"),
                out var result
            );

            Assert.IsFalse(found);
            Assert.IsNull(result);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Identifier_IsUnregisteredWhenDestroyed()
        {
            string name = SaveKitTestUtil.UniqueName("Crate");
            var go = new GameObject(name);
            go.AddComponent<StringIdentifier>();

            Object.Destroy(go);
            yield return null;

            Assert.IsFalse(IdentifierBase.TryGetIdentifierById<StringIdentifier>(name, out _));
        }

        // ---- GuidIdentifier --------------------------------------------------------

        [UnityTest]
        public IEnumerator GuidIdentifier_GeneratesValidGuid()
        {
            var identifier = Track(new GameObject(SaveKitTestUtil.UniqueName("Guid")))
                .AddComponent<GuidIdentifier>();

            Assert.IsTrue(Guid.TryParse(identifier.Id, out Guid guid), identifier.Id);
            Assert.AreNotEqual(Guid.Empty, guid);
            Assert.AreEqual(guid.ToString("D"), identifier.Id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GuidIdentifier_TwoObjects_GetDifferentIds()
        {
            var first = Track(new GameObject(SaveKitTestUtil.UniqueName("Guid"))).AddComponent<GuidIdentifier>();
            var second = Track(new GameObject(SaveKitTestUtil.UniqueName("Guid"))).AddComponent<GuidIdentifier>();

            Assert.AreNotEqual(first.Id, second.Id);
            yield return null;
        }

        [UnityTest]
        public IEnumerator GuidIdentifier_CanBeFoundById()
        {
            var identifier = Track(new GameObject(SaveKitTestUtil.UniqueName("Guid")))
                .AddComponent<GuidIdentifier>();

            bool found = IdentifierBase.TryGetIdentifierById<GuidIdentifier>(identifier.Id, out var result);

            Assert.IsTrue(found);
            Assert.AreSame(identifier, result);
            yield return null;
        }

        // ---- OverrideId (used when SaveKit re-creates objects from a save) ---------

        [UnityTest]
        public IEnumerator OverrideId_FreeId_ReplacesTheOldOne()
        {
            string oldId = SaveKitTestUtil.UniqueName("Old");
            string newId = SaveKitTestUtil.UniqueName("New");
            var identifier = Track(new GameObject(oldId)).AddComponent<StringIdentifier>();

            identifier.OverrideId(newId);

            Assert.AreEqual(newId, identifier.Id);
            Assert.IsFalse(IdentifierBase.TryGetIdentifierById<StringIdentifier>(oldId, out _));
            Assert.IsTrue(IdentifierBase.TryGetIdentifierById<StringIdentifier>(newId, out var found));
            Assert.AreSame(identifier, found);
            yield return null;
        }

        [UnityTest]
        public IEnumerator OverrideId_TakenId_WarnsAndPicksAnotherId()
        {
            string takenId = SaveKitTestUtil.UniqueName("Taken");
            var owner = Track(new GameObject(takenId)).AddComponent<StringIdentifier>();
            var intruder = Track(new GameObject(SaveKitTestUtil.UniqueName("Intruder")))
                .AddComponent<StringIdentifier>();

            LogAssert.Expect(LogType.Warning, new Regex("Identifier collision"));

            intruder.OverrideId(takenId);

            Assert.AreEqual(takenId, owner.Id, "The existing owner must keep its id.");
            Assert.AreNotEqual(takenId, intruder.Id);
            Assert.IsTrue(IdentifierBase.TryGetIdentifierById<StringIdentifier>(takenId, out var found));
            Assert.AreSame(owner, found);
            yield return null;
        }
    }
}
