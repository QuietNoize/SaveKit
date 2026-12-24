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
            SaveManager.OnOperationStarted += HandleOperationStarted;
            SaveManager.OnOperationCompleted += HandleOperationCompleted;
            SaveManager.OnVersionMismatch += HandleVersionMismatch;
            SceneLoader.OnOperationStarted += HandleSceneOperationStarted;
            SceneLoader.OnOperationCompleted += HandleSceneOperationCompleted;
        }

        private void OnDisable()
        {
            SaveManager.OnOperationStarted -= HandleOperationStarted;
            SaveManager.OnOperationCompleted -= HandleOperationCompleted;
            SaveManager.OnVersionMismatch -= HandleVersionMismatch;
            SceneLoader.OnOperationStarted -= HandleSceneOperationStarted;
            SceneLoader.OnOperationCompleted -= HandleSceneOperationCompleted;
        }

        public void Log(string msg)
        {
            m_entries.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
            while (m_entries.Count > Mathf.Max(1, m_maxEntries))
                m_entries.RemoveAt(0);
        }

        public void Clear() => m_entries.Clear();

        private void HandleOperationStarted(SaveOperation operation)
        {
            switch (operation)
            {
                case SaveOperation.Save:
                    Log("Save started");
                    break;
                case SaveOperation.Load:
                    Log("Load started");
                    break;
            }
        }

        private void HandleOperationCompleted(SaveOperation operation, Exception ex)
        {
            switch (operation)
            {
                case SaveOperation.Save:
                    Log(ex == null ? "Save succeeded" : $"Save failed: {ex.Message}");
                    break;
                case SaveOperation.Load:
                    Log(ex == null ? "Load succeeded" : $"Load failed: {ex.Message}");
                    break;
                case SaveOperation.Delete:
                    if (ex == null)
                        Log("Save deleted");
                    break;
            }
        }

        private void HandleVersionMismatch(string s, string c) => Log($"Version mismatch ({s} -> {c})");
        private void HandleSceneOperationStarted(SceneOperation operation)
        {
            if (operation == SceneOperation.LoadScene || operation == SceneOperation.LoadSceneGroup)
                Log("Scene transition started");
        }

        private void HandleSceneOperationCompleted(SceneOperation operation, Exception ex)
        {
            switch (operation)
            {
                case SceneOperation.LoadScene:
                case SceneOperation.LoadSceneGroup:
                    Log("Scene transition completed");
                    break;
                case SceneOperation.LoadSceneAdditive:
                    Log("Additive room loaded");
                    break;
                case SceneOperation.UnloadSceneAdditive:
                    Log("Additive room unloaded");
                    break;
            }
        }
    }
}
