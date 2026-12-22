namespace QuietNoize.SaveKit
{
    using QuietNoize.SaveKit.Serialization;
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Data;
    using QuietNoize.SaveKit.Internal.Serialization;
    using QuietNoize.SaveKit.Internal.ReferenceManagement;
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
        /// <summary>
        /// Controls how <see cref="IPreLoadHandler"/> and <see cref="IPostLoadHandler"/> callbacks
        /// are invoked when restoring component snapshots.
        /// </summary>
        internal enum LoadCallbackMode
        {
            /// <summary>
            /// Calls <c>OnPreLoad</c> for all components, applies all snapshots,
            /// then calls <c>OnPostLoad</c> for all components.
            /// </summary>
            Batched,

            /// <summary>
            /// Calls <c>OnPreLoad</c>, applies the snapshot, and calls <c>OnPostLoad</c>
            /// for each component individually in order.
            /// </summary>
            PerComponent
        }

        [SerializeField] private IdentifierBase m_identifier;
        [SerializeField] private string m_prefabGuid;
        [SerializeField] private int m_order = 0;
        [SerializeField] private LoadCallbackMode m_loadCallbackMode = LoadCallbackMode.Batched;
        [SerializeReference] private List<ComponentSerializerDefinition> m_componentDefinitions = new();
        [SerializeField, HideInInspector] private bool m_isSceneObject;

        private List<ComponentSerializer> m_componentsToSave = new();

        private static bool s_isAppQuitting = false;

        internal override int Order => m_order;

        internal bool IsNested =>
            transform.parent != null &&
            transform.parent.GetComponentInParent<GameObjectSaveHandler>(true) != null;

        #region Unity Lifecycle

        void Awake()
        {
            if (IsNested)
            {
                Debug.LogWarning(
                    $"[{nameof(GameObjectSaveHandler)}] '{name}' is nested inside another " +
                    "GameObject Save Handler and will be ignored. " +
                    "Track its components on the parent handler instead.",
                    this);

                return;
            }

            SetupIdentifier();
            CreateComponentSerializers();

            foreach (var component in m_componentsToSave)
            {
                component.OnAwake();
            }
        }

        void OnDestroy()
        {
            if (s_isAppQuitting || SceneLoader.IsSceneTransitionInProgress)
                return;

#if UNITY_EDITOR
            if (EditorApplication.isPlaying &&
                !EditorApplication.isPlayingOrWillChangePlaymode)
                return;
#endif

            CreateTombstone();
        }

        #endregion

        #region Initialization

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            s_isAppQuitting = false;

            Application.quitting -= OnApplicationQuitting;
            Application.quitting += OnApplicationQuitting;
        }

        private static void OnApplicationQuitting()
        {
            s_isAppQuitting = true;
        }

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

            if (IsNested)
                return false;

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
                componentSnapshots.Add(
                    component.ToSnapshot(m_isSceneObject)
                );
            }

            snapshot = new GameObjectSnapshot(
                gameObject.name,
                m_identifier.Id,
                false,
                gameObject.activeSelf,
                m_prefabGuid,
                m_order,
                componentSnapshots.ToArray()
            );

            return true;
        }

        internal void ApplyComponentSnapshots(ComponentSnapshot[] snapshots)
        {
            if (IsNested)
                return;

            if (snapshots == null || snapshots.Length == 0)
            {
                Debug.LogWarning(
                    $"[{nameof(GameObjectSaveHandler)}] No component snapshots to apply on '{gameObject.name}'.",
                    gameObject
                );
                return;
            }

            List<Component> assignedComponents = new();
            List<(ComponentSerializer Serializer, ComponentSnapshot Snapshot)> resolvedEntries = new(snapshots.Length);

            foreach (var snapshot in snapshots)
            {
                Type componentType = TypeResolver.Resolve(snapshot.Type);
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

                var componentSerializer = m_componentsToSave.FirstOrDefault(s =>
                    s.ComponentType == componentType &&
                    s.LocalNumber == localNumber &&
                    s.OwnerChildIndex == snapshot.OwnerChildIndex);

                if (componentSerializer == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(GameObjectSaveHandler)}] Unable to restore component " +
                        $"'{componentType.Name}': component is not registered for saving.",
                        gameObject
                    );

                    continue;
                }

                GameObject owner = ResolveOwner(snapshot.OwnerChildIndex);

                if (owner == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(GameObjectSaveHandler)}] Child with index " +
                        $"{snapshot.OwnerChildIndex} was not found.", gameObject);
                    continue;
                }

                Component component = owner
                    .GetComponents(componentType)
                    .FirstOrDefault(c => !assignedComponents.Contains(c));

                if (component == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(GameObjectSaveHandler)}] Unable to restore component " +
                        $"'{componentType.Name}': component was not found on '{owner.name}'.",
                        owner
                    );

                    continue;
                }

                assignedComponents.Add(component);
                componentSerializer.OverrideComponent(component);
                resolvedEntries.Add((componentSerializer, snapshot));
            }

            if (m_loadCallbackMode == LoadCallbackMode.PerComponent)
            {
                foreach (var (serializer, snapshot) in resolvedEntries)
                {
                    serializer.OnPreLoad();
                    serializer.ApplySnapshot(snapshot);
                    serializer.OnPostLoad();
                }

                return;
            }

            foreach (var (serializer, _) in resolvedEntries)
            {
                serializer.OnPreLoad();
            }

            foreach (var (serializer, snapshot) in resolvedEntries)
            {
                serializer.ApplySnapshot(snapshot);
            }

            foreach (var (serializer, _) in resolvedEntries)
            {
                serializer.OnPostLoad();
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
            if (IsNested)
                return;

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

        private GameObject ResolveOwner(ulong ownerChildIndex)
        {
            if (ownerChildIndex == 0)
                return gameObject;

            SetupIdentifier();

            if (m_identifier == null)
                return null;

            return m_identifier.TryGetChild(ownerChildIndex, out GameObject child)
                ? child
                : null;
        }

        #endregion

        #region Editor

#if UNITY_EDITOR
        void OnValidate()
        {
            UpdateIsSceneObject();
            SetupIdentifier();
            UpdatePrefabGuid();
        }

        void Reset()
        {
            SetupIdentifier();
            UpdatePrefabGuid();
        }

        private void UpdateIsSceneObject()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (!EditorUtility.IsPersistent(this) && gameObject.scene.IsValid())
            {
                bool isInPrefabStage = PrefabStageUtility.GetPrefabStage(gameObject) != null;

                if (!isInPrefabStage && !m_isSceneObject)
                {
                    m_isSceneObject = true;
                    EditorUtility.SetDirty(this);
                }
                else if (isInPrefabStage && m_isSceneObject)
                {
                    m_isSceneObject = false;
                    EditorUtility.SetDirty(this);
                }
            }
            else if (m_isSceneObject)
            {
                m_isSceneObject = false;
                EditorUtility.SetDirty(this);
            }
        }

        internal void UpdatePrefabGuid()
        {
            if (IsNested)
            {
                SetGuid(string.Empty);
                return;
            }

            GameObject prefabAsset = GetPrefabAsset();

            if (prefabAsset == null)
                return;

            AssetRefRegistry registry = AssetRefRegistryProvider.Registry;

            if (registry == null)
                return;

            if (!registry.TryGetKey(prefabAsset, out string guid) || string.IsNullOrEmpty(guid))
                return;

            SetGuid(guid);

            void SetGuid(string value)
            {
                if (m_prefabGuid == value)
                    return;

                m_prefabGuid = value;
                EditorUtility.SetDirty(this);

                if (PrefabUtility.IsPartOfPrefabInstance(this))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            }

            GameObject GetPrefabAsset()
            {
                string assetPath = null;

                var prefabStage = PrefabStageUtility.GetPrefabStage(gameObject);

                if (prefabStage != null)
                    assetPath = prefabStage.assetPath;
                else if (PrefabUtility.IsPartOfPrefabAsset(gameObject))
                    assetPath = AssetDatabase.GetAssetPath(gameObject);
                else if (PrefabUtility.IsPartOfPrefabInstance(gameObject))
                    assetPath = PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(gameObject);

                return string.IsNullOrEmpty(assetPath)
                    ? null
                    : AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
            }
        }
#endif

        #endregion
    }
}