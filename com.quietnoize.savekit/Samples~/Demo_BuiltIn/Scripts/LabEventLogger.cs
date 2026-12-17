namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using QuietNoize.SaveKit;
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// Rolling event log subscribed to SaveManager and SceneLoader static events.
    /// </summary>
    [AddComponentMenu("")]
    public class LabEventLogger : MonoBehaviour
    {
        [SerializeField] private int m_maxEntries = 10;

        private readonly List<string> m_entries = new List<string>();
        public IReadOnlyList<string> Entries => m_entries;

        private void OnEnable()
        {
            SaveManager.OnSaveStarted += HandleSaveStarted;
            SaveManager.OnSaveSucceeded += HandleSaveSucceeded;
            SaveManager.OnSaveFailed += HandleSaveFailed;
            SaveManager.OnLoadStarted += HandleLoadStarted;
            SaveManager.OnLoadSucceeded += HandleLoadSucceeded;
            SaveManager.OnLoadFailed += HandleLoadFailed;
            SaveManager.OnDeleteSucceeded += HandleDeleteSucceeded;
            SaveManager.OnVersionMismatch += HandleVersionMismatch;
            SceneLoader.OnLoadStarted += HandleSceneLoadStarted;
            SceneLoader.OnLoadCompleted += HandleSceneLoadCompleted;
            SceneLoader.OnLoadAdditiveCompleted += HandleAdditiveCompleted;
            SceneLoader.OnUnloadAdditiveCompleted += HandleUnloadCompleted;
        }

        private void OnDisable()
        {
            SaveManager.OnSaveStarted -= HandleSaveStarted;
            SaveManager.OnSaveSucceeded -= HandleSaveSucceeded;
            SaveManager.OnSaveFailed -= HandleSaveFailed;
            SaveManager.OnLoadStarted -= HandleLoadStarted;
            SaveManager.OnLoadSucceeded -= HandleLoadSucceeded;
            SaveManager.OnLoadFailed -= HandleLoadFailed;
            SaveManager.OnDeleteSucceeded -= HandleDeleteSucceeded;
            SaveManager.OnVersionMismatch -= HandleVersionMismatch;
            SceneLoader.OnLoadStarted -= HandleSceneLoadStarted;
            SceneLoader.OnLoadCompleted -= HandleSceneLoadCompleted;
            SceneLoader.OnLoadAdditiveCompleted -= HandleAdditiveCompleted;
            SceneLoader.OnUnloadAdditiveCompleted -= HandleUnloadCompleted;
        }

        public void Log(string msg)
        {
            m_entries.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
            while (m_entries.Count > Mathf.Max(1, m_maxEntries))
                m_entries.RemoveAt(0);
        }

        public void Clear() => m_entries.Clear();

        private void HandleSaveStarted() => Log("Save started");
        private void HandleSaveSucceeded() => Log("Save succeeded");
        private void HandleSaveFailed(Exception ex) => Log($"Save failed: {ex.Message}");
        private void HandleLoadStarted() => Log("Load started");
        private void HandleLoadSucceeded() => Log("Load succeeded");
        private void HandleLoadFailed(Exception ex) => Log($"Load failed: {ex.Message}");
        private void HandleDeleteSucceeded() => Log("Save deleted");
        private void HandleVersionMismatch(string s, string c) => Log($"Version mismatch ({s} -> {c})");
        private void HandleSceneLoadStarted() => Log("Scene transition started");
        private void HandleSceneLoadCompleted() => Log("Scene transition completed");
        private void HandleAdditiveCompleted() => Log("Additive room loaded");
        private void HandleUnloadCompleted() => Log("Additive room unloaded");
    }
}
