namespace QuietNoize.SaveKit.Internal.Identity
{
    using System;
    using UnityEngine;

    internal static class GameIdentity
    {
        private static GameIdentityAsset s_asset;
        private static bool s_missingAssetReported;

        internal static string Identifier => GetAsset().Identifier;
        internal static string Developer => Application.companyName;
        internal static string Name => Application.productName;
        internal static string Version => Application.version;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_asset = null;
            s_missingAssetReported = false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            GetAsset();
        }

        private static GameIdentityAsset GetAsset()
        {
            if (s_asset != null)
                return s_asset;

            GameIdentityAsset[] assets =
                Resources.FindObjectsOfTypeAll<GameIdentityAsset>();

            if (assets.Length > 0)
            {
                if (assets.Length > 1)
                {
                    Debug.LogWarning(
                        $"[{nameof(GameIdentity)}] " +
                        "Multiple GameIdentityAsset instances were found.");
                }

                s_asset = assets[0];
            }

#if UNITY_EDITOR
            if (s_asset == null)
            {
                string[] guids = UnityEditor.AssetDatabase.FindAssets(
                    $"t:{nameof(GameIdentityAsset)}");

                if (guids.Length > 0)
                {
                    string path = UnityEditor.AssetDatabase.GUIDToAssetPath(
                        guids[0]);

                    s_asset = UnityEditor.AssetDatabase
                        .LoadAssetAtPath<GameIdentityAsset>(path);
                }
            }
#endif

            if (s_asset == null && !s_missingAssetReported)
            {
                s_missingAssetReported = true;

                Debug.LogError(
                    $"[{nameof(GameIdentity)}] " +
                    "GameIdentityAsset was not found in Preloaded Assets.");
            }

            if (s_asset == null)
                throw new InvalidOperationException(
                    "GameIdentityAsset is not available.");

            return s_asset;
        }
    }
}
