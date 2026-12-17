#if UNITY_EDITOR
namespace QuietNoize.SaveKit.Samples.BuiltIn.Editor
{
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using UnityEditor;
    using UnityEngine;
#if UNITY_6000_0_OR_NEWER
    using UnityEditor.Build.Profile;
#endif

    /// <summary>
    /// Helper for adding and enabling this sample's demo scenes in the active Build Profile / EditorBuildSettings.
    /// </summary>
    internal static class LabSampleSceneSetup
    {
        private static readonly string[] SceneNames =
        {
            "Lab_Main_BuiltIn",
            "Lab_SectorB_BuiltIn",
            "Lab_Vault_BuiltIn"
        };

        [MenuItem("Tools/SaveKit/Add Mini-Lab Scenes (BuiltIn) to Build List")]
        public static void AddScenesToBuildList()
        {
            var foundPaths = new List<string>();
            var missing = new List<string>();

            foreach (string sceneName in SceneNames)
            {
                string[] guids = AssetDatabase.FindAssets($"{sceneName} t:Scene");
                string exactPath = guids
                    .Select(AssetDatabase.GUIDToAssetPath)
                    .FirstOrDefault(p => !string.IsNullOrEmpty(p) && Path.GetFileNameWithoutExtension(p) == sceneName);

                if (string.IsNullOrEmpty(exactPath))
                    missing.Add(sceneName);
                else
                    foundPaths.Add(exactPath);
            }

            if (missing.Count > 0)
            {
                Debug.LogError($"[SaveKit Mini-Lab (BuiltIn)] Could not find scene asset(s): {string.Join(", ", missing)}");
            }

            int changedGlobal = EnsureScenesInList(EditorBuildSettings.scenes, foundPaths, out var updatedGlobal);
            if (changedGlobal > 0)
            {
                EditorBuildSettings.scenes = updatedGlobal;
                Debug.Log($"[SaveKit Mini-Lab (BuiltIn)] Added/enabled {changedGlobal} scene(s) in global Build List (EditorBuildSettings).");
            }

#if UNITY_6000_0_OR_NEWER
            var activeProfile = BuildProfile.GetActiveBuildProfile();
            if (activeProfile != null && activeProfile.overrideGlobalScenes)
            {
                int changedProfile = EnsureScenesInList(activeProfile.scenes, foundPaths, out var updatedProfile);
                if (changedProfile > 0)
                {
                    activeProfile.scenes = updatedProfile;
                    EditorUtility.SetDirty(activeProfile);
                    AssetDatabase.SaveAssets();
                    Debug.Log($"[SaveKit Mini-Lab (BuiltIn)] Added/enabled {changedProfile} scene(s) in active Build Profile '{activeProfile.name}'.");
                }
                else if (missing.Count == 0)
                {
                    Debug.Log($"[SaveKit Mini-Lab (BuiltIn)] All {foundPaths.Count} scenes are already enabled in active Build Profile '{activeProfile.name}':\n- {string.Join("\n- ", foundPaths)}");
                }
                return;
            }
#endif

            if (changedGlobal == 0 && missing.Count == 0)
            {
                Debug.Log($"[SaveKit Mini-Lab (BuiltIn)] All {foundPaths.Count} scenes are already enabled in global Build List:\n- {string.Join("\n- ", foundPaths)}");
            }
        }

        private static int EnsureScenesInList(
            EditorBuildSettingsScene[] current,
            List<string> requiredPaths,
            out EditorBuildSettingsScene[] updated)
        {
            var list = new List<EditorBuildSettingsScene>(current ?? new EditorBuildSettingsScene[0]);
            int changed = 0;

            foreach (string path in requiredPaths)
            {
                int idx = list.FindIndex(s => s.path == path);
                if (idx >= 0)
                {
                    if (!list[idx].enabled)
                    {
                        list[idx].enabled = true;
                        changed++;
                    }
                }
                else
                {
                    list.Add(new EditorBuildSettingsScene(path, true));
                    changed++;
                }
            }

            updated = list.ToArray();
            return changed;
        }
    }
}
#endif
