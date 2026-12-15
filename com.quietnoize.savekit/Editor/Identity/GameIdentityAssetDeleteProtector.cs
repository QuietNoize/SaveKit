namespace QuietNoize.SaveKit.Editor.Identity
{
#if UNITY_EDITOR
    using System;
    using System.IO;
    using UnityEditor;
    using UnityEngine;

    internal sealed class GameIdentityAssetDeleteProtector : AssetModificationProcessor
    {
        private const string RegistryPath = "Assets/Preloaded Assets/SaveKit/GameIdentityAsset.asset";

        private static AssetDeleteResult OnWillDeleteAsset(
            string assetPath,
            RemoveAssetOptions options)
        {
            if (!IsProtectedPath(assetPath))
                return AssetDeleteResult.DidNotDelete;

            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Cannot Delete GameIdentityAsset",
                    "GameIdentityAsset.asset is required by SaveKit and cannot be deleted.",
                    "OK"
                );
            }

            return AssetDeleteResult.FailedDelete;
        }

        private static bool IsProtectedPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath))
                return false;

            string normalized = assetPath.Replace('\\', '/').TrimEnd('/');

            if (string.Equals(normalized, RegistryPath, StringComparison.OrdinalIgnoreCase))
                return true;

            return RegistryPath.StartsWith(normalized + "/", StringComparison.OrdinalIgnoreCase)
                && File.Exists(RegistryPath);
        }
    }
#endif
}