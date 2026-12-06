namespace QuietNoize.SaveKit
{
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using QuietNoize.SaveKit.Serialization;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;

#if UNITY_EDITOR
    using UnityEditor;
    using UnityEditor.SceneManagement;
#endif

    /// <summary>
    /// Manages the serialization and restoration of a GameObject's state.
    /// </summary>
    [AddComponentMenu("SaveKit/GameObject Save Handler"), DisallowMultipleComponent]
    public sealed class GameObjectSaveHandler : SaveHandlerBase
    {
        [SerializeField] private IdentifierBase m_identifier;
        [SerializeField] private string m_prefabPath;
        [SerializeField] private int m_order = 0;
        [SerializeReference] private List<ComponentSerializerDefinition> m_componentDefinitions = new();

        private List<ComponentSerializer> m_componentsToSave = new();

#if UNITY_EDITOR
        private const int ChildOrderStep = 1000;
#endif

        internal override int Order => m_order;

        #region Unity Lifecycle

        void Awake()
        {
            SetupIdentifier();
            CreateComponentSerializers();

            foreach (var component in m_componentsToSave)
            {
                component.OnAwake();
            }
        }

        void OnDestroy()
        {
#if UNITY_EDITOR
            if (UnityEditor.EditorApplication.isPlaying &&
                !UnityEditor.EditorApplication.isPlayingOrWillChangePlaymode)
                return;
#endif

            if (SceneLoader.IsSceneTransitionInProgress)
                return;

            CreateTombstone();
        }

        #endregion

        #region Initialization

        private void CreateComponentSerializers()
        {
            m_componentsToSave.Clear();

            foreach (var definition in m_componentDefinitions)
            {
                var componentSerializer = definition.ToSerializer();

                if (componentSerializer == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(GameObjectSaveHandler)}] " +
                        $"Failed to create serializer for {definition.GetType().Name}.",
                        this
                    );
                    continue;
                }

                m_componentsToSave.Add(componentSerializer);
            }
        }

        #endregion

        #region Serialization

        internal override bool TryGetSnapshot(out GameObjectSnapshot snapshot)
        {
            snapshot = default;

            if (m_identifier == null)
            {
                Debug.LogError(
                    $"[{nameof(GameObjectSaveHandler)}] Unable to save GameObject '{gameObject.name}': missing identifier.",
                    gameObject
                );

                return false;
            }

            List<ComponentSnapshot> componentSnapshots = new();

            foreach (var component in m_componentsToSave)
            {
                componentSnapshots.Add(component.ToSnapshot());
            }

            snapshot = new GameObjectSnapshot(
                gameObject.name,
                m_identifier.Id,
                false,
                gameObject.activeSelf,
                m_prefabPath,
                m_order,
                componentSnapshots.ToArray()
            );

            return true;
        }

        internal void ApplyComponentSnapshots(ComponentSnapshot[] snapshots)
        {
            if (snapshots == null || snapshots.Length == 0)
            {
                Debug.LogWarning(
                    $"[{nameof(GameObjectSaveHandler)}] No component snapshots to apply on '{gameObject.name}'.",
                    gameObject
                );
                return;
            }

            List<Component> assignedComponents = new();

            foreach (var snapshot in snapshots)
            {
                Type componentType = Type.GetType(snapshot.Type);
                uint localNumber = snapshot.LocalNumber;

                if (componentType == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(GameObjectSaveHandler)}] Unable to restore component: " +
                        $"type '{snapshot.Type}' could not be found.",
                        gameObject
                    );

                    continue;
                }

                var componentSerializer = m_componentsToSave
                    .FirstOrDefault(s =>
                        s.ComponentType == componentType &&
                        s.LocalNumber == localNumber
                    );

                if (componentSerializer == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(GameObjectSaveHandler)}] Unable to restore component " +
                        $"'{componentType.Name}': component is not registered for saving.",
                        gameObject
                    );

                    continue;
                }

                Component component = gameObject
                    .GetComponents(componentType)
                    .FirstOrDefault(c => !assignedComponents.Contains(c));

                if (component == null)
                {
                    component = gameObject.AddComponent(componentType);
                }

                assignedComponents.Add(component);
                componentSerializer.OverrideComponent(component);

                componentSerializer.OnPreLoad();
                componentSerializer.ApplySnapshot(snapshot);
                componentSerializer.OnPostLoad();
            }
        }

        #endregion

        #region Identifier Management

        private void SetupIdentifier()
        {
            if (m_identifier == null)
            {
                m_identifier = GetComponent<IdentifierBase>();
            }
        }

        private void CreateTombstone()
        {
            if (m_identifier == null)
            {
                Debug.LogError(
                    $"[{nameof(GameObjectSaveHandler)}] Cannot create tombstone for '{gameObject.name}': m_identifier is null.",
                    gameObject
                );
                return;
            }

            Type identifierType = m_identifier.GetType();
            string id = m_identifier.Id;

            m_identifier.UnregisterId();

            string sceneName = gameObject.scene.name;

            TombstoneSaveHandler.Create(
                identifierType,
                id,
                m_order,
                sceneName);
        }

        #endregion

        #region Editor

#if UNITY_EDITOR
        void OnValidate()
        {
            SetupIdentifier();
            UpdatePrefabPath();
        }

        void Reset()
        {
            SetupIdentifier();
            UpdatePrefabPath();
            UpdateChildLoadOrder();
        }

        private void UpdatePrefabPath()
        {
            string assetPath = null;

            var prefabStage = PrefabStageUtility.GetPrefabStage(gameObject);

            if (prefabStage != null)
            {
                assetPath = prefabStage.assetPath;
            }
            else if (PrefabUtility.IsPartOfPrefabAsset(gameObject))
            {
                assetPath = AssetDatabase.GetAssetPath(gameObject);
            }

            if (string.IsNullOrEmpty(assetPath))
                return;

            const string resourcesFolder = "/Resources/";

            int resourcesIndex = assetPath.LastIndexOf(
                resourcesFolder,
                StringComparison.OrdinalIgnoreCase
            );

            if (resourcesIndex < 0)
                return;

            m_prefabPath = assetPath.Substring(
                resourcesIndex + resourcesFolder.Length
            );

            m_prefabPath = System.IO.Path.ChangeExtension(m_prefabPath, null);
        }

        private void UpdateChildLoadOrder()
        {
            if (string.IsNullOrEmpty(m_prefabPath))
                return;

            int depth = GetHierarchyDepth(transform, out Transform mainParent);

            int baseOrder = 0;
            if (mainParent != null &&
                mainParent.TryGetComponent<GameObjectSaveHandler>(out var rootHandler))
            {
                baseOrder = rootHandler.Order;
            }

            int calculatedOrder = baseOrder + depth * ChildOrderStep;

            if (m_order != calculatedOrder)
            {
                m_order = calculatedOrder;
                EditorUtility.SetDirty(this);
            }
        }

        private static int GetHierarchyDepth(Transform target, out Transform mainParent)
        {
            int depth = 0;
            mainParent = null;

            Transform current = target.parent;
            while (current != null)
            {
                mainParent = current;
                depth++;
                current = current.parent;
            }

            return depth;
        }
#endif

        #endregion
    }
}
