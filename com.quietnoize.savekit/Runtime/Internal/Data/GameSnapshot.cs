namespace QuietNoize.SaveKit.Internal.Data
{
    using System;
    using UnityEngine;
    using QuietNoize.SaveKit.Internal.Identity;

    [Serializable]
    internal struct GameSnapshot
    {
        [SerializeField] private string m_gameIdentifier;
        [SerializeField] private string m_gameDeveloper;
        [SerializeField] private string m_gameName;
        [SerializeField] private string m_gameVersion;
        [SerializeReference] private object m_metadata;
        [SerializeField] private long m_savedAtUnixMs;
        [SerializeField] private string[] m_activeScenes;
        [SerializeField] private SceneSnapshot[] m_sceneSnapshots;

        internal string GameIdentifier => m_gameIdentifier;
        internal string GameName => m_gameName;
        internal string GameVersion => m_gameVersion;
        internal string[] ActiveScenes => m_activeScenes;
        internal object Metadata => m_metadata;
        internal SceneSnapshot[] SceneSnapshots => m_sceneSnapshots;

        internal GameSnapshot(
            string[] activeScenes,
            SceneSnapshot[] sceneSnapshots,
            object metadata)
        {
            m_gameIdentifier = GameIdentity.Identifier;
            m_gameDeveloper = GameIdentity.Developer;
            m_gameName = GameIdentity.Name;
            m_gameVersion = GameIdentity.Version;
            m_metadata = metadata;
            m_savedAtUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            m_activeScenes = activeScenes;
            m_sceneSnapshots = sceneSnapshots;
        }

        internal SaveInfo ToSaveInfo(string filePath)
        {
            return new SaveInfo(
                m_gameIdentifier,
                m_gameDeveloper,
                m_gameName,
                m_gameVersion,
                m_metadata,
                m_savedAtUnixMs,
                filePath
            );
        }
    }
}