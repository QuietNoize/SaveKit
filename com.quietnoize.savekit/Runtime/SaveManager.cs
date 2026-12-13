namespace QuietNoize.SaveKit
{
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.IO;
    using QuietNoize.SaveKit.Internal.ReferenceManagement;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Threading.Tasks;
    using UnityEngine;
    using UnityEngine.SceneManagement;

    /// <summary>
    /// Provides methods for saving, loading, and restoring game state, including asynchronous operations and snapshot management.
    /// </summary>
    public static class SaveManager
    {
        #region Private State

        private class Runner : MonoBehaviour { }

        private static Runner s_runner;
        private static List<SceneSnapshot> s_sceneSnapshots = new();
        private static Task s_currentTask;
        private static string s_currentOperationName;
        private static bool s_isBusy;

        #endregion

        #region Events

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
        /// Invoked when an asynchronous snapshot retrieval operation starts.
        /// </summary>
        public static event Action OnGetAllSavesFromDirectoryStarted;

        /// <summary>
        /// Invoked when an asynchronous snapshot retrieval operation completes.
        /// </summary>
        public static event Action OnGetAllSavesFromDirectoryCompleted;

        /// <summary>
        /// Invoked when an asynchronous snapshot retrieval operation fails.
        /// </summary>
        /// <param name="exception">The exception that caused the operation to fail.</param>
        public static event Action<Exception> OnGetAllSavesFromDirectoryFailed;

        /// <summary>
        /// Invoked when an asynchronous snapshot retrieval operation completes successfully.
        /// </summary>
        public static event Action OnGetAllSavesFromDirectorySucceeded;

        /// <summary>
        /// Invoked when a delete operation starts.
        /// </summary>
        public static event Action OnDeleteStarted;

        /// <summary>
        /// Invoked when a delete operation completes.
        /// </summary>
        public static event Action OnDeleteCompleted;

        /// <summary>
        /// Invoked when a delete operation fails.
        /// </summary>
        /// <param name="exception">The exception that caused the delete operation to fail.</param>
        public static event Action<Exception> OnDeleteFailed;

        /// <summary>
        /// Invoked when a delete operation completes successfully.
        /// </summary>
        public static event Action OnDeleteSucceeded;

        /// <summary>
        /// Invoked when a save file's version differs from the current application version.
        /// </summary>
        public static event Action<string, string> OnVersionMismatch;

        #endregion

        #region Properties

        /// <summary>
        /// Indicates whether the manager is currently performing an operation.
        /// </summary>
        public static bool IsBusy => s_isBusy;

        #endregion

        #region Public API

        #region Save API

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(string pathToFile)
        {
            return SaveGameToFileAsync(pathToFile, null, false, null);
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
            return SaveGameToFileAsync(pathToFile, progressHandler, false, null);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="compress">Whether to compress the save file.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(
            string pathToFile,
            bool compress)
        {
            return SaveGameToFileAsync(pathToFile, null, compress, null);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="metadata">Optional metadata to associate with the save.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(
            string pathToFile,
            object metadata)
        {
            return SaveGameToFileAsync(pathToFile, null, false, metadata);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the save progress, ranging from 0 to 1.
        /// </param>
        /// <param name="metadata">Optional metadata to associate with the save.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(
            string pathToFile,
            Action<float> progressHandler,
            object metadata)
        {
            return SaveGameToFileAsync(pathToFile, progressHandler, false, metadata);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="compress">Whether to compress the save file.</param>
        /// <param name="metadata">Optional metadata to associate with the save.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static Task SaveGameToFileAsync(
            string pathToFile,
            bool compress,
            object metadata)
        {
            return SaveGameToFileAsync(pathToFile, null, compress, metadata);
        }

        /// <summary>
        /// Saves the current game state to a file.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the save progress, ranging from 0 to 1.
        /// </param>
        /// <param name="compress">Whether to compress the save file.</param>
        /// <param name="metadata">Optional metadata to associate with the save.</param>
        /// <returns>A task representing the asynchronous save operation.</returns>
        public static async Task SaveGameToFileAsync(
            string pathToFile,
            Action<float> progressHandler,
            bool compress,
            object metadata)
        {
            try
            {
                var reporter = new ProgressReporter(progressHandler);

                await StartOperation(
                    nameof(SaveGameToFileAsync),
                    SaveGameToFileAsyncRoutine(pathToFile, reporter, compress, metadata)
                );
            }
            catch (Exception ex)
            {
                InvokeEvent(OnSaveFailed, nameof(OnSaveFailed), ex);
                throw;
            }
            finally
            {
                InvokeEvent(OnSaveCompleted, nameof(OnSaveCompleted));
            }
        }

        #endregion

        #region Load API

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
        /// <exception cref="Exception">
        /// Thrown when an error occurs during the loading operation.
        /// </exception>
        public static async Task LoadGameFromFileAsync(
            string pathToFile,
            Action<float> progressHandler,
            bool ignoreVersionMismatch)
        {
            try
            {
                var reporter = new ProgressReporter(progressHandler);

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
            finally
            {
                InvokeEvent(OnLoadCompleted, nameof(OnLoadCompleted));
            }
        }

        /// <summary>
        /// Loads the game state from a save info, restoring the saved scenes and their states.
        /// </summary>
        /// <param name="saveInfo">The save info containing the path to the saved game state.</param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        public static Task LoadGameAsync(SaveInfo saveInfo)
        {
            return LoadGameAsync(saveInfo, null, false);
        }

        /// <summary>
        /// Loads the game state from a save info, restoring the saved scenes and their states.
        /// </summary>
        /// <param name="saveInfo">The save info containing the path to the saved game state.</param>
        /// <param name="progressHandler">
        /// A callback invoked with the load progress, ranging from 0 to 1.
        /// </param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        public static Task LoadGameAsync(
            SaveInfo saveInfo,
            Action<float> progressHandler)
        {
            return LoadGameAsync(saveInfo, progressHandler, false);
        }

        /// <summary>
        /// Loads the game state from a save info, restoring the saved scenes and their states.
        /// </summary>
        /// <param name="saveInfo">The save info containing the path to the saved game state.</param>
        /// <param name="ignoreVersionMismatch">
        /// Whether to continue loading even if the snapshot version differs from the current application version.
        /// </param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        public static Task LoadGameAsync(
            SaveInfo saveInfo,
            bool ignoreVersionMismatch)
        {
            return LoadGameAsync(saveInfo, null, ignoreVersionMismatch);
        }

        /// <summary>
        /// Loads the game state from a save info, restoring the saved scenes and their states.
        /// </summary>
        /// <param name="saveInfo">The save info containing the path to the saved game state.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the load progress, ranging from 0 to 1.
        /// </param>
        /// <param name="ignoreVersionMismatch">
        /// Whether to continue loading even if the snapshot version differs from the current application version.
        /// </param>
        /// <returns>A task representing the asynchronous load operation.</returns>
        /// <exception cref="Exception">
        /// Thrown when an error occurs during the loading operation.
        /// </exception>
        public static async Task LoadGameAsync(
            SaveInfo saveInfo,
            Action<float> progressHandler,
            bool ignoreVersionMismatch)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(saveInfo.FilePath))
                    throw new ArgumentException("SaveInfo file path cannot be null or empty.", nameof(saveInfo));

                var reporter = new ProgressReporter(progressHandler);

                await StartOperation(
                    nameof(LoadGameAsync),
                    LoadGameFromFileAsyncRoutine(saveInfo.FilePath, reporter, ignoreVersionMismatch)
                );
            }
            catch (Exception ex)
            {
                InvokeEvent(OnLoadFailed, nameof(OnLoadFailed), ex);
                throw;
            }
            finally
            {
                InvokeEvent(OnLoadCompleted, nameof(OnLoadCompleted));
            }
        }

        #endregion

        #region Delete API

        /// <summary>
        /// Deletes a save file at the specified path along with its backup and temporary files.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        public static void DeleteSaveFromPath(string pathToFile)
        {
            Log($"Starting operation '{nameof(DeleteSaveFromPath)}'.");

            s_isBusy = true;

            try
            {
                InvokeEvent(OnDeleteStarted, nameof(OnDeleteStarted));

                SaveFileIO.Delete(pathToFile);

                InvokeEvent(OnDeleteSucceeded, nameof(OnDeleteSucceeded));
                Log($"Operation '{nameof(DeleteSaveFromPath)}' completed successfully.");
            }
            catch (Exception ex)
            {
                InvokeEvent(OnDeleteFailed, nameof(OnDeleteFailed), ex);
                LogError($"Operation '{nameof(DeleteSaveFromPath)}' failed.");
                LogException(ex);
                throw;
            }
            finally
            {
                s_isBusy = false;
                InvokeEvent(OnDeleteCompleted, nameof(OnDeleteCompleted));
            }
        }

        /// <summary>
        /// Asynchronously deletes a save file at the specified path along with its backup and temporary files.
        /// </summary>
        /// <param name="pathToFile">The path to the save file.</param>
        /// <returns>A task representing the asynchronous delete operation.</returns>
        public static async Task DeleteSaveFromPathAsync(string pathToFile)
        {
            try
            {
                await StartOperation(
                    nameof(DeleteSaveFromPathAsync),
                    DeleteSaveFromPathAsyncRoutine(pathToFile)
                );
            }
            catch (Exception ex)
            {
                InvokeEvent(OnDeleteFailed, nameof(OnDeleteFailed), ex);
                throw;
            }
            finally
            {
                InvokeEvent(OnDeleteCompleted, nameof(OnDeleteCompleted));
            }
        }

        /// <summary>
        /// Deletes the save file represented by the specified <see cref="SaveInfo"/>.
        /// </summary>
        /// <param name="saveInfo">The save metadata containing the path to the save file.</param>
        public static void DeleteSave(SaveInfo saveInfo)
        {
            DeleteSaveFromPath(saveInfo.FilePath);
        }

        /// <summary>
        /// Asynchronously deletes the save file represented by the specified <see cref="SaveInfo"/>.
        /// </summary>
        /// <param name="saveInfo">The save metadata containing the path to the save file.</param>
        /// <returns>A task representing the asynchronous delete operation.</returns>
        public static async Task DeleteSaveAsync(SaveInfo saveInfo)
        {
            await DeleteSaveFromPathAsync(saveInfo.FilePath);
        }

        #endregion

        #region Snapshot API

        /// <summary>
        /// Retrieves all valid game snapshots from the specified directory.
        /// </summary>
        /// <param name="directoryPath">The path to the directory containing snapshot files.</param>
        /// <returns>An array of successfully deserialized game snapshots.</returns>
        /// <exception cref="Exception">
        /// Thrown when an error occurs while reading snapshot files.
        /// </exception>
        public static SaveInfo[] GetAllSavesFromDirectory(string directoryPath)
        {
            Log($"Starting operation '{nameof(GetAllSavesFromDirectory)}'.");

            s_isBusy = true;

            try
            {
                var fileDict = SaveFileIO.ReadAllWithPaths(directoryPath);
                if (fileDict == null || fileDict.Count == 0)
                    return Array.Empty<SaveInfo>();

                var results = new List<SaveInfo>(fileDict.Count);

                foreach (var pair in fileDict)
                {
                    if (!JsonSaveSerializer.TryFromJson<GameSnapshot>(pair.Value, out var snapshot))
                    {
                        LogWarning($"Failed to deserialize snapshot at '{pair.Key}'");
                        continue;
                    }

                    if (snapshot.GameIdentifier != GameIdentity.Identifier)
                    {
                        LogWarning($"The save file belongs to a different game: {snapshot.GameIdentifier}.");
                        continue;
                    }

                    results.Add(snapshot.ToSaveInfo(pair.Key));
                }

                Log(
                    $"Operation '{nameof(GetAllSavesFromDirectory)}' " +
                    "completed successfully."
                );
                return results.ToArray();
            }
            catch (Exception ex)
            {
                LogError($"Operation '{nameof(GetAllSavesFromDirectory)}' failed.");
                LogException(ex);
                throw;
            }
            finally
            {
                s_isBusy = false;
            }
        }

        /// <summary>
        /// Asynchronously retrieves all valid game snapshots from the specified directory.
        /// </summary>
        /// <param name="directoryPath">The path to the directory containing snapshot files.</param>
        /// <param name="progressHandler">
        /// An optional callback invoked with the retrieval progress, ranging from 0 to 1.
        /// </param>
        /// <returns>
        /// A task representing the asynchronous retrieval operation, containing an array
        /// of successfully deserialized game snapshots.
        /// </returns>
        /// <exception cref="Exception">
        /// Thrown when an error occurs during the retrieval operation.
        /// </exception>
        public static async Task<SaveInfo[]> GetAllSavesFromDirectoryAsync(
            string directoryPath,
            Action<float> progressHandler = null)
        {
            var results = new List<SaveInfo>();

            try
            {
                var reporter = new ProgressReporter(progressHandler);

                SaveInfo[] snapshots = await StartOperation<SaveInfo[]>(
                    nameof(GetAllSavesFromDirectoryAsync),
                    GetAllSavesFromDirectoryAsyncRoutine(
                        directoryPath,
                        reporter,
                        results,
                        () => InvokeEvent(
                            OnGetAllSavesFromDirectoryStarted,
                            nameof(OnGetAllSavesFromDirectoryStarted)
                        )
                    ),
                    () => Task.FromResult(results.ToArray())
                );

                InvokeEvent(
                    OnGetAllSavesFromDirectorySucceeded,
                    nameof(OnGetAllSavesFromDirectorySucceeded)
                );

                return snapshots;
            }
            catch (Exception ex)
            {
                InvokeEvent(
                    OnGetAllSavesFromDirectoryFailed,
                    nameof(OnGetAllSavesFromDirectoryFailed),
                    ex
                );

                LogException(ex);
                throw;
            }
            finally
            {
                InvokeEvent(
                    OnGetAllSavesFromDirectoryCompleted,
                    nameof(OnGetAllSavesFromDirectoryCompleted)
                );
            }
        }

        #endregion

        #endregion

        #region Internal API

        #region Scene Save API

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

        #endregion

        #region Scene Load API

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

        #endregion

        #region Save Operations

        #region Game Save

        private static IEnumerator SaveGameToFileAsyncRoutine(
            string pathToFile,
            ProgressReporter reporter,
            bool compress,
            object metadata)
        {
            InvokeEvent(OnSaveStarted, nameof(OnSaveStarted));

            string[] activeSceneNames = SceneLoader.GetLoadedSceneNames(true);

            yield return SaveSceneStatesAsyncRoutine(
                activeSceneNames,
                progress => reporter.Report(progress * 0.9f)
            );

            var snapshot = new GameSnapshot(
                activeSceneNames,
                s_sceneSnapshots.ToArray(),
                metadata
            );

            reporter.Report(0.95f);

            string json = JsonSaveSerializer.ToJson(snapshot, true);

            Task writeTask = SaveFileIO.WriteAsync(json, pathToFile, compress);
            yield return writeTask;

            InvokeEvent(OnSaveSucceeded, nameof(OnSaveSucceeded));
            reporter.Complete();
        }

        #endregion

        #endregion

        #region Load Operations

        #region Game Load

        private static IEnumerator LoadGameFromFileAsyncRoutine(
            string pathToFile,
            ProgressReporter reporter,
            bool ignoreVersionMismatch)
        {
            InvokeEvent(OnLoadStarted, nameof(OnLoadStarted));

            Task<string> readTask = SaveFileIO.ReadAsync(pathToFile);
            yield return readTask;

            reporter.Report(0.05f);

            GameSnapshot snapshot = JsonSaveSerializer.FromJson<GameSnapshot>(
                readTask.Result
            );

            yield return RestoreGameFromSnapshotAsyncRoutine(
                snapshot,
                reporter,
                ignoreVersionMismatch
            );
        }

        private static IEnumerator RestoreGameFromSnapshotAsyncRoutine(
            GameSnapshot snapshot,
            ProgressReporter reporter,
            bool ignoreVersionMismatch)
        {
            if (snapshot.GameIdentifier != GameIdentity.Identifier)
            {
                throw new InvalidOperationException(
                    $"The save file belongs to a different game: {snapshot.GameIdentifier}."
                );
            }

            if (!ignoreVersionMismatch && snapshot.GameVersion != GameIdentity.Version)
            {
                OnVersionMismatch?.Invoke(snapshot.GameVersion, GameIdentity.Version);

                throw new InvalidOperationException(
                    $"Save version mismatch: expected '{GameIdentity.Version}', got '{snapshot.GameVersion}'."
                );
            }

            s_sceneSnapshots = snapshot.SceneSnapshots.ToList();

            reporter.Report(0.1f);

            string[] activeScenes = snapshot.ActiveScenes;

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

        #endregion

        #endregion

        #region Snapshot Operations

        private static IEnumerator GetAllSavesFromDirectoryAsyncRoutine(
            string directoryPath,
            ProgressReporter reporter,
            List<SaveInfo> results,
            Action onStarted)
        {
            onStarted?.Invoke();

            var readAllTask = SaveFileIO.ReadAllWithPathsAsync(directoryPath);

            while (!readAllTask.IsCompleted)
            {
                yield return null;
            }

            if (readAllTask.IsFaulted)
            {
                throw readAllTask.Exception?.InnerException ?? readAllTask.Exception;
            }

            Dictionary<string, string> fileDict = readAllTask.Result;

            if (fileDict == null || fileDict.Count == 0)
                yield break;

            int processed = 0;
            int total = fileDict.Count;

            foreach (var pair in fileDict)
            {
                try
                {
                    if (!JsonSaveSerializer.TryFromJson<GameSnapshot>(pair.Value, out var snapshot))
                    {
                        LogWarning($"Failed to deserialize snapshot at '{pair.Key}'");
                        continue;
                    }

                    results.Add(snapshot.ToSaveInfo(pair.Key));
                }
                catch (Exception ex)
                {
                    LogWarning($"Failed to deserialize snapshot at '{pair.Key}': {ex.Message}");
                }

                processed++;
                reporter?.Report((float)processed / total);
            }
        }

        #endregion

        private static IEnumerator DeleteSaveFromPathAsyncRoutine(string pathToFile)
        {
            InvokeEvent(OnDeleteStarted, nameof(OnDeleteStarted));

            Task<bool> deleteTask = SaveFileIO.DeleteAsync(pathToFile);

            while (!deleteTask.IsCompleted)
            {
                yield return null;
            }

            if (deleteTask.IsFaulted)
            {
                throw deleteTask.Exception?.InnerException ?? deleteTask.Exception;
            }

            InvokeEvent(OnDeleteSucceeded, nameof(OnDeleteSucceeded));
        }

        #region Scene Save Operations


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

        #region Scene Load Operations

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

            var identifiersToDestroy = new List<IdentifierBase>();
            var handlersToDestroy = new List<GameObjectSaveHandler>();
            var tombstonesToDestroy = new List<TombstoneSaveHandler>();

            var objectSnapshotsToCreateObjects = new List<GameObjectSnapshot>();
            var objectSnapshotsToCreateTombstones = new List<GameObjectSnapshot>();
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
                        identifiersToDestroy.Add(targetIdentifier);
                        GameObject.Destroy(targetIdentifier.gameObject);
                    }
                }

                if (snapshot.IsDestroyed)
                {
                    objectSnapshotsToCreateTombstones.Add(snapshot);

                    if (targetHandler != null)
                    {
                        Log(
                            $"Destroying GameObject '{targetHandler.gameObject.name}' " +
                            $"(ID: {snapshot.Id})."
                        );

                        targetHandler.GetComponent<IdentifierBase>()?.UnregisterId();

                        handlersToDestroy.Add(targetHandler);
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

                        tombstonesToDestroy.Add(sameIdTombstone);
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
                tombstonesToDestroy.All(tombstone => tombstone == null)
                && identifiersToDestroy.All(identifier => identifier == null)
                && handlersToDestroy.All(handler => handler == null)
            );

            reportProgress(0.32f);

            // Stage 4: Instantiate missing GameObjects sequentially (32–52%).

            int totalObjectsToCreate = objectSnapshotsToCreateObjects.Count;
            int createdObjects = 0;

            var assetRefRegistry = AssetRefRegistryProvider.Registry;

            foreach (var snapshot in objectSnapshotsToCreateObjects)
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(snapshot.PrefabGuid))
                    {
                        throw new InvalidOperationException(
                            $"Unable to restore GameObject '{snapshot.Name}' (ID: {snapshot.Id}). " +
                            "Prefab GUID is null or empty."
                        );
                    }

                    if (assetRefRegistry == null
                        || !assetRefRegistry.TryGetValue(snapshot.PrefabGuid, out var asset)
                        || asset is not GameObject prefab)
                    {
                        throw new InvalidOperationException(
                            $"Unable to restore GameObject '{snapshot.Name}' (ID: {snapshot.Id}). " +
                            $"Prefab was not found in the registry with GUID '{snapshot.PrefabGuid}'."
                        );
                    }

                    Log(
                        $"Instantiating GameObject '{snapshot.Name}' " +
                        $"(ID: {snapshot.Id}, Prefab: '{prefab.name}')."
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

                yield return null;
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

                handlersToDestroy.Add(handler);
                GameObject.Destroy(handler.gameObject);
            }

            reportProgress(0.72f);

            // Stage 7: Wait for obsolete GameObjects to be destroyed (72–75%).

            yield return new WaitUntil(() =>
                handlersToDestroy.All(handler => handler == null)
            );

            reportProgress(0.75f);

            // Stage 8: Create tombstones for destroyed GameObjects (75–95%).

            int totalTombstones = objectSnapshotsToCreateTombstones.Count;
            int processedTombstones = 0;

            foreach (var snapshot in objectSnapshotsToCreateTombstones)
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
                        snapshot.Order,
                        sceneName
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

        #region Operation Lifecycle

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

        #endregion

        #region Coroutine Execution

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

        #endregion

        #region Helpers

        #region Runner Helper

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

        #endregion

        #region Scene Helpers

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

        #endregion

        #region Event Helpers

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