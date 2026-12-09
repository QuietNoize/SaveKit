namespace QuietNoize.SaveKit.Editor.ReferenceManagement
{
#if UNITY_EDITOR
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using QuietNoize.SaveKit.Internal.ReferenceManagement;
    using UnityEditor;
    using UnityEngine;

    [InitializeOnLoad]
    internal sealed class AssetRefRegistryProcessor : AssetPostprocessor
    {
        private const string ROOT_PATH = "Assets/Preloaded Assets";
        private const string SAVE_KIT_PATH = ROOT_PATH + "/SaveKit";
        private const string REGISTRY_PATH = SAVE_KIT_PATH + "/AssetRefRegistry.asset";

        private static readonly HashSet<string> s_pendingPaths = new();

        private static readonly string[] s_excludedExtensions =
        {
            ".cs", ".txt", ".json", ".md", ".asmdef", ".asmref",
            ".dll", ".meta", ".unity", ".csv", ".xml", ".bytes", ".shadergraph"
        };

        private static bool s_isFullScanRequested;
        private static bool s_hasDeletedAssets;
        private static bool s_isProcessing;
        private static bool s_isScheduled;

        internal static event Action OnRegistryProcessed;

        static AssetRefRegistryProcessor()
        {
            AssetRefRegistry.SettingsChanged -= OnRegistrySettingsChanged;
            AssetRefRegistry.SettingsChanged += OnRegistrySettingsChanged;

            s_isFullScanRequested = true;
            ScheduleProcessing();
        }

        private static void OnRegistrySettingsChanged()
        {
            s_isFullScanRequested = true;
            ScheduleProcessing();
        }

        private static void OnPostprocessAllAssets(
            string[] importedAssets,
            string[] deletedAssets,
            string[] movedAssets,
            string[] movedFromAssetPaths)
        {
            foreach (string path in importedAssets)
                s_pendingPaths.Add(path);

            foreach (string path in movedAssets)
                s_pendingPaths.Add(path);

            if (deletedAssets.Length > 0)
                s_hasDeletedAssets = true;

            ScheduleProcessing();
        }

        private static void ScheduleProcessing()
        {
            if (s_isScheduled || s_isProcessing)
                return;

            s_isScheduled = true;
            EditorApplication.delayCall += ProcessPendingChanges;
        }

        private static void ProcessPendingChanges()
        {
            s_isScheduled = false;

            if (s_isProcessing)
                return;

            if (EditorApplication.isCompiling
                || EditorApplication.isUpdating
                || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                ScheduleProcessing();
                return;
            }

            s_isProcessing = true;

            try
            {
                AssetRefRegistry registry = GetOrCreateRegistry(
                    out bool wasCreated);

                bool isDirty = wasCreated;

                if (wasCreated)
                    s_isFullScanRequested = true;

                if (s_isFullScanRequested)
                {
                    s_isFullScanRequested = false;
                    isDirty |= registry.RemoveDuplicates();
                    isDirty |= registry.RemoveWhere(
                        asset => IsUnsupportedRegisteredAsset(registry, asset));
                    isDirty |= RegisterAllAssets(registry);
                }

                string[] pendingPaths = s_pendingPaths.ToArray();
                s_pendingPaths.Clear();

                foreach (string path in pendingPaths)
                    isDirty |= RegisterAsset(registry, path);

                if (s_hasDeletedAssets)
                {
                    s_hasDeletedAssets = false;
                    isDirty |= registry.RemoveMissing();
                }

                if (isDirty)
                {
                    EditorUtility.SetDirty(registry);
                    AssetDatabase.SaveAssetIfDirty(registry);
                    OnRegistryProcessed?.Invoke();
                }
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                s_isProcessing = false;

                if (s_isFullScanRequested
                    || s_pendingPaths.Count > 0
                    || s_hasDeletedAssets)
                {
                    ScheduleProcessing();
                }
            }
        }

        private static AssetRefRegistry GetOrCreateRegistry(out bool wasCreated)
        {
            EnsureFolder("Assets", "Preloaded Assets");
            EnsureFolder(ROOT_PATH, "SaveKit");

            AssetRefRegistry registry =
                AssetDatabase.LoadAssetAtPath<AssetRefRegistry>(REGISTRY_PATH);

            wasCreated = registry == null;

            if (wasCreated)
            {
                registry = ScriptableObject.CreateInstance<AssetRefRegistry>();
                RegisterAllAssets(registry);
                AssetDatabase.CreateAsset(registry, REGISTRY_PATH);
                AssetDatabase.SaveAssets();
            }

            AddToPreloadedAssets(registry);

            return registry;
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string path = $"{parent}/{folderName}";

            if (AssetDatabase.IsValidFolder(path))
                return;

            AssetDatabase.CreateFolder(parent, folderName);
        }

        private static void AddToPreloadedAssets(AssetRefRegistry registry)
        {
            var preloadedAssets = PlayerSettings.GetPreloadedAssets().ToList();

            bool changed = preloadedAssets.RemoveAll(a => a == null) > 0;

            if (!preloadedAssets.Contains(registry))
            {
                preloadedAssets.Add(registry);
                changed = true;
            }

            if (changed)
                PlayerSettings.SetPreloadedAssets(preloadedAssets.ToArray());
        }

        private static bool RegisterAllAssets(AssetRefRegistry registry)
        {
            string[] paths = AssetDatabase.GetAllAssetPaths();
            int registeredCount = 0;

            foreach (string path in paths)
            {
                if (!IsEligiblePath(path))
                    continue;

                Type type = AssetDatabase.GetMainAssetTypeAtPath(path);

                if (!registry.IsSupportedType(type))
                    continue;

                UnityEngine.Object asset =
                    AssetDatabase.LoadMainAssetAtPath(path);

                if (asset == null)
                    continue;

                if (registry.Add(asset))
                    registeredCount++;
            }

            return registeredCount > 0;
        }

        private static bool RegisterAsset(AssetRefRegistry registry, string path)
        {
            if (!IsEligiblePath(path))
                return false;

            if (!registry.IsSupportedType(AssetDatabase.GetMainAssetTypeAtPath(path)))
                return false;

            UnityEngine.Object asset =
                AssetDatabase.LoadMainAssetAtPath(path);

            if (asset == null)
                return false;

            if (!AssetDatabase.IsMainAsset(asset))
                return false;

            return registry.Add(asset);
        }

        private static bool IsEligiblePath(string path)
        {
            if (string.IsNullOrEmpty(path))
                return false;

            if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                return false;

            if (path == REGISTRY_PATH)
                return false;

            if (path.Contains("/Editor/", StringComparison.OrdinalIgnoreCase)
                || path.Contains("/Editor Default Resources/",
                    StringComparison.OrdinalIgnoreCase))
                return false;

            foreach (string ext in s_excludedExtensions)
            {
                if (path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
                    return false;
            }

            return !AssetDatabase.IsValidFolder(path);
        }

        private static bool IsUnsupportedRegisteredAsset(
            AssetRefRegistry registry,
            UnityEngine.Object asset)
        {
            string path = AssetDatabase.GetAssetPath(asset);

            if (!IsEligiblePath(path))
                return true;

            return !registry.IsSupportedType(asset.GetType());
        }

        [MenuItem("Tools/SaveKit/Rebuild Asset Registry")]
        internal static void RebuildRegistry()
        {
            s_isFullScanRequested = true;
            ScheduleProcessing();
        }
    }
#endif
}