namespace QuietNoize.SaveKit
{
    using QuietNoize.SaveKit.Internal.Data;
    using System;
    using System.IO;
    using UnityEngine;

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
        [SerializeField, HideInInspector] private readonly string m_gameIdentifier;
        [SerializeField, HideInInspector] private readonly string m_gameDeveloper;
        [SerializeField, HideInInspector] private readonly string m_gameName;
        [SerializeField, HideInInspector] private readonly string m_gameVersion;
        [SerializeReference, HideInInspector] private readonly object m_metadata;
        [SerializeField, HideInInspector] private readonly long m_savedAtUnixMs;
        private readonly string m_filePath;

        /// <summary>
        /// Gets the title of the save (file name without extension).
        /// </summary>
        public string SaveTitle => Path.GetFileNameWithoutExtension(m_filePath);

        /// <summary>
        /// Gets the application identifier associated with the save.
        /// </summary>
        public string GameIdentifier => m_gameIdentifier;

        /// <summary>
        /// Gets the gameDev name at the time the save was created.
        /// </summary>
        public string GameDeveloper => m_gameDeveloper;

        /// <summary>
        /// Gets the game name at the time the save was created.
        /// </summary>
        public string GameName => m_gameName;

        /// <summary>
        /// Gets the game version at the time the save was created.
        /// </summary>
        public string GameVersion => m_gameVersion;

        /// <summary>
        /// Gets the custom metadata object associated with the save, if any.
        /// </summary>
        public object Metadata => m_metadata;

        /// <summary>
        /// Gets the local date and time when the save was created.
        /// </summary>
        public DateTimeOffset SavedAt => DateTimeOffset.FromUnixTimeMilliseconds(m_savedAtUnixMs).ToLocalTime();

        /// <summary>
        /// Gets the full path to the save file on disk.
        /// </summary>
        public string FilePath => m_filePath;

        internal SaveInfo(
            string gameIdentifier,
            string gameDeveloper,
            string gameName,
            string gameVersion,
            object metadata,
            long savedAt,
            string filePath)
        {
            m_gameIdentifier = gameIdentifier;
            m_gameDeveloper = gameDeveloper;
            m_gameName = gameName;
            m_gameVersion = gameVersion;
            m_savedAtUnixMs = savedAt;
            m_metadata = metadata;
            m_filePath = filePath;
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