namespace QuietNoize.SaveKit.Internal.Data
{
    using System;
    using UnityEngine;

    [Serializable]
    internal struct GameSnapshot
    {
        [SerializeField] private string m_saveTitle;
        [SerializeField] private string m_gameIdentifier;
        [SerializeField] private string m_gameVersion;
        [SerializeField] private string[] m_activeScenes;
        [SerializeReference] private object m_metadata;
        [SerializeField] private SceneSnapshot[] m_sceneSnapshots;

        internal string SaveTitle => m_saveTitle;
        internal string GameIdentifier => m_gameIdentifier;
        internal string GameVersion => m_gameVersion;
        internal string[] ActiveScenes => m_activeScenes;
        internal object Metadata => m_metadata;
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

        internal SaveInfo ToSaveInfo(string filePath)
        {
            return new SaveInfo(
                m_saveTitle,
                m_gameIdentifier,
                m_gameVersion,
                m_activeScenes,
                m_metadata,
                filePath
            );
        }
    }
}