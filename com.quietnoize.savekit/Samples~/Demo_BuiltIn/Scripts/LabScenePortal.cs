namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Interactive portal console that transitions between scenes via <see cref="SceneLoader"/>
    /// (single-mode, scene group, or additive load/unload) while preserving each scene's state.
    /// </summary>
    [AddComponentMenu("")]
    public class LabScenePortal : LabInteractable
    {
        private static readonly Dictionary<string, HashSet<string>> s_openAdditiveByScene = new();

        [SerializeField] private string m_targetSceneName = "Lab_SectorB_BuiltIn";
        [SerializeField] private string m_displayLabel = "Sector B";
        [SerializeField] private bool m_additive;

        private bool m_isTransitioning;

        public string TargetSceneName => m_targetSceneName;
        public bool IsAdditive => m_additive;

        public override string GetPrompt(LabPlayerController player)
        {
            if (m_additive)
            {
                return IsSceneLoaded(m_targetSceneName)
                    ? $"[E] Unload {m_displayLabel} (Additive)"
                    : $"[E] Load {m_displayLabel} (Additive)";
            }

            return $"[E] Enter {m_displayLabel}";
        }

        public override async void Interact(LabPlayerController player)
        {
            if (m_isTransitioning || SceneLoader.IsBusy || SaveManager.IsBusy)
                return;

            m_isTransitioning = true;
            try
            {
                if (m_additive)
                {
                    string ownerScene = gameObject.scene.name;

                    if (!IsSceneLoaded(m_targetSceneName))
                    {
                        await SceneLoader.LoadSceneAdditiveAsync(m_targetSceneName, setActive: false);
                        RegisterAdditiveScene(ownerScene, m_targetSceneName);
                    }
                    else
                    {
                        await SceneLoader.UnloadSceneAdditiveAsync(m_targetSceneName);
                        UnregisterAdditiveScene(ownerScene, m_targetSceneName);
                    }
                }
                else
                {
                    var fader = LabSceneFader.EnsureInstance();
                    await fader.FadeToBlackAsync();
                    LabPlayerController.SetPendingReturnScene(gameObject.scene.name);

                    if (s_openAdditiveByScene.TryGetValue(m_targetSceneName, out HashSet<string> additiveScenes) &&
                        additiveScenes.Count > 0)
                    {
                        await SceneLoader.LoadSceneGroupAsync(m_targetSceneName, additiveScenes.ToArray());
                    }
                    else
                    {
                        await SceneLoader.LoadSceneAsync(m_targetSceneName);
                    }
                }
            }
            catch (System.Exception ex)
            {
                LabPlayerController.ClearPendingReturnScene();
                LabSceneFader.EnsureInstance().ReleaseHold();
                Debug.LogWarning(
                    $"[SaveKit Mini-Lab] Could not transition to '{m_targetSceneName}'. " +
                    "Make sure all 3 demo scenes are added to File -> Build Profiles -> Scene List " +
                    $"(or use Tools -> SaveKit -> Add Mini-Lab Scenes to Build List). Details: {ex.Message}",
                    this);
            }
            finally
            {
                m_isTransitioning = false;
            }
        }

        private static bool IsSceneLoaded(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            return scene.IsValid() && scene.isLoaded;
        }

        private static void RegisterAdditiveScene(string ownerScene, string additiveScene)
        {
            if (string.IsNullOrEmpty(ownerScene) || string.IsNullOrEmpty(additiveScene))
                return;

            if (!s_openAdditiveByScene.TryGetValue(ownerScene, out HashSet<string> set))
            {
                set = new HashSet<string>();
                s_openAdditiveByScene[ownerScene] = set;
            }

            set.Add(additiveScene);
        }

        private static void UnregisterAdditiveScene(string ownerScene, string additiveScene)
        {
            if (string.IsNullOrEmpty(ownerScene) || string.IsNullOrEmpty(additiveScene))
                return;

            if (s_openAdditiveByScene.TryGetValue(ownerScene, out HashSet<string> set))
            {
                set.Remove(additiveScene);
                if (set.Count == 0)
                    s_openAdditiveByScene.Remove(ownerScene);
            }
        }
    }
}
