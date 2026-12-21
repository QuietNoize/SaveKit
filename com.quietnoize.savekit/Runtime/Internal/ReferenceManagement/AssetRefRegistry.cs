using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("QuietNoize.SaveKit.Editor")]
namespace QuietNoize.SaveKit.Internal.ReferenceManagement
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    [Flags]
    internal enum SupportedAssetTypes
    {
        None = 0,
        Prefabs = 1 << 0,
        ScriptableObjects = 1 << 1,
        Materials = 1 << 2,
        Textures = 1 << 3,
        Meshes = 1 << 4,
        Sprites = 1 << 5,
        AnimationClips = 1 << 6,
        AnimatorControllers = 1 << 7,
        Avatars = 1 << 8,
        AudioClips = 1 << 9,
        AudioMixers = 1 << 10,
        Shaders = 1 << 11,
        ComputeShaders = 1 << 12,
        Fonts = 1 << 13,
        VideoClips = 1 << 14,
        PhysicsMaterials = 1 << 15,
        PhysicsMaterials2D = 1 << 16,
        All = ~0
    }

    internal sealed class AssetRefRegistry : ScriptableObject
    {
        [Serializable]
        private sealed class AssetRef
        {
            [SerializeField] private string m_guid = string.Empty;
            [SerializeField] private UnityEngine.Object m_asset;

            internal string Guid => m_guid;
            internal UnityEngine.Object Asset => m_asset;

            internal AssetRef(string guid, UnityEngine.Object asset)
            {
                m_guid = guid;
                m_asset = asset;
            }
        }

        [Header("Serialization Settings")]
        [SerializeField]
        private SupportedAssetTypes m_enabledTypes =
            SupportedAssetTypes.Prefabs | SupportedAssetTypes.ScriptableObjects;

        [SerializeField] private List<AssetRef> m_refs = new();

        private readonly Dictionary<string, UnityEngine.Object> m_refDict = new();
        private readonly Dictionary<UnityEngine.Object, string> m_keyDict = new();

#if UNITY_EDITOR
        private readonly HashSet<string> m_editorAssetKeys = new();
#endif

        private bool m_isCacheValid;

        internal void Init()
        {
            RebuildCache();
        }

        private void EnsureCache()
        {
            if (!m_isCacheValid)
                RebuildCache();
        }

        private void RebuildCache()
        {
            m_refDict.Clear();
            m_keyDict.Clear();

#if UNITY_EDITOR
            m_editorAssetKeys.Clear();
#endif

            foreach (var assetRef in m_refs)
            {
                if (assetRef == null)
                    continue;

                if (string.IsNullOrEmpty(assetRef.Guid))
                {
                    Debug.LogWarning(
                        $"[{GetType().Name}] Found an AssetRef with an empty GUID.");
                    continue;
                }

                if (assetRef.Asset == null)
                    continue;

                if (!m_refDict.TryAdd(assetRef.Guid, assetRef.Asset))
                {
                    Debug.LogWarning(
                        $"[{GetType().Name}] Duplicate GUID '{assetRef.Guid}'.");
                    continue;
                }

                m_keyDict.TryAdd(assetRef.Asset, assetRef.Guid);

#if UNITY_EDITOR
                if (TryGetEditorAssetKey(assetRef.Asset, out string editorKey))
                    m_editorAssetKeys.Add(editorKey);
#endif
            }

            m_isCacheValid = true;
        }

        internal bool TryGetKey(UnityEngine.Object asset, out string key)
        {
            key = string.Empty;

            if (asset == null)
                return false;

            EnsureCache();
            return m_keyDict.TryGetValue(asset, out key);
        }

        internal bool TryGetValue(string key, out UnityEngine.Object asset)
        {
            asset = null;

            if (string.IsNullOrEmpty(key))
                return false;

            EnsureCache();
            return m_refDict.TryGetValue(key, out asset);
        }

#if UNITY_EDITOR
        private static readonly Type[] s_excludedTypes =
        {
            typeof(UnityEditor.MonoScript),
            typeof(TextAsset),
            typeof(UnityEditor.DefaultAsset),
            typeof(UnityEditor.SceneAsset),
            typeof(Identity.GameIdentityAsset)
        };

        internal static event Action SettingsChanged;

        private SupportedAssetTypes m_cachedEnabledTypes;
        private bool m_hasCachedEnabledTypes;

        private void OnValidate()
        {
            m_isCacheValid = false;

            if (!m_hasCachedEnabledTypes || m_cachedEnabledTypes != m_enabledTypes)
            {
                m_cachedEnabledTypes = m_enabledTypes;
                m_hasCachedEnabledTypes = true;
                SettingsChanged?.Invoke();
            }
        }

        private static bool TryGetEditorAssetKey(UnityEngine.Object asset, out string editorKey)
        {
            if (UnityEditor.AssetDatabase.TryGetGUIDAndLocalFileIdentifier(
                    asset,
                    out string unityGuid,
                    out long localId))
            {
                editorKey = $"{unityGuid}:{localId}";
                return true;
            }

            editorKey = null;
            return false;
        }

        internal bool IsSupportedType(Type type)
        {
            if (type == null || m_enabledTypes == SupportedAssetTypes.None)
                return false;

            if (type.Namespace != null
                && type.Namespace.StartsWith("UnityEditor", StringComparison.Ordinal))
            {
                return false;
            }

            foreach (Type excluded in s_excludedTypes)
            {
                if (excluded.IsAssignableFrom(type))
                    return false;
            }

            if (HasFlag(SupportedAssetTypes.Prefabs)
                && typeof(GameObject).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.ScriptableObjects)
                && typeof(ScriptableObject).IsAssignableFrom(type))
                return !IsExcludedScriptableObjectType(type);

            if (HasFlag(SupportedAssetTypes.Materials)
                && typeof(Material).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.Textures)
                && typeof(Texture).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.Meshes)
                && typeof(Mesh).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.Sprites)
                && typeof(Sprite).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.AnimationClips)
                && typeof(AnimationClip).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.AnimatorControllers)
                && typeof(UnityEditor.Animations.AnimatorController).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.Avatars)
                && typeof(Avatar).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.AudioClips)
                && typeof(AudioClip).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.AudioMixers)
                && typeof(UnityEngine.Audio.AudioMixer).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.Shaders)
                && typeof(Shader).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.ComputeShaders)
                && typeof(ComputeShader).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.Fonts)
                && typeof(Font).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.VideoClips)
                && typeof(UnityEngine.Video.VideoClip).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.PhysicsMaterials)
                && typeof(PhysicsMaterial).IsAssignableFrom(type))
                return true;

            if (HasFlag(SupportedAssetTypes.PhysicsMaterials2D)
                && typeof(PhysicsMaterial2D).IsAssignableFrom(type))
                return true;

            return false;
        }

        private bool HasFlag(SupportedAssetTypes flag)
        {
            return (m_enabledTypes & flag) == flag;
        }

        private static bool IsExcludedScriptableObjectType(Type type)
        {
            if (typeof(AssetRefRegistry).IsAssignableFrom(type))
                return true;

            if (typeof(UnityEngine.Rendering.RenderPipelineAsset).IsAssignableFrom(type))
                return true;

            if (typeof(UnityEngine.Rendering.RenderPipelineGlobalSettings).IsAssignableFrom(type))
                return true;

            string ns = type.Namespace;

            if (string.IsNullOrEmpty(ns))
                return false;

            return ns == "UnityEngine"
                || ns.StartsWith("UnityEngine.", StringComparison.Ordinal)
                || ns == "UnityEditor"
                || ns.StartsWith("UnityEditor.", StringComparison.Ordinal)
                || ns.StartsWith("Unity.", StringComparison.Ordinal);
        }

        internal bool Add(UnityEngine.Object asset)
        {
            if (asset == null)
                return false;

            if (!IsSupportedType(asset.GetType()))
                return false;

            EnsureCache();

            if (m_keyDict.ContainsKey(asset))
                return false;

            bool hasEditorKey = TryGetEditorAssetKey(asset, out string editorKey);

            if (hasEditorKey && m_editorAssetKeys.Contains(editorKey))
                return false;

            string guid;
            do
            {
                guid = Guid.NewGuid().ToString();
            }
            while (m_refDict.ContainsKey(guid));

            m_refs.Add(new AssetRef(guid, asset));
            m_refDict.Add(guid, asset);
            m_keyDict.TryAdd(asset, guid);

            if (hasEditorKey)
                m_editorAssetKeys.Add(editorKey);

            return true;
        }

        internal bool RemoveDuplicates()
        {
            var seen = new HashSet<string>();
            int before = m_refs.Count;

            m_refs.RemoveAll(assetRef =>
            {
                if (assetRef == null || assetRef.Asset == null)
                    return false;

                if (!TryGetEditorAssetKey(assetRef.Asset, out string editorKey))
                    return false;

                return !seen.Add(editorKey);
            });

            bool removed = m_refs.Count != before;

            if (removed)
                m_isCacheValid = false;

            return removed;
        }

        internal bool RemoveMissing()
        {
            if (UnityEditor.EditorApplication.isCompiling
                || UnityEditor.EditorApplication.isUpdating)
            {
                return false;
            }

            bool removed = m_refs.RemoveAll(
                a => a == null || a.Asset == null) > 0;

            if (removed)
                m_isCacheValid = false;

            return removed;
        }

        internal bool RemoveWhere(Func<UnityEngine.Object, bool> shouldRemove)
        {
            bool removed = m_refs.RemoveAll(
                a => a != null && a.Asset != null && shouldRemove(a.Asset)) > 0;

            if (removed)
                m_isCacheValid = false;

            return removed;
        }

        internal string GetOrAddKey(UnityEngine.Object asset)
        {
            if (asset == null)
                return null;

            if (TryGetKey(asset, out string key))
                return key;

            if (!Add(asset))
                return null;

            UnityEditor.EditorUtility.SetDirty(this);
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null)
                    UnityEditor.AssetDatabase.SaveAssetIfDirty(this);
            };

            TryGetKey(asset, out key);
            return key;
        }

        void Reset()
        {
            m_enabledTypes = SupportedAssetTypes.Prefabs | SupportedAssetTypes.ScriptableObjects;
            m_refs.Clear();
            m_refDict.Clear();
            m_keyDict.Clear();
            m_editorAssetKeys.Clear();
            m_isCacheValid = false;
            m_hasCachedEnabledTypes = false;

            SettingsChanged?.Invoke();
        }
#endif
    }
}