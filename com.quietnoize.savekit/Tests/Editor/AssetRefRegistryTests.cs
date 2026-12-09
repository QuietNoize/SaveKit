namespace QuietNoize.SaveKit.Tests
{
    using NUnit.Framework;
    using QuietNoize.SaveKit.Internal.ReferenceManagement;
    using System;
    using System.Collections.Generic;
    using UnityEditor;
    using UnityEngine;

    internal sealed class AssetRefRegistryTests
    {
        private sealed class CustomTestAsset : ScriptableObject { }

        private AssetRefRegistry m_registry;
        private readonly List<UnityEngine.Object> m_createdObjects = new();

        [SetUp]
        public void SetUp()
        {
            m_registry = ScriptableObject.CreateInstance<AssetRefRegistry>();
            m_registry.Init();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object obj in m_createdObjects)
            {
                if (obj != null)
                    UnityEngine.Object.DestroyImmediate(obj);
            }

            m_createdObjects.Clear();

            if (m_registry != null)
                UnityEngine.Object.DestroyImmediate(m_registry);
        }

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            m_createdObjects.Add(obj);
            return obj;
        }

        private void SetEnabledTypes(SupportedAssetTypes types)
        {
            var serialized = new SerializedObject(m_registry);
            serialized.FindProperty("m_enabledTypes").intValue = (int)types;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void IsSupportedType_Null_ReturnsFalse()
        {
            Assert.IsFalse(m_registry.IsSupportedType(null));
        }

        [Test]
        public void IsSupportedType_NoneEnabled_ReturnsFalseForEverything()
        {
            SetEnabledTypes(SupportedAssetTypes.None);

            Assert.IsFalse(m_registry.IsSupportedType(typeof(GameObject)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(CustomTestAsset)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(Material)));
        }

        [Test]
        public void IsSupportedType_DefaultFlags_SupportsPrefabsAndCustomScriptableObjects()
        {
            Assert.IsTrue(m_registry.IsSupportedType(typeof(GameObject)));
            Assert.IsTrue(m_registry.IsSupportedType(typeof(CustomTestAsset)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(Material)));
        }

        [Test]
        public void IsSupportedType_ExcludedTypes_AlwaysRejectedEvenWhenAllEnabled()
        {
            SetEnabledTypes(SupportedAssetTypes.All);

            Assert.IsFalse(m_registry.IsSupportedType(typeof(MonoScript)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(TextAsset)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(DefaultAsset)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(SceneAsset)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(AssetRefRegistry)));
        }

        [Test]
        public void IsSupportedType_SpecificFlags_EnableMatchingUnityAssetTypes()
        {
            SetEnabledTypes(SupportedAssetTypes.Materials | SupportedAssetTypes.AudioClips);

            Assert.IsTrue(m_registry.IsSupportedType(typeof(Material)));
            Assert.IsTrue(m_registry.IsSupportedType(typeof(AudioClip)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(GameObject)));
            Assert.IsFalse(m_registry.IsSupportedType(typeof(Texture2D)));
        }

        [Test]
        public void Add_NullAsset_ReturnsFalse()
        {
            Assert.IsFalse(m_registry.Add(null));
        }

        [Test]
        public void Add_UnsupportedAsset_ReturnsFalse()
        {
            var shader = Shader.Find("Hidden/InternalErrorShader");
            if (shader == null)
                Assert.Ignore("Built-in shader not available.");

            Assert.IsFalse(m_registry.Add(shader));
        }

        [Test]
        public void Add_SupportedAsset_RegistersKeyAndAllowsRoundTripLookup()
        {
            CustomTestAsset asset = Track(ScriptableObject.CreateInstance<CustomTestAsset>());

            Assert.IsTrue(m_registry.Add(asset));
            Assert.IsTrue(m_registry.TryGetKey(asset, out string key));
            Assert.IsFalse(string.IsNullOrEmpty(key));
            Assert.IsTrue(m_registry.TryGetValue(key, out UnityEngine.Object resolved));
            Assert.AreSame(asset, resolved);
        }

        [Test]
        public void Add_SameAssetTwice_ReturnsFalseSecondTime()
        {
            CustomTestAsset asset = Track(ScriptableObject.CreateInstance<CustomTestAsset>());

            Assert.IsTrue(m_registry.Add(asset));
            Assert.IsFalse(m_registry.Add(asset));
        }

        [Test]
        public void GetOrAddKey_NewAsset_AddsAndReturnsStableKey()
        {
            CustomTestAsset asset = Track(ScriptableObject.CreateInstance<CustomTestAsset>());

            string firstKey = m_registry.GetOrAddKey(asset);
            string secondKey = m_registry.GetOrAddKey(asset);

            Assert.IsFalse(string.IsNullOrEmpty(firstKey));
            Assert.AreEqual(firstKey, secondKey);
        }

        [Test]
        public void GetOrAddKey_NullOrUnsupported_ReturnsNull()
        {
            Assert.IsNull(m_registry.GetOrAddKey(null));

            var textAsset = Track(new TextAsset("ignored"));
            SetEnabledTypes(SupportedAssetTypes.All);
            Assert.IsNull(m_registry.GetOrAddKey(textAsset));
        }

        [Test]
        public void TryGetKey_NullOrUnregistered_ReturnsFalse()
        {
            CustomTestAsset asset = Track(ScriptableObject.CreateInstance<CustomTestAsset>());

            Assert.IsFalse(m_registry.TryGetKey(null, out _));
            Assert.IsFalse(m_registry.TryGetKey(asset, out _));
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("non-existent-guid")]
        public void TryGetValue_InvalidOrUnknownKey_ReturnsFalse(string key)
        {
            Assert.IsFalse(m_registry.TryGetValue(key, out UnityEngine.Object asset));
            Assert.IsNull(asset);
        }

        [Test]
        public void RemoveMissing_RemovesDestroyedAssetsAndInvalidatesCache()
        {
            CustomTestAsset doomed = ScriptableObject.CreateInstance<CustomTestAsset>();
            CustomTestAsset survivor = Track(ScriptableObject.CreateInstance<CustomTestAsset>());

            string doomedKey = m_registry.GetOrAddKey(doomed);
            string survivorKey = m_registry.GetOrAddKey(survivor);

            UnityEngine.Object.DestroyImmediate(doomed);

            Assert.IsTrue(m_registry.RemoveMissing());
            Assert.IsFalse(m_registry.RemoveMissing());
            Assert.IsFalse(m_registry.TryGetValue(doomedKey, out _));
            Assert.IsTrue(m_registry.TryGetValue(survivorKey, out UnityEngine.Object resolved));
            Assert.AreSame(survivor, resolved);
        }

        [Test]
        public void RemoveWhere_RemovesMatchingAssetsOnly()
        {
            CustomTestAsset first = Track(ScriptableObject.CreateInstance<CustomTestAsset>());
            first.name = "RemoveMe";
            CustomTestAsset second = Track(ScriptableObject.CreateInstance<CustomTestAsset>());
            second.name = "KeepMe";

            string firstKey = m_registry.GetOrAddKey(first);
            string secondKey = m_registry.GetOrAddKey(second);

            bool removed = m_registry.RemoveWhere(obj => obj.name == "RemoveMe");

            Assert.IsTrue(removed);
            Assert.IsFalse(m_registry.TryGetValue(firstKey, out _));
            Assert.IsTrue(m_registry.TryGetValue(secondKey, out UnityEngine.Object resolved));
            Assert.AreSame(second, resolved);
        }

        [Test]
        public void SettingsChanged_FiresWhenEnabledTypesChangeViaSerializedObject()
        {
            int calls = 0;
            Action handler = () => calls++;
            AssetRefRegistry.SettingsChanged += handler;

            try
            {
                SetEnabledTypes(SupportedAssetTypes.All);
                Assert.GreaterOrEqual(calls, 1);
            }
            finally
            {
                AssetRefRegistry.SettingsChanged -= handler;
            }
        }
    }
}
