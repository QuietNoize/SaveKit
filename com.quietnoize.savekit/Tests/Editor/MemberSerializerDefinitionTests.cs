namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Serialization;
    using System;
    using System.Linq;
    using UnityEngine;

    /// <summary>
    /// Covers which fields SaveKit offers in the Inspector for a component.
    /// </summary>
    internal sealed class MemberSerializerDefinitionTests
    {
        private GameObject m_go;

        [SetUp]
        public void SetUp()
        {
            m_go = new GameObject("MemberSerializerDefinitionTests");
        }

        [TearDown]
        public void TearDown()
        {
            if (m_go != null)
                UnityEngine.Object.DestroyImmediate(m_go);
        }

        private string[] DiscoverNames<T>() where T : Component
        {
            var component = m_go.AddComponent<T>();

            return MemberSerializerDefinition
                .GetDefaultMembers(component)
                .Select(member => member.Name)
                .ToArray();
        }

        [TestCase("Health")]
        [TestCase("Label")]
        [TestCase("Target")]
        [TestCase("Mood")]
        [TestCase("Bonus")]
        [TestCase("Inventory")]
        [TestCase("Numbers")]
        [TestCase("Scores")]
        [TestCase("Stats")]
        public void PublicFields_AreOffered(string fieldName)
        {
            CollectionAssert.Contains(DiscoverNames<SaveKitTestBehaviour>(), fieldName);
        }

        [Test]
        public void PrivateSerializeField_IsOffered()
        {
            CollectionAssert.Contains(DiscoverNames<SaveKitTestBehaviour>(), "m_secret");
        }

        [TestCase("m_saveableSecret")]
        [TestCase("m_saveableDict")]
        public void PrivateSaveableMember_IsOffered(string fieldName)
        {
            CollectionAssert.Contains(DiscoverNames<SaveKitTestBehaviour>(), fieldName);
        }

        [TestCase("Transient")]       // [NonSerialized]
        [TestCase("ReadOnlyField")]   // readonly
        [TestCase("Constant")]        // const
        [TestCase("StaticField")]     // static
        [TestCase("m_notSerialized")] // private without [SerializeField]
        [TestCase("PropertyValue")]   // properties are never offered
        [TestCase("UnsupportedDict")] // dictionary with non-serializable value type
        public void NonSerializableMembers_AreNotOffered(string memberName)
        {
            CollectionAssert.DoesNotContain(DiscoverNames<SaveKitTestBehaviour>(), memberName);
        }

        [Test]
        public void AutoPropertyBackingFields_AreNotOffered()
        {
            string[] names = DiscoverNames<SaveKitTestBehaviour>();

            Assert.IsFalse(names.Any(name => name.Contains("k__BackingField")));
        }

        [Test]
        public void BaseClassFields_AreOffered_ForDerivedComponent()
        {
            string[] names = DiscoverNames<SaveKitTestDerivedBehaviour>();

            CollectionAssert.Contains(names, "DerivedField");
            CollectionAssert.Contains(names, "Health");
            CollectionAssert.Contains(names, "m_secret");
        }

        [Test]
        public void DiscoveredMembers_AreNotSelectedByDefault()
        {
            var component = m_go.AddComponent<SaveKitTestBehaviour>();

            var members = MemberSerializerDefinition.GetDefaultMembers(component);

            Assert.IsNotEmpty(members);
            Assert.IsTrue(members.All(member => !member.IsSelected));
        }

        [Test]
        public void DiscoveredMembers_KnowTheirType()
        {
            var component = m_go.AddComponent<SaveKitTestBehaviour>();

            var members = MemberSerializerDefinition.GetDefaultMembers(component);

            Assert.AreEqual(typeof(int), members.First(m => m.Name == "Health").MemberType);
            Assert.AreEqual(typeof(Vector3), members.First(m => m.Name == "Target").MemberType);
        }

        [Test]
        public void SetSelected_TogglesSelection()
        {
            var member = new MemberSerializerDefinition("Health", typeof(int));

            member.SetSelected(true);
            Assert.IsTrue(member.IsSelected);

            member.SetSelected(false);
            Assert.IsFalse(member.IsSelected);
        }

        [Test]
        public void Constructor_CanPreselectMember()
        {
            var member = new MemberSerializerDefinition("Health", typeof(int), true);

            Assert.IsTrue(member.IsSelected);
        }

        [Test]
        public void GetDefaultMembers_NullComponent_Throws()
        {
            Assert.Throws<ArgumentNullException>(() =>
                MemberSerializerDefinition.GetDefaultMembers(null));
        }
    }
}
