
namespace QuietNoize.SaveKit.Editor.Identity
{
#if UNITY_EDITOR
    using QuietNoize.SaveKit.Internal.Identity;
    using System.Linq;
    using UnityEditor;
    using UnityEngine;

    [InitializeOnLoad]
    internal static class GameIdentityAssetProcessor
    {
        private const string ROOT_PATH = "Assets/Preloaded Assets";
        private const string SAVE_KIT_PATH = ROOT_PATH + "/SaveKit";
        private const string ASSET_PATH =
            SAVE_KIT_PATH + "/GameIdentityAsset.asset";

        static GameIdentityAssetProcessor()
        {
            EditorApplication.delayCall += EnsureAsset;
        }

        private static void EnsureAsset()
        {
            if (EditorApplication.isCompiling
                || EditorApplication.isUpdating
                || EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.delayCall += EnsureAsset;
                return;
            }

            EnsureFolder("Assets", "Preloaded Assets");
            EnsureFolder(ROOT_PATH, "SaveKit");

            GameIdentityAsset asset =
                AssetDatabase.LoadAssetAtPath<GameIdentityAsset>(ASSET_PATH);

            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<GameIdentityAsset>();

                AssetDatabase.CreateAsset(asset, ASSET_PATH);
                AssetDatabase.SaveAssets();
            }

            AddToPreloadedAssets(asset);
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string path = $"{parent}/{folderName}";

            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, folderName);
        }

        private static void AddToPreloadedAssets(GameIdentityAsset asset)
        {
            var assets = PlayerSettings.GetPreloadedAssets().ToList();

            bool changed = assets.RemoveAll(a => a == null) > 0;

            if (!assets.Contains(asset))
            {
                assets.Add(asset);
                changed = true;
            }

            if (changed)
                PlayerSettings.SetPreloadedAssets(assets.ToArray());
        }
    }
#endif
}
