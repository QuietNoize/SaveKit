namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.Serialization;
    using QuietNoize.SaveKit.Serialization;
    using System.Linq;
    using System.Reflection;
    using UnityEngine;

    /// <summary>
    /// Covers how a component gets its serializer definition: built-in and custom
    /// definitions, which components are supported and which are rejected.
    /// </summary>
    internal sealed class ComponentSerializerDefinitionTests
    {
        private GameObject m_go;

        [SetUp]
        public void SetUp()
        {
            m_go = new GameObject("ComponentSerializerDefinitionTests");
        }

        [TearDown]
        public void TearDown()
        {
            if (m_go != null)
                Object.DestroyImmediate(m_go);
        }

        private static MemberSerializerDefinition[] MembersOf(ComponentSerializerDefinition definition)
        {
            FieldInfo field = typeof(ComponentSerializerDefinition)
                .GetField("m_members", BindingFlags.Instance | BindingFlags.NonPublic);

            return (MemberSerializerDefinition[])field.GetValue(definition);
        }

        // ---- CanCreate -------------------------------------------------------------

        [Test]
        public void CanCreate_MonoBehaviour_IsTrue()
        {
            Assert.IsTrue(ComponentSerializerDefinition<SaveKitTestBehaviour>.CanCreate());
        }

        [Test]
        public void CanCreate_ComponentWithBuiltInDefinition_IsTrue()
        {
            Assert.IsTrue(ComponentSerializerDefinition<Transform>.CanCreate());
        }

        [Test]
        public void CanCreate_NativeComponentWithoutDefinition_IsFalse()
        {
            Assert.IsFalse(ComponentSerializerDefinition<BoxCollider>.CanCreate());
        }

        // ---- TryCreate -------------------------------------------------------------

        [Test]
        public void TryCreate_ComponentOfExactType_Succeeds()
        {
            var component = m_go.AddComponent<SaveKitTestBehaviour>();

            bool created = ComponentSerializerDefinition<SaveKitTestBehaviour>.TryCreate(
                component,
                5,
                out ComponentSerializerDefinition<SaveKitTestBehaviour> definition
            );

            Assert.IsTrue(created);
            Assert.IsNotNull(definition);

            ComponentSerializer serializer = definition.ToSerializer();
            Assert.AreEqual(typeof(SaveKitTestBehaviour), serializer.ComponentType);
            Assert.AreEqual(5u, serializer.LocalNumber);
        }

        [Test]
        public void TryCreate_DerivedComponent_IsRejected()
        {
            // The definition is bound to the exact component type, so a derived
            // component needs a definition of its own.
            var derived = m_go.AddComponent<SaveKitTestDerivedBehaviour>();

            bool created = ComponentSerializerDefinition<SaveKitTestBehaviour>.TryCreate(
                derived,
                0,
                out ComponentSerializerDefinition<SaveKitTestBehaviour> definition
            );

            Assert.IsFalse(created);
            Assert.IsNull(definition);
        }

        [Test]
        public void TryCreate_NullComponent_IsRejected()
        {
            bool created = ComponentSerializerDefinition<SaveKitTestBehaviour>.TryCreate(
                null,
                0,
                out ComponentSerializerDefinition<SaveKitTestBehaviour> definition
            );

            Assert.IsFalse(created);
            Assert.IsNull(definition);
        }

        [Test]
        public void TryCreate_NativeComponentWithoutDefinition_IsRejected()
        {
            var collider = m_go.AddComponent<BoxCollider>();

            bool created = ComponentSerializerDefinition<BoxCollider>.TryCreate(
                collider,
                0,
                out ComponentSerializerDefinition<BoxCollider> definition
            );

            Assert.IsFalse(created);
            Assert.IsNull(definition);
        }

        // ---- Custom definitions ----------------------------------------------------

        [Test]
        public void CustomDefinition_IsFoundAndLimitsTheOfferedMembers()
        {
            var behaviour = m_go.AddComponent<SaveKitTestCustomBehaviour>();

            ComponentSerializerDefinition definition = SaveKitTestUtil.CreateDefinition(behaviour);

            Assert.IsInstanceOf<SaveKitTestCustomDefinition>(definition);
            CollectionAssert.AreEqual(
                new[] { "Value" },
                MembersOf(definition).Select(member => member.Name).ToArray()
            );
        }

        [Test]
        public void CustomDefinition_MembersItDoesNotOffer_AreNeverSaved()
        {
            var behaviour = m_go.AddComponent<SaveKitTestCustomBehaviour>();

            ComponentSerializer serializer = SaveKitTestUtil
                .CreateDefinition(behaviour)
                .ToSerializer();
            serializer.OnAwake();

            behaviour.Value = 10;
            behaviour.Hidden = 20;

            CollectionAssert.AreEqual(
                new[] { "Value" },
                serializer.ToSnapshot(true).Members.Select(member => member.Name).ToArray()
            );
        }

        // ---- ToSerializer ----------------------------------------------------------

        [Test]
        public void ToSerializer_AfterTheComponentWasDestroyed_ReturnsNull()
        {
            var behaviour = m_go.AddComponent<SaveKitTestBehaviour>();
            ComponentSerializerDefinition definition = SaveKitTestUtil.CreateDefinition(behaviour);

            Object.DestroyImmediate(behaviour);

            Assert.IsNull(definition.ToSerializer());
        }

        // ---- RefreshMembers (editor only) ------------------------------------------

        [Test]
        public void RefreshMembers_KeepsSelectionOfMembersThatStillExist()
        {
            var behaviour = m_go.AddComponent<SaveKitTestBehaviour>();
            ComponentSerializerDefinition definition =
                SaveKitTestUtil.CreateDefinition(behaviour, 0, "Health");

            definition.RefreshMembers();

            MemberSerializerDefinition[] members = MembersOf(definition);
            Assert.IsTrue(members.Single(member => member.Name == "Health").IsSelected);
            Assert.IsFalse(members.Single(member => member.Name == "Label").IsSelected);
        }
    }
}