namespace QuietNoize.SaveKit
{
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal.IO;
    using QuietNoize.SaveKit.Internal.Serialization;

    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Provides methods for saving and loading the game state to and from files.
    /// </summary>
    public static class SaveManager
    {
        private class Runner : MonoBehaviour { }

        private static Runner s_runner;
        private static List<SceneSnapshot> s_sceneSnapshots = new();
        private static Task s_currentTask;
        private static string s_currentOperationName;
        private static bool s_isBusy;

        /// <summary>
        /// Invoked when a save operation starts.
        /// </summary>
        public static event Action OnSaveStarted;

        /// <summary>
        /// Invoked when a save operation completes.
        /// </summary>
        public static event Action OnSaveCompleted;

        /// <summary>
        /// Invoked when a save operation fails.
        /// </summary>
        /// <param name="exception">The exception that caused the save operation to fail.</param>
        public static event Action<Exception> OnSaveFailed;

        /// <summary>
        /// Invoked when a save operation completes successfully.
        /// </summary>
        public static event Action OnSaveSucceeded;

        /// <summary>
        /// Invoked when a load operation starts.
        /// </summary>
        public static event Action OnLoadStarted;

        /// <summary>
        /// Invoked when a load operation completes.
        /// </summary>
        public static event Action OnLoadCompleted;

        /// <summary>
        /// Invoked when a load operation fails.
        /// </summary>
        /// <param name="exception">The exception that caused the load operation to fail.</param>
        public static event Action<Exception> OnLoadFailed;

        /// <summary>
        /// Invoked when a load operation completes successfully.
        /// </summary>
        public static event Action OnLoadSucceeded;

        /// <summary>
        /// Invoked when a save file's version differs from the current application version.
        /// </summary>
        public static event Action<string, string> OnVersionMismatch;

        /// <summary>
        /// Indicates whether the manager is currently performing an operation.
        /// </summary>
        public static bool IsBusy => s_isBusy;

        #region Public API

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(string pathToFile)
        {
            return SaveGameToFileAsync(pathToFile, null, false);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="progressHandler">
        /// A callback invoked with the save progress, ranging from 0 to 1.
        /// </param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(
            string pathToFile,
            Action<float> progressHandler)
        {
            return SaveGameToFileAsync(pathToFile, progressHandler, false);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="compress">
        /// Whether to compress the save file.
        /// </param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(
            string pathToFile,
            bool compress)
        {
            return SaveGameToFileAsync(pathToFile, null, compress);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the save progress, ranging from 0 to 1.
        /// </param>
        /// <param name="compress">Whether to compress the save file.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(
            string pathToFile,
            Action<float> progressHandler,
            bool compress)
        {
            var reporter = new ProgressReporter(progressHandler);

            try
            {
                return StartOperation(
                    nameof(SaveGameToFileAsync),
                    SaveGameToFileAsyncRoutine(pathToFile, reporter, compress)
                );
            }
            catch (Exception ex)
            {
                InvokeEvent(OnSaveFailed, nameof(OnSaveFailed), ex);
                throw;
            }
        }

        /// <summary>
        /// Loads the game state from a file, restoring the active scenes and their saved states.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        public static Task LoadGameFromFileAsync(string pathToFile)
        {
            return LoadGameFromFileAsync(pathToFile, null, false);
        }

        /// <summary>
        /// Loads the game state from a file, restoring the active scenes and their saved states.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="progressHandler">
        /// A callback invoked with the load progress, ranging from 0 to 1.
        /// </param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        public static Task LoadGameFromFileAsync(
            string pathToFile,
            Action<float> progressHandler)
        {
            return LoadGameFromFileAsync(pathToFile, progressHandler, false);
        }

