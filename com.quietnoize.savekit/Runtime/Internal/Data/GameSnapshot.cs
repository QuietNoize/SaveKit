namespace QuietNoize.SaveKit.Internal.Data
{
    using System;
    using UnityEngine;

    [Serializable]
    internal struct GameSnapshot
    {
        [SerializeField] private string m_gameVersion;
        [SerializeField] private string m_gameIdentifier;
        [SerializeField] private string[] m_activeScenes;
        [SerializeField] private SceneSnapshot[] m_sceneSnapshots;

        internal string GameVersion => m_gameVersion;
        internal string GameIdentifier => m_gameIdentifier;
        internal string[] ActiveScenes => m_activeScenes;
        internal SceneSnapshot[] SceneSnapshots => m_sceneSnapshots;

        internal GameSnapshot(string[] activeScenes, SceneSnapshot[] sceneSnapshots)
        {
            m_gameVersion = Application.version;
            m_gameIdentifier = Application.identifier;
            m_activeScenes = activeScenes;
            m_sceneSnapshots = sceneSnapshots;
        }
    }
}
