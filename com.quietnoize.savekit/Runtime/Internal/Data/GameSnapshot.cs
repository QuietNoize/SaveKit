namespace QuietNoize.SaveKit.Internal.Data
{
    using System;
    using UnityEngine;

    [Serializable]
    internal struct GameSnapshot
    {
        [SerializeField] private string[] m_activeScenes;
        [SerializeField] private SceneSnapshot[] m_sceneSnapshots;

        internal string[] ActiveScenes => m_activeScenes;
        internal SceneSnapshot[] SceneSnapshots => m_sceneSnapshots;

        internal GameSnapshot(string[] activeScenes, SceneSnapshot[] sceneSnapshots)
        {
            m_activeScenes = activeScenes;
            m_sceneSnapshots = sceneSnapshots;
        }
    }
}
