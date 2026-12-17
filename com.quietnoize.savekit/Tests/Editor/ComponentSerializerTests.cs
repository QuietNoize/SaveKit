namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Linq;
    using UnityEngine;
    using UnityEngine.TestTools.Utils;

    internal sealed class ComponentSerializerTests
    {
        private GameObject m_go;
        private SaveKitTestBehaviour m_behaviour;

        [SetUp]
        public void SetUp()
        {
            m_go = new GameObject("ComponentSerializerTests");
            m_behaviour = m_go.AddComponent<SaveKitTestBehaviour>();
        }

        [TearDown]
        public void TearDown()
        {
            if (m_go != null)
                UnityEngine.Object.DestroyImmediate(m_go);
        }

        private static ComponentSerializer CreateSerializer<T>(
            T component,
            uint localNumber = 0,
            params string[] members)
            where T : Component
        {
            return SaveKitTestUtil
                .CreateDefinition(component, localNumber, members)
                .ToSerializer();
        }

        private static string[] MemberNames(ComponentSnapshot snapshot)
        {
            return snapshot.Members.Select(member => member.Name).ToArray();
        }

        // ---- Transform (built-in definition) ---------------------------------------

        [Test]
        public void Transform_OnlyChangedMembersAreSaved()
        {
            ComponentSerializer serializer = CreateSerializer(m_go.transform);
            serializer.OnAwake();

            m_go.transform.localPosition = new Vector3(4f, 5f, 6f);

            ComponentSnapshot snapshot = serializer.ToSnapshot(true);

            CollectionAssert.AreEqual(new[] { "localPosition" }, MemberNames(snapshot));
        }

        [Test]
        public void Transform_PositionRotationScale_AreRestored()
        {
            ComponentSerializer serializer = CreateSerializer(m_go.transform);
            serializer.OnAwake();

            var position = new Vector3(4f, 5f, 6f);
            var rotation = Quaternion.Euler(10f, 20f, 30f);
            var scale = new Vector3(2f, 2f, 2f);

            m_go.transform.localPosition = position;
            m_go.transform.localRotation = rotation;
            m_go.transform.localScale = scale;

            ComponentSnapshot snapshot = serializer.ToSnapshot(true);

            m_go.transform.localPosition = Vector3.zero;
            m_go.transform.localRotation = Quaternion.identity;
            m_go.transform.localScale = Vector3.one;

            serializer.ApplySnapshot(snapshot);

            var vectors = new Vector3EqualityComparer(0.0001f);
            var quaternions = new QuaternionEqualityComparer(0.0001f);

            Assert.That(m_go.transform.localPosition, Is.EqualTo(position).Using(vectors));
            Assert.That(m_go.transform.localRotation, Is.EqualTo(rotation).Using(quaternions));
            Assert.That(m_go.transform.localScale, Is.EqualTo(scale).Using(vectors));
        }

        // ---- MonoBehaviour (default definition) ------------------------------------

        [Test]
        public void OnlySelectedMembers_AreSaved()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health", "Label");
            serializer.OnAwake();

            m_behaviour.Health = 1;
            m_behaviour.Label = "changed";
            m_behaviour.Speed = 99f; // not selected

            CollectionAssert.AreEquivalent(
                new[] { "Health", "Label" },
                MemberNames(serializer.ToSnapshot(true))
            );
        }

        [Test]
        public void UnchangedMembers_AreNotSaved()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health", "Label");
            serializer.OnAwake();

            m_behaviour.Health = 1;

            CollectionAssert.AreEqual(
                new[] { "Health" },
                MemberNames(serializer.ToSnapshot(true))
            );
        }

        [Test]
        public void Snapshot_CarriesTypeAndLocalNumber()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 3, "Health");

            ComponentSnapshot snapshot = serializer.ToSnapshot(false);

            Assert.AreEqual(typeof(SaveKitTestBehaviour).FullName, snapshot.Type);
            Assert.AreEqual(3u, snapshot.LocalNumber);
            Assert.AreEqual(3u, serializer.LocalNumber);
            Assert.AreEqual(typeof(SaveKitTestBehaviour), serializer.ComponentType);
        }

        [Test]
        public void ApplySnapshot_RestoresValues()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health", "Label");
            serializer.OnAwake();

            m_behaviour.Health = 12;
            m_behaviour.Label = "saved";
            ComponentSnapshot snapshot = serializer.ToSnapshot(true);

            m_behaviour.Health = 0;
            m_behaviour.Label = "garbage";

            serializer.ApplySnapshot(snapshot);

            Assert.AreEqual(12, m_behaviour.Health);
            Assert.AreEqual("saved", m_behaviour.Label);
        }

        [Test]
        public void ApplySnapshot_RestoresEnabledState()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health");

            m_behaviour.enabled = false;
            ComponentSnapshot snapshot = serializer.ToSnapshot(false);
            Assert.IsFalse(snapshot.IsEnabled);

            m_behaviour.enabled = true;
            serializer.ApplySnapshot(snapshot);

            Assert.IsFalse(m_behaviour.enabled);
        }

        [Test]
        public void ApplySnapshot_ReEnablesComponent_WhenSavedAsEnabled()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health");

            ComponentSnapshot snapshot = serializer.ToSnapshot(false);
            Assert.IsTrue(snapshot.IsEnabled);

            m_behaviour.enabled = false;
            serializer.ApplySnapshot(snapshot);

            Assert.IsTrue(m_behaviour.enabled);
        }

        [Test]
        public void ApplySnapshot_FromDifferentComponentType_Throws()
        {
            ComponentSnapshot transformSnapshot = CreateSerializer(m_go.transform).ToSnapshot(false);
            ComponentSerializer behaviourSerializer = CreateSerializer(m_behaviour, 0, "Health");

            Assert.Throws<InvalidOperationException>(() =>
                behaviourSerializer.ApplySnapshot(transformSnapshot));
        }

        // ---- Swapping the target component (used for re-created objects) -----------

        [Test]
        public void OverrideComponent_Null_Throws()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health");

            Assert.Throws<ArgumentNullException>(() => serializer.OverrideComponent(null));
        }

        [Test]
        public void OverrideComponent_WrongType_Throws()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health");

            Assert.Throws<InvalidOperationException>(() =>
                serializer.OverrideComponent(m_go.transform));
        }

        [Test]
        public void OverrideComponent_RedirectsReadsAndWrites()
        {
            var otherGo = new GameObject("ComponentSerializerTests_Other");

            try
            {
                var other = otherGo.AddComponent<SaveKitTestBehaviour>();
                other.Health = 7;

                ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health");
                serializer.OnAwake();
                serializer.OverrideComponent(other);

                ComponentSnapshot snapshot = serializer.ToSnapshot(false);
                Assert.AreEqual(7, snapshot.Members.Single(m => m.Name == "Health").Value);

                serializer.ApplySnapshot(snapshot);
                Assert.AreEqual(7, other.Health);
                Assert.AreEqual(100, m_behaviour.Health, "The original component must be left alone.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(otherGo);
            }
        }

        // ---- Hooks -----------------------------------------------------------------

        [Test]
        public void OnPreLoad_CallsIPreLoadHandler()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health");

            serializer.OnPreLoad();

            Assert.AreEqual(1, m_behaviour.PreLoadCalls);
            Assert.AreEqual(0, m_behaviour.PostLoadCalls);
        }

        [Test]
        public void OnPostLoad_CallsIPostLoadHandler()
        {
            ComponentSerializer serializer = CreateSerializer(m_behaviour, 0, "Health");

            serializer.OnPostLoad();

            Assert.AreEqual(1, m_behaviour.PostLoadCalls);
            Assert.AreEqual(0, m_behaviour.PreLoadCalls);
        }

        [Test]
        public void Hooks_OnComponentWithoutHandlerInterfaces_AreHarmless()
        {
            ComponentSerializer serializer = CreateSerializer(m_go.transform);

            Assert.DoesNotThrow(() =>
            {
                serializer.OnPreLoad();
                serializer.OnPostLoad();
            });
        }

        // ---- Construction ----------------------------------------------------------

        [Test]
        public void Constructor_NullComponent_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                new ComponentSerializer(null, 0, new MemberSerializer[0], null, null));
        }
    }
}