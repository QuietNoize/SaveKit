namespace QuietNoize.SaveKit
{
    using QuietNoize.SaveKit.Internal;

    using System;
    using System.Linq;
    using System.Collections.Generic;
    using System.Threading.Tasks;

    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Identifies a public <see cref="SceneLoader"/> operation for unified lifecycle events.
    /// </summary>
    public enum SceneOperation
    {
        LoadScene,
        LoadSceneGroup,
        LoadSceneAdditive,
        UnloadSceneAdditive
    }

    /// <summary>
    /// Provides functionality for loading and unloading scenes while preserving their saved states.
    /// </summary>
    public static class SceneLoader
    {
        private static int s_sceneTransitionDepth;
        private static bool s_isBusy;
        private static string s_currentOperationName;

        internal static bool IsSceneTransitionInProgress =>
            s_sceneTransitionDepth > 0;

        internal const string DontDestroyOnLoadSceneName = "DontDestroyOnLoad";

        #region Events

        /// <summary>
        /// Invoked when a public <see cref="SceneLoader"/> operation starts.
        /// </summary>
        public static event Action<SceneOperation> OnOperationStarted;

        /// <summary>
        /// Invoked when a public <see cref="SceneLoader"/> operation completes.
        /// </summary>
        /// <param name="operation">The operation that completed.</param>
        /// <param name="exception">
        /// The exception that caused the operation to fail, or <c>null</c> if it succeeded.
        /// </param>
        public static event Action<SceneOperation, Exception> OnOperationCompleted;

        #endregion

        #region Properties

        /// <summary>
        /// Gets a value indicating whether a save or load operation is currently in progress.
        /// </summary>
        public static bool IsBusy => s_isBusy;

        #endregion

        #region Initialization

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_sceneTransitionDepth = 0;
            s_isBusy = false;
            s_currentOperationName = null;

            OnOperationStarted = null;
            OnOperationCompleted = null;
        }

        #endregion

        #region Public API

        /// <summary>
        /// Loads a scene in single mode, saving the current scene states before the transition
        /// and restoring the saved state of the loaded scene afterward.
        /// </summary>
        /// <param name="sceneName">The name of the scene to load.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the loading progress, ranging from 0 to 1.
        /// </param>
        /// <returns>A task representing the asynchronous scene loading operation.</returns>
        public static Task LoadSceneAsync(
            string sceneName,
            Action<float> progressHandler = null)
        {
            if (TryValidateSceneCall(nameof(LoadSceneAsync), sceneName, out Task failure))
                return failure;

            return StartOperation(
                nameof(LoadSceneAsync),
                () => LoadSceneInternalAsync(sceneName, progressHandler),
                SceneOperation.LoadScene
            );
        }

        /// <summary>
        /// Loads a main scene in single mode together with the specified additive scenes,
        /// saving the current scene states before the transition and restoring the saved states
        /// of all loaded scenes afterward.
        /// </summary>
        /// <param name="mainScene">The name of the main scene to load and set as active.</param>
        /// <param name="additiveScenes">
        /// Optional names of scenes to load additively alongside the main scene.
        /// </param>
        /// <returns>A task representing the asynchronous scene group loading operation.</returns>
        public static Task LoadSceneGroupAsync(
            string mainScene,
            params string[] additiveScenes)
        {
            return LoadSceneGroupAsync(mainScene, null, additiveScenes);
        }

        /// <summary>
        /// Loads a main scene in single mode together with the specified additive scenes,
        /// saving the current scene states before the transition and restoring the saved states
        /// of all loaded scenes afterward.
        /// </summary>
        /// <param name="mainScene">The name of the main scene to load and set as active.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the loading progress, ranging from 0 to 1.
        /// </param>
        /// <param name="additiveScenes">
        /// Optional names of scenes to load additively alongside the main scene.
        /// </param>
        /// <returns>A task representing the asynchronous scene group loading operation.</returns>
        public static Task LoadSceneGroupAsync(
            string mainScene,
            Action<float> progressHandler,
            params string[] additiveScenes)
        {
            if (TryValidateSceneCall(nameof(LoadSceneGroupAsync), mainScene, out Task failure))
                return failure;

            string[] validAdditiveScenes = (additiveScenes ?? Array.Empty<string>())
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Where(name => name != DontDestroyOnLoadSceneName)
                .Where(name => name != mainScene)
                .Distinct()
                .ToArray();

            return StartOperation(
                nameof(LoadSceneGroupAsync),
                () => LoadSceneGroupInternalAsync(
                    mainScene,
                    validAdditiveScenes,
                    progressHandler
                ),
                SceneOperation.LoadSceneGroup
            );
        }

        /// <summary>
        /// Loads a scene additively without unloading the currently loaded scenes.
        /// </summary>
        /// <param name="sceneName">The name of the scene to load.</param>
        /// <param name="setActive">
        /// Whether the loaded scene should become the active scene.
        /// </param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the loading progress, ranging from 0 to 1.
        /// </param>
        /// <returns>A task representing the asynchronous scene loading operation.</returns>
        public static Task LoadSceneAdditiveAsync(
            string sceneName,
            bool setActive = false,
            Action<float> progressHandler = null)
        {
            if (TryValidateSceneCall(nameof(LoadSceneAdditiveAsync), sceneName, out Task failure))
                return failure;

            return StartOperation(
                nameof(LoadSceneAdditiveAsync),
                () => LoadSceneAdditiveInternalAsync(
                    sceneName,
                    setActive,
                    progressHandler
                ),
                SceneOperation.LoadSceneAdditive
            );
        }

        /// <summary>
        /// Saves the state of a loaded scene and unloads it.
        /// If the scene is currently active, another loaded scene is selected as active before unloading.
        /// </summary>
        /// <param name="sceneName">The name of the scene to unload.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the unloading progress, ranging from 0 to 1.
        /// </param>
        /// <returns>A task representing the asynchronous scene unloading operation.</returns>
        /// <exception cref="InvalidOperationException">
        /// Thrown if the scene is not loaded, is the last loaded scene,
        /// or another active scene cannot be selected before unloading.
        /// </exception>
        public static Task UnloadSceneAdditiveAsync(
            string sceneName,
            Action<float> progressHandler = null)
        {
            if (TryValidateSceneCall(nameof(UnloadSceneAdditiveAsync), sceneName, out Task failure))
                return failure;

            return StartOperation(
                nameof(UnloadSceneAdditiveAsync),
                () => UnloadSceneAdditiveInternalAsync(sceneName, progressHandler),
                SceneOperation.UnloadSceneAdditive
            );
        }

        #endregion

        #region Internal Implementation

        internal static Task LoadScenesWithoutStateAsync(
            IEnumerable<string> sceneNames)
        {
            return LoadScenesWithoutStateAsync(sceneNames, null);
        }

        internal static Task LoadScenesWithoutStateAsync(
            IEnumerable<string> sceneNames,
            Action<float> reportProgress)
        {
            if (sceneNames == null)
                throw new ArgumentNullException(nameof(sceneNames));

            string[] targetSceneNames = sceneNames
                .Where(name => !string.IsNullOrWhiteSpace(name))
                .Where(name => name != DontDestroyOnLoadSceneName)
                .Distinct()
                .ToArray();

            if (targetSceneNames.Length == 0)
            {
                throw new ArgumentException(
                    "At least one valid scene name must be provided.",
                    nameof(sceneNames)
                );
            }

            return StartOperation(
                nameof(LoadScenesWithoutStateAsync),
                () => LoadScenesWithoutStateInternalAsync(
                    targetSceneNames,
                    reportProgress
                )
            );
        }

        internal static string[] GetLoadedSceneNames(bool acrossScenesIncluded)
        {
            var sceneNames = new HashSet<string>();

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                sceneNames.Add(scene.name);
            }

            if (!acrossScenesIncluded)
                return sceneNames.ToArray();

            var handlers = UnityEngine.Object.FindObjectsByType<SaveHandlerBase>(
                FindObjectsInactive.Include
            );

            foreach (var handler in handlers)
            {
                Scene scene = handler.gameObject.scene;

                if (scene.IsValid() &&
                    scene.name == DontDestroyOnLoadSceneName)
                {
                    sceneNames.Add(scene.name);
                    break;
                }
            }

            return sceneNames.ToArray();
        }

        #endregion

        #region Internal Operations

        private static async Task LoadSceneInternalAsync(
            string sceneName,
            Action<float> progressHandler)
        {
            var reporter = new ProgressReporter(progressHandler);

            await SaveManager.SaveActiveSceneStatesAsync(
                progress => reporter.Report(progress * 0.2f)
            );

            await ExecuteSceneTransitionAsync(
                () => LoadUnitySceneAsync(
                    sceneName,
                    LoadSceneMode.Single,
                    progress => reporter.Report(
                        0.2f + progress * 0.6f
                    )
                )
            );

            await SaveManager.LoadActiveSceneStatesAsync(
                progress => reporter.Report(
                    0.8f + progress * 0.19f
                )
            );

            reporter.Complete();
        }

        private static async Task LoadSceneGroupInternalAsync(
            string mainScene,
            string[] additiveScenes,
            Action<float> progressHandler)
        {
            var reporter = new ProgressReporter(progressHandler);

            await SaveManager.SaveActiveSceneStatesAsync(
                progress => reporter.Report(progress * 0.2f)
            );

            await ExecuteSceneTransitionAsync(async () =>
            {
                int totalScenes = 1 + additiveScenes.Length;

                await LoadUnitySceneAsync(
                    mainScene,
                    LoadSceneMode.Single,
                    progress => reporter.Report(
                        0.2f + 0.6f * progress / totalScenes
                    )
                );

                for (int i = 0; i < additiveScenes.Length; i++)
                {
                    int sceneIndex = i + 1;

                    await LoadUnitySceneAsync(
                        additiveScenes[i],
                        LoadSceneMode.Additive,
                        progress => reporter.Report(
                            0.2f + 0.6f * (sceneIndex + progress) / totalScenes
                        )
                    );
                }

                Scene activeScene = SceneManager.GetSceneByName(mainScene);
                if (activeScene.IsValid() &&
                    activeScene.isLoaded &&
                    SceneManager.GetActiveScene() != activeScene &&
                    !SceneManager.SetActiveScene(activeScene))
                {
                    Debug.LogWarning(
                        $"[{nameof(SceneLoader)}] Unable to set scene '{mainScene}' as active."
                    );
                }
            });

            await SaveManager.LoadActiveSceneStatesAsync(
                progress => reporter.Report(
                    0.8f + progress * 0.19f
                )
            );

            reporter.Complete();
        }

        private static async Task LoadSceneAdditiveInternalAsync(
            string sceneName,
            bool setActive,
            Action<float> progressHandler)
        {
            Scene existingScene = SceneManager.GetSceneByName(sceneName);
            if (existingScene.IsValid() && existingScene.isLoaded)
            {
                Debug.LogWarning($"[{nameof(SceneLoader)}] Scene '{sceneName}' is already loaded. Skipping additive load.");

                if (setActive && SceneManager.GetActiveScene() != existingScene)
                {
                    if (!SceneManager.SetActiveScene(existingScene))
                        Debug.LogWarning($"[{nameof(SceneLoader)}] Unable to set scene '{sceneName}' as active.");
                }

                progressHandler?.Invoke(1f);
                return;
            }

            var reporter = new ProgressReporter(progressHandler);

            await ExecuteSceneTransitionAsync(
                () => LoadUnitySceneAsync(
                    sceneName,
                    LoadSceneMode.Additive,
                    progress => reporter.Report(progress * 0.8f)
                )
            );

            await SaveManager.LoadSceneStateAsync(
                sceneName,
                progress => reporter.Report(
                    0.8f + progress * 0.19f
                )
            );

            if (setActive)
            {
                Scene scene = SceneManager.GetSceneByName(sceneName);

                if (!scene.IsValid() || !scene.isLoaded)
                {
                    Debug.LogWarning(
                        $"[{nameof(SceneLoader)}] Scene '{sceneName}' was not loaded successfully; cannot set it as active."
                    );
                }
                else if (SceneManager.GetActiveScene() != scene &&
                         !SceneManager.SetActiveScene(scene))
                {
                    Debug.LogWarning(
                        $"[{nameof(SceneLoader)}] Unable to set scene '{sceneName}' as active."
                    );
                }
            }

            reporter.Complete();
        }

        private static async Task UnloadSceneAdditiveInternalAsync(
            string sceneName,
            Action<float> progressHandler)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);

            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogWarning(
                    $"[{nameof(SceneLoader)}] Scene '{sceneName}' is not loaded. Skipping unload."
                );
                progressHandler?.Invoke(1f);
                return;
            }

            if (SceneManager.sceneCount <= 1)
            {
                Debug.LogWarning(
                    $"[{nameof(SceneLoader)}] Cannot unload '{sceneName}' because it is the last loaded scene."
                );
                progressHandler?.Invoke(1f);
                return;
            }

            var reporter = new ProgressReporter(progressHandler);

            await SaveManager.SaveSceneStateAsync(
                sceneName,
                progress => reporter.Report(progress * 0.5f)
            );

            if (scene == SceneManager.GetActiveScene())
            {
                Scene fallbackScene = GetFallbackScene(scene);

                if (!fallbackScene.IsValid() ||
                    (SceneManager.GetActiveScene() != fallbackScene &&
                     !SceneManager.SetActiveScene(fallbackScene)))
                {
                    Debug.LogWarning(
                        $"[{nameof(SceneLoader)}] Unable to select another active scene before unloading '{sceneName}'. Skipping unload."
                    );
                    progressHandler?.Invoke(1f);
                    return;
                }
            }

            await ExecuteSceneTransitionAsync(
                () => UnloadUnitySceneAsync(
                    scene,
                    progress => reporter.Report(
                        0.5f + progress * 0.49f
                    )
                )
            );

            reporter.Complete();
        }

        private static Task LoadScenesWithoutStateInternalAsync(
            string[] targetSceneNames,
            Action<float> reportProgress)
        {
            return ExecuteSceneTransitionAsync(async () =>
            {
                var reporter = new ProgressReporter(reportProgress);

                if (targetSceneNames.Length == 1)
                {
                    await LoadUnitySceneAsync(
                        targetSceneNames[0],
                        LoadSceneMode.Single,
                        progress => reporter.Report(progress * 0.99f)
                    );

                    reporter.Complete();
                    return;
                }

                var targetSceneSet = new HashSet<string>(targetSceneNames);

                var scenesToLoad = targetSceneNames
                    .Where(sceneName =>
                    {
                        Scene scene = SceneManager.GetSceneByName(sceneName);
                        return !scene.IsValid() || !scene.isLoaded;
                    })
                    .ToArray();

                var scenesToUnload = new List<Scene>();

                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    Scene scene = SceneManager.GetSceneAt(i);

                    if (!scene.IsValid() || !scene.isLoaded)
                        continue;

                    if (scene.name == DontDestroyOnLoadSceneName)
                        continue;

                    if (!targetSceneSet.Contains(scene.name))
                        scenesToUnload.Add(scene);
                }

                int completedOperations = 0;
                int totalOperations = scenesToLoad.Length + scenesToUnload.Count;

                foreach (string sceneName in scenesToLoad)
                {
                    await LoadUnitySceneAsync(
                        sceneName,
                        LoadSceneMode.Additive,
                        progress => reporter.Report(
                            0.99f * (completedOperations + progress) /
                            Mathf.Max(1, totalOperations)
                        )
                    );

                    completedOperations++;
                }

                Scene activeScene = SceneManager.GetSceneByName(
                    targetSceneNames[0]
                );

                if (!activeScene.IsValid() || !activeScene.isLoaded)
                {
                    throw new InvalidOperationException(
                        $"Unable to set scene '{targetSceneNames[0]}' as active."
                    );
                }

                if (SceneManager.GetActiveScene() != activeScene &&
                    !SceneManager.SetActiveScene(activeScene))
                {
                    Debug.LogWarning(
                        $"[{nameof(SceneLoader)}] Unable to set scene '{targetSceneNames[0]}' as active."
                    );
                }

                foreach (Scene scene in scenesToUnload)
                {
                    await UnloadUnitySceneAsync(
                        scene,
                        progress => reporter.Report(
                            0.99f * (completedOperations + progress) /
                            Mathf.Max(1, totalOperations)
                        )
                    );

                    completedOperations++;
                }

                reporter.Complete();
            });
        }

        private static Task LoadUnitySceneAsync(
            string sceneName,
            LoadSceneMode loadSceneMode,
            Action<float> reportProgress = null)
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(
                sceneName,
                loadSceneMode
            );

            return WaitForOperation(
                operation,
                $"Unable to load scene '{sceneName}'.",
                reportProgress,
                true
            );
        }

        private static Task UnloadUnitySceneAsync(
            Scene scene,
            Action<float> reportProgress = null)
        {
            AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);

            return WaitForOperation(
                operation,
                $"Unable to unload scene '{scene.name}'.",
                reportProgress,
                false
            );
        }

        private static Scene GetFallbackScene(Scene excludedScene)
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);

                if (scene.IsValid() &&
                    scene.isLoaded &&
                    scene != excludedScene)
                {
                    return scene;
                }
            }

            return default;
        }

        #endregion

        #region Operation Management

        private static bool TryValidateSceneCall(
            string operationName,
            string sceneName,
            out Task failure)
        {
            if (string.IsNullOrWhiteSpace(sceneName))
            {
                string message = $"Cannot start '{operationName}'. Scene name is null or empty.";
                Debug.LogWarning($"[{nameof(SceneLoader)}] {message}");
                failure = Task.FromException(new ArgumentException(message, nameof(sceneName)));
                return true;
            }

            if (SaveManager.IsBusy)
            {
                string message =
                    $"Cannot start '{operationName}'. SaveManager is currently busy. " +
                    "Wait for it to complete.";
                Debug.LogWarning($"[{nameof(SceneLoader)}] {message}");
                failure = Task.FromException(new InvalidOperationException(message));
                return true;
            }

            failure = null;
            return false;
        }

        private static Task StartOperation(
            string operationName,
            Func<Task> operation,
            SceneOperation? sceneOperation = null)
        {
            if (s_isBusy)
            {
                string message =
                    $"Cannot start '{operationName}'. " +
                    $"Previous operation '{s_currentOperationName}' is still running. " +
                    "Wait for it to complete.";

                Debug.LogWarning($"[{nameof(SceneLoader)}] {message}");

                return Task.FromException(
                    new InvalidOperationException(message)
                );
            }

            s_isBusy = true;
            s_currentOperationName = operationName;

            return ExecuteOperation(operation, sceneOperation);
        }

        private static async Task ExecuteOperation(
            Func<Task> operation,
            SceneOperation? sceneOperation)
        {
            Exception error = null;

            try
            {
                if (sceneOperation.HasValue)
                {
                    InvokeEvent(
                        OnOperationStarted,
                        nameof(OnOperationStarted),
                        sceneOperation.Value
                    );
                }

                await operation();
            }
            catch (Exception ex)
            {
                error = ex;
                throw;
            }
            finally
            {
                s_currentOperationName = null;
                s_isBusy = false;

                if (sceneOperation.HasValue)
                {
                    InvokeEvent(
                        OnOperationCompleted,
                        nameof(OnOperationCompleted),
                        sceneOperation.Value,
                        error
                    );
                }
            }
        }

        #endregion

        #region Helpers

        private static async Task WaitForOperation(
            AsyncOperation operation,
            string errorMessage,
            Action<float> reportProgress,
            bool isLoading)
        {
            if (operation == null)
            {
                throw new InvalidOperationException(errorMessage);
            }

            while (!operation.isDone)
            {
                float progress = operation.progress;

                if (isLoading)
                {
                    progress = Mathf.Clamp01(progress / 0.9f) * 0.99f;
                }

                reportProgress?.Invoke(progress);

                await Task.Yield();
            }

            reportProgress?.Invoke(1f);
        }

        #region Event Helpers

        private static void InvokeEvent<T>(Action<T> callback, string eventName, T obj)
        {
            if (callback == null)
                return;

            foreach (Action<T> handler in callback.GetInvocationList())
            {
                try
                {
                    handler.Invoke(obj);
                }
                catch (Exception exception)
                {
                    Debug.LogException(
                        new Exception(
                            $"An exception occurred in '{eventName}' event handler.",
                            exception
                        )
                    );
                }
            }
        }

        private static void InvokeEvent<T1, T2>(
            Action<T1, T2> callback,
            string eventName,
            T1 arg1,
            T2 arg2)
        {
            if (callback == null)
                return;

            foreach (Action<T1, T2> handler in callback.GetInvocationList())
            {
                try
                {
                    handler.Invoke(arg1, arg2);
                }
                catch (Exception exception)
                {
                    Debug.LogException(
                        new Exception(
                            $"An exception occurred in '{eventName}' event handler.",
                            exception
                        )
                    );
                }
            }
        }

        #endregion

        #endregion

        #region Scene Transition Management

        private static async Task ExecuteSceneTransitionAsync(
            Func<Task> transition)
        {
            s_sceneTransitionDepth++;

            try
            {
                await transition();
            }
            finally
            {
                s_sceneTransitionDepth--;
            }
        }

        #endregion
    }
}