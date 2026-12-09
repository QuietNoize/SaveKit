namespace QuietNoize.SaveKit.Internal.ReferenceManagement
{
    using UnityEngine;

    internal static class AssetRefRegistryProvider
    {
        private static AssetRefRegistry s_registry;

        internal static AssetRefRegistry Registry
        {
            get
            {
                if (s_registry == null)
                    Initialize();

                return s_registry;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            s_registry = null;

            var registries = Resources.FindObjectsOfTypeAll<AssetRefRegistry>();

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
            else
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets(
                    $"t:{nameof(AssetRefRegistry)}");

                if (guids.Length > 0)
                {
                    s_registry = UnityEditor.AssetDatabase
                        .LoadAssetAtPath<AssetRefRegistry>(
                            UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
                }
            }
#endif

            if (s_registry == null)
            {
                Debug.LogError(
                    $"[{nameof(AssetRefRegistryProvider)}] " +
                    "AssetRefRegistry was not found in Preloaded Assets.");

                return;
            }

            s_registry.Init();
        }
    }
}