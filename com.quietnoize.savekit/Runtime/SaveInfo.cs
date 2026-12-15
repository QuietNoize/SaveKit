namespace QuietNoize.SaveKit
{
    using System;
    using System.IO;

    /// <summary>
    /// Represents lightweight metadata and file location details for a saved game.
    /// </summary>
    /// <remarks>
    /// Use <see cref="SaveManager.GetAllSavesFromDirectory"/> or
    /// <see cref="SaveManager.GetAllSavesFromDirectoryAsync"/> to list available saves,
    /// and pass a <see cref="SaveInfo"/> instance to
    /// <see cref="SaveManager.LoadGameAsync(SaveInfo)"/> to load it, or to
    /// <see cref="SaveManager.DeleteSave(SaveInfo)"/> /
    /// <see cref="SaveManager.DeleteSaveAsync(SaveInfo)"/> to delete it.
    /// </remarks>
    public readonly struct SaveInfo
    {
        /// <summary>
        /// Gets the title of the save (file name without extension).
        /// </summary>
        public string SaveTitle { get; }

        /// <summary>
        /// Gets the application identifier associated with the save.
        /// </summary>
        public string GameIdentifier { get; }

        /// <summary>
        /// Gets the gameDev name at the time the save was created.
        /// </summary>
        public string GameDeveloper { get; }

        /// <summary>
        /// Gets the game name at the time the save was created.
        /// </summary>
        public string GameName { get; }

        /// <summary>
        /// Gets the game version at the time the save was created.
        /// </summary>
        public string GameVersion { get; }

        /// <summary>
        /// Gets the names of the scenes that were active when the save was created.
        /// </summary>
        public string[] ActiveScenes { get; }

        /// <summary>
        /// Gets the custom metadata object associated with the save, if any.
        /// </summary>
        public object Metadata { get; }

        /// <summary>
        /// Gets the full path to the save file on disk.
        /// </summary>
        public string FilePath { get; }

        internal SaveInfo(
            string gameIdentifier,
            string gameDeveloper,
            string gameName,
            string gameVersion,
            string[] activeScenes,
            object metadata,
            string filePath)
        {
            SaveTitle = Path.GetFileNameWithoutExtension(filePath);
            GameIdentifier = gameIdentifier;
            GameDeveloper = gameDeveloper;
            GameName = gameName;
            GameVersion = gameVersion;
            ActiveScenes = activeScenes;
            Metadata = metadata;
            FilePath = filePath;
        }

        /// <summary>
        /// Retrieves the metadata stored with the save and casts it to the specified type.
        /// </summary>
        /// <typeparam name="T">The expected type of the metadata.</typeparam>
        /// <returns>The metadata cast to the specified type.</returns>
        /// <exception cref="InvalidCastException">
        /// Thrown if the metadata cannot be cast to the specified type.
        /// </exception>
        public T GetMetadata<T>() => (T)Metadata;

        /// <summary>
        /// Attempts to retrieve the metadata stored with the save as the specified type.
        /// </summary>
        /// <typeparam name="T">The expected type of the metadata.</typeparam>
        /// <param name="metadata">
        /// When this method returns, contains the metadata if it is compatible with the specified type;
        /// otherwise, the default value of <typeparamref name="T"/>.
        /// </param>
        /// <returns>
        /// <see langword="true"/> if the metadata is compatible with the specified type;
        /// otherwise, <see langword="false"/>.
        /// </returns>
        public bool TryGetMetadata<T>(out T metadata)
        {
            if (Metadata is T result)
            {
                metadata = result;
                return true;
            }

            metadata = default;
            return false;
        }
    }
}