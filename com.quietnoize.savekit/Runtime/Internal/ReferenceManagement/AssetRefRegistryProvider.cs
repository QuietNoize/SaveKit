namespace QuietNoize.SaveKit.Internal.ReferenceManagement
{
    using System;
    using UnityEngine;

    internal static class AssetRefRegistryProvider
    {
        private static AssetRefRegistry s_registry;
        private static bool s_missingRegistryReported;

        internal static AssetRefRegistry Registry => GetRegistry();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_registry = null;
            s_missingRegistryReported = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            GetRegistry()?.Init();
        }

        private static AssetRefRegistry GetRegistry()
        {
            if (s_registry != null)
                return s_registry;

            AssetRefRegistry[] registries =
                Resources.FindObjectsOfTypeAll<AssetRefRegistry>();

            if (registries.Length > 0)
            {
                if (registries.Length > 1)
                {
                    Debug.LogWarning(
                        $"[{nameof(AssetRefRegistryProvider)}] " +
                        "Multiple AssetRefRegistry instances were found.");
                }

                s_registry = registries[0];
            }

#if UNITY_EDITOR
            if (s_registry == null)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets(
                    $"t:{nameof(AssetRefRegistry)}");

                if (guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(
                        guids[0]);

                    s_registry = UnityEditor.AssetDatabase
                        .LoadAssetAtPath<AssetRefRegistry>(path);
                }
            }
#endif

            if (s_registry == null && !s_missingRegistryReported)
            {
                s_missingRegistryReported = true;

                Debug.LogError(
                    $"[{nameof(AssetRefRegistryProvider)}] " +
                    "AssetRefRegistry was not found in Preloaded Assets.");
            }

            if (s_registry == null)
                throw new InvalidOperationException(
                    "AssetRefRegistry is not available.");

            return s_registry;
        }
    }
}
