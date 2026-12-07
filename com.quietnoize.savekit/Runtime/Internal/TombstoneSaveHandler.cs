namespace QuietNoize.SaveKit.Internal
{
    using UnityEngine;
    using UnityEngine.SceneManagement;
    using System;
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal.Data;

    [AddComponentMenu(""), DisallowMultipleComponent]
    internal sealed class TombstoneSaveHandler : SaveHandlerBase
    {
        [SerializeField] private IdentifierBase m_identifier;
        [SerializeField] private int m_order;

        internal override int Order => m_order;

        void Awake()
        {
            //gameObject.hideFlags = HideFlags.NotEditable | HideFlags.HideInHierarchy;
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

                if (targetScene.IsValid() && targetScene.isLoaded && tombstoneObject.scene != targetScene)
                {
                    SceneManager.MoveGameObjectToScene(tombstoneObject, targetScene);
                }
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                else
                {
                    Debug.LogWarning(
                        $"[{nameof(TombstoneSaveHandler)}] Failed to move '{tombstoneObject.name}' to scene '{sceneName}' (IsValid={targetScene.IsValid()}, isLoaded={targetScene.isLoaded})."
                    );
                }
#endif
            }

            var tombstone = tombstoneObject.AddComponent<TombstoneSaveHandler>();

            tombstone.m_identifier = (IdentifierBase)tombstoneObject.AddComponent(identifierType);
            tombstone.m_identifier.OverrideId(id);

            tombstone.m_order = order;

            return tombstone;
        }
    }
}