        /// <summary>
        /// Loads the game state from a file, restoring the active scenes and their saved states.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="ignoreVersionMismatch">
        /// Whether to continue loading even if the save version differs from the current application version.
        /// </param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        public static Task LoadGameFromFileAsync(
            string pathToFile,
            bool ignoreVersionMismatch)
        {
            return LoadGameFromFileAsync(pathToFile, null, ignoreVersionMismatch);
        }

        /// <summary>
        /// Loads the game state from a file, restoring the active scenes and their saved states.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the load progress, ranging from 0 to 1.
        /// </param>
        /// <param name="ignoreVersionMismatch">
        /// Whether to continue loading even if the save version differs from the current application version.
        /// </param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        public static async Task LoadGameFromFileAsync(
            string pathToFile,
            Action<float> progressHandler,
            bool ignoreVersionMismatch)
        {
            var reporter = new ProgressReporter(progressHandler);

            try
            {
                await StartOperation(
                    nameof(LoadGameFromFileAsync),
                    LoadGameFromFileAsyncRoutine(pathToFile, reporter, ignoreVersionMismatch)
                );
            }
            catch (Exception ex)
            {
                InvokeEvent(OnLoadFailed, nameof(OnLoadFailed), ex);
                throw;
            }
        }

        #endregion

        #region Internal Implementation

        internal static async Task SaveActiveSceneStatesAsync(
            Action<float> progressHandler = null,
            bool persistAcrossScenes = false)
        {
            var reporter = new ProgressReporter(progressHandler);

            await StartOperation(
                nameof(SaveActiveSceneStatesAsync),
                SaveActiveSceneStatesAsyncRoutine(
                    reporter.Report,
                    persistAcrossScenes
                )
            );

            reporter.Complete();
        }

        internal static async Task SaveSceneStateAsync(
            string sceneName,
            Action<float> progressHandler = null)
        {
            var reporter = new ProgressReporter(progressHandler);

            await StartOperation(
                nameof(SaveSceneStateAsync),
                SaveSceneStateAsyncRoutine(
                    sceneName,
                    reporter.Report
                )
            );

            reporter.Complete();
        }

        internal static async Task LoadActiveSceneStatesAsync(
            Action<float> progressHandler = null,
            bool persistAcrossScenes = false)
        {
            var reporter = new ProgressReporter(progressHandler);

            await StartOperation(
                nameof(LoadActiveSceneStatesAsync),
                LoadActiveSceneStatesAsyncRoutine(
                    reporter.Report,
                    persistAcrossScenes
                )
            );

            reporter.Complete();
        }

        internal static async Task LoadSceneStateAsync(
            string sceneName,
            Action<float> progressHandler = null)
        {
            var reporter = new ProgressReporter(progressHandler);

            await StartOperation(
                nameof(LoadSceneStateAsync),
                LoadSceneStateAsyncRoutine(
                    sceneName,
                    reporter.Report
                )
            );

            reporter.Complete();
        }

        #endregion

        #region Game Operations

        private static IEnumerator SaveGameToFileAsyncRoutine(
            string pathToFile,
            ProgressReporter reporter,
            bool compress)
        {
            try
            {
                InvokeEvent(OnSaveStarted, nameof(OnSaveStarted));

                string[] activeSceneNames = SceneLoader.GetLoadedSceneNames(true);

                yield return SaveSceneStatesAsyncRoutine(
                    activeSceneNames,
                    progress => reporter.Report(progress * 0.9f)
                );

                var snapshot = new GameSnapshot(
                    activeSceneNames,
                    s_sceneSnapshots.ToArray()
                );

                reporter.Report(0.95f);

                string json = JsonSaveSerializer.ToJson(snapshot);

                Task writeTask = SaveFileIO.WriteAsync(json, pathToFile, compress);
                yield return writeTask;

                InvokeEvent(OnSaveSucceeded, nameof(OnSaveSucceeded));
                reporter.Complete();
            }
            finally
            {
                InvokeEvent(OnSaveCompleted, nameof(OnSaveCompleted));
            }
        }

        private static IEnumerator LoadGameFromFileAsyncRoutine(
            string pathToFile,
            ProgressReporter reporter,
            bool ignoreVersionMismatch)
        {
            try
            {
                InvokeEvent(OnLoadStarted, nameof(OnLoadStarted));

                Task<string> readTask = SaveFileIO.ReadAsync(pathToFile);
                yield return readTask;

                string json = readTask.Result;

                reporter.Report(0.05f);

                var gameSnapshot = JsonSaveSerializer.FromJson<GameSnapshot>(json);

                if (gameSnapshot.GameIdentifier != Application.identifier)
                {
                    throw new InvalidOperationException(
                        "The save file belongs to a different game."
                    );
                }

                if (!ignoreVersionMismatch && gameSnapshot.GameVersion != Application.version)
                {
                    OnVersionMismatch?.Invoke(gameSnapshot.GameVersion, Application.version);

                    throw new InvalidOperationException(
                        $"Save version mismatch: expected '{Application.version}', got '{gameSnapshot.GameVersion}'."
                    );
                }

                s_sceneSnapshots = gameSnapshot.SceneSnapshots.ToList();

                reporter.Report(0.1f);

                string[] activeScenes = gameSnapshot.ActiveScenes;

                yield return SceneLoader.LoadScenesWithoutStateAsync(
                    activeScenes,
                    progress => reporter.Report(
                        0.1f + progress * 0.15f
                    )
                );

                reporter.Report(0.25f);

                yield return LoadSceneStatesAsyncRoutine(
                    activeScenes,
                    progress => reporter.Report(
                        0.25f + progress * 0.74f
                    )
                );

                InvokeEvent(OnLoadSucceeded, nameof(OnLoadSucceeded));
                reporter.Complete();
            }
            finally
            {
                InvokeEvent(OnLoadCompleted, nameof(OnLoadCompleted));
            }
        }

        #endregion

        #region Save Scene States

        private static IEnumerator SaveSceneStateAsyncRoutine(
            string sceneName,
            Action<float> reportProgress)
        {
            Log($"Saving scene state '{sceneName}'.");

            // Stage 1: Preparation (0–10%)

            bool isDontDestroyOnLoad =
                sceneName == SceneLoader.DontDestroyOnLoadSceneName;

            Scene targetScene = default;

            if (!isDontDestroyOnLoad)
            {
                targetScene = SceneManager.GetSceneByName(sceneName);

                if (!targetScene.IsValid() || !targetScene.isLoaded)
                {
                    throw new InvalidOperationException(
                        $"Scene '{sceneName}' is not loaded."
                    );
                }
            }

            var sortedHandlers = GameObject
                .FindObjectsByType<SaveHandlerBase>(FindObjectsInactive.Include)
                .Where(component => BelongsToScene(
                    component.gameObject,
                    sceneName,
                    targetScene
                ))
                .OrderBy(handler => handler.Order)
                .ToArray();

            Log(
                $"Found {sortedHandlers.Length} save handlers " +
                $"in scene '{sceneName}'."
            );

            var gameObjectSnapshots = new List<GameObjectSnapshot>();
            var exceptions = new List<Exception>();

            int processedHandlers = 0;
            int totalHandlers = sortedHandlers.Length;

            reportProgress(0.1f);

            // Stage 2: Snapshot Creation (10–90%)

            foreach (var handler in sortedHandlers)
            {
                try
                {
                    if (!handler.TryGetSnapshot(out var snapshot))
                    {
                        exceptions.Add(new InvalidOperationException(
                            $"Failed to create snapshot for GameObject '{handler.gameObject.name}' " +
                            $"using '{handler.GetType().Name}'."
                        ));

                        continue;
                    }

                    gameObjectSnapshots.Add(snapshot);
                }
                catch (Exception ex)
                {
                    exceptions.Add(new InvalidOperationException(
                        $"Failed to save GameObject '{handler.gameObject.name}' " +
                        $"using '{handler.GetType().Name}'.",
                        ex
                    ));
                }
                finally
                {
                    processedHandlers++;

                    float progress = totalHandlers > 0
                        ? (float)processedHandlers / totalHandlers
                        : 1f;

                    reportProgress(0.1f + progress * 0.8f);
                }
            }

            // Stage 3: Validation (90–95%)

            reportProgress(0.9f);

            if (exceptions.Count > 0)
            {
                throw new AggregateException(
                    "Failed to save scene because some objects could not be serialized.",
                    exceptions
                );
            }

            reportProgress(0.95f);

            // Stage 4: Snapshot Registration (95–100%)

            var sceneSnapshot = new SceneSnapshot(
                sceneName,
                gameObjectSnapshots.ToArray()
            );

            int snapshotIndex = s_sceneSnapshots.FindIndex(
                s => s.Name == sceneName
            );

            if (snapshotIndex >= 0)
                s_sceneSnapshots[snapshotIndex] = sceneSnapshot;
            else
                s_sceneSnapshots.Add(sceneSnapshot);

            // Stage 5: Completion (100%)

            Log(
                $"Scene state '{sceneName}' saved successfully. " +
                $"GameObjects: {gameObjectSnapshots.Count}."
            );

            reportProgress(1f);
            yield break;
        }

        private static IEnumerator SaveActiveSceneStatesAsyncRoutine(
            Action<float> reportProgress,
            bool persistAcrossScenes)
        {
            string[] activeSceneNames = SceneLoader.GetLoadedSceneNames(
                persistAcrossScenes
            );

            yield return SaveSceneStatesAsyncRoutine(
                activeSceneNames,
                reportProgress
            );
        }

        private static IEnumerator SaveSceneStatesAsyncRoutine(
            string[] sceneNames,
            Action<float> reportProgress)
        {
            if (sceneNames.Length == 0)
            {
                reportProgress(1f);
                yield break;
            }

            for (int i = 0; i < sceneNames.Length; i++)
            {
                int sceneIndex = i;

                yield return SaveSceneStateAsyncRoutine(
                    sceneNames[i],
                    progress => reportProgress(
                        (sceneIndex + progress) / sceneNames.Length
                    )
                );
            }

            reportProgress(1f);
        }

        #endregion

        #region Load Scene States

        private static IEnumerator LoadSceneStateAsyncRoutine(
    string sceneName,
    Action<float> reportProgress)
        {
            Log($"Loading scene state '{sceneName}'.");

            // Stage 1: Preparation (0–10%)

            bool isDontDestroyOnLoad =
                sceneName == SceneLoader.DontDestroyOnLoadSceneName;

            Scene targetScene = default;

            if (!isDontDestroyOnLoad)
            {
                targetScene = SceneManager.GetSceneByName(sceneName);

                if (!targetScene.IsValid() || !targetScene.isLoaded)
                {
                    throw new InvalidOperationException(
                        $"Scene '{sceneName}' is not loaded."
                    );
                }
            }

            reportProgress(0.02f);

            int snapshotIndex = s_sceneSnapshots.FindIndex(
                s => s.Name == sceneName
            );

            if (snapshotIndex == -1)
            {
                Log(
                    $"[{nameof(SaveManager)}] No saved state found for scene '{sceneName}'. " +
                    "Skipping restoration."
                );

                reportProgress(1f);
                yield break;
            }

            var targetSceneSnapshot = s_sceneSnapshots[snapshotIndex];

            reportProgress(0.05f);

            var allSaveHandlers = GameObject
                .FindObjectsByType<GameObjectSaveHandler>(FindObjectsInactive.Include)
                .Where(handler => BelongsToScene(
                    handler.gameObject,
                    sceneName,
                    targetScene
                ))
                .ToArray();

            var exceptions = new List<Exception>();

            var sortedGameObjectSnapshots = targetSceneSnapshot
                .GameObjectSnapshots
                .OrderBy(s => s.Order)
                .ToArray();

            var identifiersToDestroyed = new List<IdentifierBase>();
            var handlersToDestroyed = new List<GameObjectSaveHandler>();
            var tombstonesToDestroyed = new List<TombstoneSaveHandler>();

            var objectSnapshotsToCreateObjects = new List<GameObjectSnapshot>();
            var objectSnaphsotsToCreateTombstones = new List<GameObjectSnapshot>();
            var objectsToRestore = new List<(GameObjectSaveHandler Handler, GameObjectSnapshot Snapshot)>();

            var processedHandlers = new HashSet<GameObjectSaveHandler>();

            int totalSnapshots = sortedGameObjectSnapshots.Length;
            int processedSnapshots = 0;

            reportProgress(0.1f);

            // Stage 2: Reconcile existing objects with saved snapshots (10–30%).

            foreach (var snapshot in sortedGameObjectSnapshots)
            {
                GameObjectSaveHandler targetHandler = null;
                TombstoneSaveHandler sameIdTombstone = null;

                bool identifierFound = IdentifierBase.TryGetIdentifierById<IdentifierBase>(
                    snapshot.Id,
                    out var targetIdentifier
                );

                if (identifierFound)
                {
                    targetHandler = targetIdentifier.GetComponent<GameObjectSaveHandler>();
                    sameIdTombstone = targetIdentifier.GetComponent<TombstoneSaveHandler>();

                    if (targetHandler == null && sameIdTombstone == null)
                    {
                        Log(
                            $"Destroying Identifier '{targetIdentifier.gameObject.name}' " +
                            $"(ID: {snapshot.Id})."
                        );

                        targetIdentifier.UnregisterId();
                        identifiersToDestroyed.Add(targetIdentifier);
                        GameObject.Destroy(targetIdentifier.gameObject);
                    }
                }

                if (snapshot.IsDestroyed)
                {
                    objectSnaphsotsToCreateTombstones.Add(snapshot);

                    if (targetHandler != null)
                    {
                        Log(
                            $"Destroying GameObject '{targetHandler.gameObject.name}' " +
                            $"(ID: {snapshot.Id})."
                        );

                        targetHandler.GetComponent<IdentifierBase>()?.UnregisterId();

                        handlersToDestroyed.Add(targetHandler);
                        GameObject.Destroy(targetHandler.gameObject);
                    }
                }
                else
                {
                    if (targetHandler != null)
                    {
                        processedHandlers.Add(targetHandler);
                        objectsToRestore.Add((targetHandler, snapshot));
                    }
                    else
                    {
                        objectSnapshotsToCreateObjects.Add(snapshot);
                    }

                    if (sameIdTombstone != null)
                    {
                        Log(
                            $"Destroying Tombstone '{sameIdTombstone.gameObject.name}' " +
                            $"(ID: {snapshot.Id})."
                        );

                        sameIdTombstone.GetComponent<IdentifierBase>()?.UnregisterId();

                        tombstonesToDestroyed.Add(sameIdTombstone);
                        GameObject.Destroy(sameIdTombstone.gameObject);
                    }
                }

                processedSnapshots++;

                reportProgress(
                    0.1f + 0.2f * processedSnapshots / Mathf.Max(1, totalSnapshots)
                );
            }

            // Stage 3: Wait for scheduled destructions (30–32%).

            yield return new WaitUntil(() =>
                tombstonesToDestroyed.All(tombstone => tombstone == null)
                && identifiersToDestroyed.All(identifier => identifier == null)
                && handlersToDestroyed.All(handler => handler == null)
            );

            reportProgress(0.32f);

            // Stage 4: Instantiate missing GameObjects (32–52%).

            int totalObjectsToCreate = objectSnapshotsToCreateObjects.Count;
            int createdObjects = 0;

            foreach (var snapshot in objectSnapshotsToCreateObjects)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(snapshot.PrefabPath))
                    {
                        throw new InvalidOperationException(
                            $"Unable to restore GameObject '{snapshot.Name}' (ID: {snapshot.Id}). " +
                            "Prefab path is null or empty."
                        );
                    }

                    var prefab = Resources.Load<GameObject>(snapshot.PrefabPath);

                    if (prefab == null)
                    {
                        throw new InvalidOperationException(
                            $"Unable to restore GameObject '{snapshot.Name}' (ID: {snapshot.Id}). " +
                            $"Prefab was not found at path '{snapshot.PrefabPath}'."
                        );
                    }

                    Log(
                        $"Instantiating GameObject '{snapshot.Name}' " +
                        $"(ID: {snapshot.Id}, Prefab: '{snapshot.PrefabPath}')."
                    );

                    var handlerObject = GameObject.Instantiate(prefab);

                    if (isDontDestroyOnLoad)
                    {
                        GameObject.DontDestroyOnLoad(handlerObject);
                    }
                    else
                    {
                        SceneManager.MoveGameObjectToScene(
                            handlerObject,
                            targetScene
                        );
                    }

                    handlerObject.name = snapshot.Name;

                    var targetHandler = handlerObject.GetComponent<GameObjectSaveHandler>();

                    if (targetHandler == null)
                    {
                        targetHandler = handlerObject.AddComponent<GameObjectSaveHandler>();
                    }

                    var handlerIdentifier = handlerObject.GetComponent<IdentifierBase>();

                    if (handlerIdentifier == null)
                    {
                        handlerIdentifier = handlerObject.AddComponent<StringIdentifier>();
                    }

                    handlerIdentifier.OverrideId(snapshot.Id);

                    processedHandlers.Add(targetHandler);
                    objectsToRestore.Add((targetHandler, snapshot));
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
                finally
                {
                    createdObjects++;

                    reportProgress(
                        0.32f + 0.2f * createdObjects / Mathf.Max(1, totalObjectsToCreate)
                    );
                }
            }

            reportProgress(0.52f);

            // Stage 5: Restore component snapshots (52–62%).

            objectsToRestore.Sort((a, b) => a.Snapshot.Order.CompareTo(b.Snapshot.Order));

            int totalObjectsToRestore = objectsToRestore.Count;
            int restoredObjects = 0;

            foreach (var (handler, snapshot) in objectsToRestore)
            {
                try
                {
                    handler.gameObject.name = snapshot.Name;
                    handler.ApplyComponentSnapshots(snapshot.ComponentSnapshots);
                    handler.gameObject.SetActive(snapshot.IsEnabled);
                }
                catch (Exception ex)
                {
                    exceptions.Add(ex);
                }
                finally
                {
                    restoredObjects++;

                    reportProgress(
                        0.52f + 0.1f * restoredObjects / Mathf.Max(1, totalObjectsToRestore)
                    );
                }
            }

            reportProgress(0.62f);

            // Stage 6: Destroy obsolete GameObjects (62–72%).

            foreach (var handler in allSaveHandlers)
            {
                if (handler == null || processedHandlers.Contains(handler))
                    continue;

                Log(
                    $"Destroying obsolete GameObject '{handler.gameObject.name}' " +
                    $"(ID: {handler.GetComponent<IdentifierBase>()?.Id})."
                );

                handler.GetComponent<IdentifierBase>()?.UnregisterId();

                handlersToDestroyed.Add(handler);
                GameObject.Destroy(handler.gameObject);
            }

            reportProgress(0.72f);

            // Stage 7: Wait for obsolete GameObjects to be destroyed (72–75%).

            yield return new WaitUntil(() =>
                handlersToDestroyed.All(handler => handler == null)
            );

            reportProgress(0.75f);

            // Stage 8: Create tombstones for destroyed GameObjects (75–95%).

            int totalTombstones = objectSnaphsotsToCreateTombstones.Count;
            int processedTombstones = 0;

            foreach (var snapshot in objectSnaphsotsToCreateTombstones)
            {
                TombstoneSaveHandler tombstone = null;

                if (IdentifierBase.TryGetIdentifierById<IdentifierBase>(
                    snapshot.Id,
                    out var tombStoneIdentifier))
                {
                    tombstone = tombStoneIdentifier.GetComponent<TombstoneSaveHandler>();
                }

                if (tombstone == null)
                {
                    if (tombStoneIdentifier != null)
                    {
                        tombStoneIdentifier.UnregisterId();
                        GameObject.Destroy(tombStoneIdentifier.gameObject);

                        yield return new WaitUntil(() =>
                            tombStoneIdentifier == null
                        );
                    }

                    TombstoneSaveHandler.Create(
                        typeof(StringIdentifier),
                        snapshot.Id,
                        snapshot.Order
                    );
                }

                processedTombstones++;

                reportProgress(
                    0.75f + 0.2f * processedTombstones / Mathf.Max(1, totalTombstones)
                );
            }

            reportProgress(0.99f);

            if (exceptions.Count > 0)
            {
                throw new AggregateException(
                    "Failed to load scene because some objects could not be deserialized.",
                    exceptions
                );
            }

            reportProgress(1f);
            yield break;
        }

        private static IEnumerator LoadActiveSceneStatesAsyncRoutine(
            Action<float> reportProgress,
            bool persistAcrossScenes)
        {
            string[] activeSceneNames = SceneLoader.GetLoadedSceneNames(
                persistAcrossScenes
            );

            yield return LoadSceneStatesAsyncRoutine(
                activeSceneNames,
                reportProgress
            );
        }

        private static IEnumerator LoadSceneStatesAsyncRoutine(
            string[] sceneNames,
            Action<float> reportProgress)
        {
            if (sceneNames.Length == 0)
            {
                reportProgress(1f);
                yield break;
            }

            for (int i = 0; i < sceneNames.Length; i++)
            {
                int sceneIndex = i;

                yield return LoadSceneStateAsyncRoutine(
                    sceneNames[i],
                    progress => reportProgress(
                        (sceneIndex + progress) / sceneNames.Length
                    )
                );
            }

            reportProgress(1f);
        }

        #endregion

        #region Operation Management

        private static Task StartOperation(
            string operationName,
            IEnumerator routine)
        {
            return StartOperation(
                operationName,
                routine,
                () => Task.FromResult(true)
            );
        }

        private static Task<T> StartOperation<T>(
            string operationName,
            IEnumerator routine,
            Func<Task<T>> getResult)
        {
            s_isBusy = true;

            Log($"Starting operation '{operationName}'.");

            if (s_currentTask != null && !s_currentTask.IsCompleted)
            {
                string message =
                    $"Cannot start '{operationName}'. " +
                    $"Previous operation '{s_currentOperationName}' is still running. " +
                    "Wait for it to complete.";

                LogWarning($"[{nameof(SaveManager)}] {message}");

                return Task.FromException<T>(
                    new InvalidOperationException(message)
                );
            }

            var completion = new TaskCompletionSource<T>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            s_currentTask = completion.Task;
            s_currentOperationName = operationName;
            s_isBusy = true;

            try
            {
                GetRunner().StartCoroutine(
                    ExecuteOperation(routine, completion, getResult)
                );
            }
            catch (Exception ex)
            {
                LogException(ex);

                completion.TrySetException(ex);

                s_currentOperationName = null;
                s_isBusy = false;
            }

            return completion.Task;
        }

        private static IEnumerator ExecuteOperation<T>(
            IEnumerator routine,
            TaskCompletionSource<T> completion,
            Func<Task<T>> getResult)
        {
            var routines = new Stack<IEnumerator>();
            routines.Push(routine);

            Exception operationException = null;
            Task<T> resultTask = null;

            while (routines.Count > 0 && operationException == null)
            {
                IEnumerator currentRoutine = routines.Peek();

                bool hasNext = false;
                object current = null;

                try
                {
                    hasNext = currentRoutine.MoveNext();

                    if (hasNext)
                        current = currentRoutine.Current;
                }
                catch (Exception ex)
                {
                    operationException = ex;
                }

                if (operationException != null)
                    break;

                if (!hasNext)
                {
                    routines.Pop();

                    try
                    {
                        (currentRoutine as IDisposable)?.Dispose();
                    }
                    catch (Exception ex)
                    {
                        operationException = ex;
                    }

                    continue;
                }

                if (current is IEnumerator nestedRoutine)
                {
                    routines.Push(nestedRoutine);
                    continue;
                }

                if (current is Task task)
                {
                    yield return new WaitUntil(() => task.IsCompleted);

                    if (task.IsFaulted)
                        operationException = task.Exception.GetBaseException();
                    else if (task.IsCanceled)
                        operationException = new TaskCanceledException(task);

                    continue;
                }

                yield return current;
            }

            if (operationException == null)
            {
                try
                {
                    resultTask = getResult();
                }
                catch (Exception ex)
                {
                    operationException = ex;
                }
            }

            if (operationException == null)
            {
                yield return new WaitUntil(() => resultTask.IsCompleted);

                if (resultTask.IsFaulted)
                    operationException = resultTask.Exception.GetBaseException();
                else if (resultTask.IsCanceled)
                    operationException = new TaskCanceledException(resultTask);
            }

            while (routines.Count > 0)
            {
                IEnumerator pendingRoutine = routines.Pop();

                try
                {
                    (pendingRoutine as IDisposable)?.Dispose();
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex, s_runner);
                }
            }

            if (operationException != null)
            {
                LogError($"Operation '{s_currentOperationName}' failed.");
                LogException(operationException);

                completion.TrySetException(operationException);
            }
            else
            {
                completion.TrySetResult(resultTask.Result);

                Log(
                    $"Operation '{s_currentOperationName}' " +
                    "completed successfully."
                );
            }

            s_currentOperationName = null;
            s_isBusy = false;
        }

        #endregion

        #region Helpers

        private static Runner GetRunner()
        {
            if (s_runner == null)
            {
                s_runner = GameObject.FindAnyObjectByType<Runner>();

                if (s_runner == null)
                {
                    var runnerObject = new GameObject("SaveManagerRunner");

                    runnerObject.hideFlags =
                        HideFlags.HideInHierarchy |
                        HideFlags.NotEditable;

                    GameObject.DontDestroyOnLoad(runnerObject);

                    s_runner = runnerObject.AddComponent<Runner>();
                }
            }

            return s_runner;
        }

        private static bool BelongsToScene(
            GameObject gameObject,
            string sceneName,
            Scene targetScene)
        {
            Scene objectScene = gameObject.scene;

            if (!objectScene.IsValid())
                return false;

            if (sceneName == SceneLoader.DontDestroyOnLoadSceneName)
            {
                return objectScene.name ==
                    SceneLoader.DontDestroyOnLoadSceneName;
            }

            return objectScene == targetScene;
        }

        private static void InvokeEvent(Action callback, string eventName)
        {
            if (callback == null)
                return;

            foreach (Action handler in callback.GetInvocationList())
            {
                try
                {
                    handler.Invoke();
                }
                catch (Exception exception)
                {
                    LogException(new Exception(
                        $"An exception occurred in '{eventName}' event handler.",
                        exception
                    ));
                }
            }
        }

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
                    LogException(new Exception(
                        $"An exception occurred in '{eventName}' event handler.",
                        exception
                    ));
                }
            }
        }

        #endregion

        #region Logging

        private static void Log(string message)
        {
            Debug.Log($"[SaveKit] {message}", s_runner);
        }

        private static void LogWarning(string message)
        {
            Debug.LogWarning($"[SaveKit] {message}", s_runner);
        }

        private static void LogError(string message)
        {
            Debug.LogError($"[SaveKit] {message}", s_runner);
        }

        private static void LogException(Exception exception)
        {
            Debug.LogException(exception, s_runner);
        }

        #endregion
    }
}
