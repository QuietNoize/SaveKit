namespace QuietNoize.SaveKit.Data
{
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Data;
    using System;
    using UnityEngine;

    /// <summary>
    /// Represents a snapshot of the current game state, including game information,
    /// active scenes, scene snapshots, and optional metadata.
    /// </summary>
    /// <remarks>
    /// The snapshot stores the game version and identifier at the time of its creation.
    /// Metadata can contain additional information associated with the save, such as
    /// a screenshot, playtime, or other save-related details.
    /// Metadata can be retrieved using <see cref="GetMetadata{T}"/>
    /// or <see cref="TryGetMetadata{T}"/>.
    /// </remarks>
    [Serializable]
    public struct GameSnapshot
    {
        [SerializeField] private string m_saveTitle;
        [SerializeField] private string m_gameIdentifier;
        [SerializeField] private string m_gameVersion;
        [SerializeField] private string[] m_activeScenes;
        [SerializeReference] private object m_metadata;
        [SerializeField] private SceneSnapshot[] m_sceneSnapshots;

        /// <summary>
        /// Gets the title of the save snapshot.
        /// </summary>
        public string SaveTitle => m_saveTitle;

        /// <summary>
        /// Gets the application identifier associated with the snapshot.
        /// </summary>
        public string GameIdentifier => m_gameIdentifier;

        /// <summary>
        /// Gets the game version at the time the snapshot was created.
        /// </summary>
        public string GameVersion => m_gameVersion;

        /// <summary>
        /// Gets the names of the scenes that were active when the snapshot was created.
        /// </summary>
        public string[] ActiveScenes => m_activeScenes;

        /// <summary>
        /// Gets the metadata associated with the snapshot.
        /// </summary>
        public object Metadata => m_metadata;

        internal SceneSnapshot[] SceneSnapshots => m_sceneSnapshots;

        internal GameSnapshot(
            string saveTitle,
            string[] activeScenes,
            SceneSnapshot[] sceneSnapshots,
            object metadata)
        {
            m_saveTitle = saveTitle;
            m_gameIdentifier = GameIdentity.Identifier;
            m_gameVersion = GameIdentity.Version;
            m_activeScenes = activeScenes;
            m_sceneSnapshots = sceneSnapshots;
            m_metadata = metadata;
        }

        /// <summary>
        /// Retrieves the metadata stored in the snapshot and casts it to the specified type.
        /// </summary>
        /// <typeparam name="T">The expected type of the metadata.</typeparam>
        /// <returns>The metadata cast to the specified type.</returns>
        /// <exception cref="InvalidCastException">
        /// Thrown if the metadata cannot be cast to the specified type.
        /// </exception>
        public T GetMetadata<T>()
        {
            return (T)m_metadata;
        }

        /// <summary>
        /// Attempts to retrieve the metadata stored in the snapshot as the specified type.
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
            if (m_metadata is T result)
            {
                metadata = result;
                return true;
            }

            metadata = default;
            return false;
        }
    }
}