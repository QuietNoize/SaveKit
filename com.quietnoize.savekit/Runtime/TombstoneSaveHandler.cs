namespace QuietNoize.SaveKit
{
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using System;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal.Data;

    /// <summary>
    /// Represents a lightweight marker for a destroyed GameObject so its destroyed state
    /// continues to be tracked across subsequent saves and scene loads.
    /// </summary>
    [AddComponentMenu(""), DisallowMultipleComponent]
    public sealed class TombstoneSaveHandler : SaveHandlerBase
    {
        [SerializeField] private IdentifierBase m_identifier;
        [SerializeField] private int m_order;

        internal override int Order => m_order;

        void Awake()
        {
            gameObject.hideFlags = HideFlags.NotEditable | HideFlags.HideInHierarchy;
        }

        internal override bool TryGetSnapshot(out GameObjectSnapshot snapshot)
        {
            snapshot = new GameObjectSnapshot(
                string.Empty,
                m_identifier.Id,
                true,
                false,
                string.Empty,
                m_order,
                Array.Empty<ComponentSnapshot>()
            );

            return true;
        }

        internal static TombstoneSaveHandler Create(
            Type identifierType,
            string id, int order,
            string sceneName)
        {
            var tombstoneObject = new GameObject(
                $"{id}_Tombstone"
            );

            if (sceneName == "DontDestroyOnLoad")
            {
                DontDestroyOnLoad(tombstoneObject);
            }
            else if (!string.IsNullOrEmpty(sceneName))
            {
                var targetScene = SceneManager.GetSceneByName(sceneName);

                if (!targetScene.IsValid() || !targetScene.isLoaded)
                {
                    Debug.LogWarning(
                        $"[{nameof(TombstoneSaveHandler)}] " +
                        $"Target scene '{sceneName}' is invalid or not loaded."
                    );
                }
                else if (tombstoneObject.scene != targetScene)
                {
                    SceneManager.MoveGameObjectToScene(tombstoneObject, targetScene);
                }
            }

            var tombstone = tombstoneObject.AddComponent<TombstoneSaveHandler>();

            tombstone.m_identifier = (IdentifierBase)tombstoneObject.AddComponent(identifierType);
            tombstone.m_identifier.OverrideId(id);

            tombstone.m_order = order;

            return tombstone;
        }
    }
}
