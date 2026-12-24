namespace QuietNoize.SaveKit.Identification
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;
    using UnityEngine.SceneManagement;

#if UNITY_EDITOR
    using UnityEditor;
    using UnityEditor.SceneManagement;
#endif

    /// <summary>
    /// Defines the base class for components that assign and manage unique identifiers.
    /// </summary>
    [ExecuteAlways, DisallowMultipleComponent]
    public abstract class IdentifierBase : MonoBehaviour
    {
        [Serializable]
        private class ChildIdEntry
        {
            [SerializeField] private ulong m_id;
            [SerializeField] private GameObject m_child;

            public ulong Id => m_id;
            public GameObject Child => m_child;

            public ChildIdEntry(ulong id, GameObject child)
            {
                m_id = id;
                m_child = child;
            }
        }

        [SerializeField] private ChildIdEntry[] m_childIdEntries = Array.Empty<ChildIdEntry>();

        private Dictionary<ulong, GameObject> m_childIdObjectDict = new();
        private Dictionary<GameObject, ulong> m_childIdKeyDict = new();

        protected static readonly Dictionary<string, IdentifierBase> s_pool = new();

        public abstract string Id { get; }
        protected abstract bool IsIdAssigned { get; }
        protected virtual bool CanGenerateId { get; } = true;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            s_pool.Clear();
        }

        protected virtual void Awake()
        {
            BuildChildIdDict();
            Register();
        }

        private void UpdateChildEntries()
        {
            if (Application.isPlaying)
                return;

            var childEntries = new List<ChildIdEntry>(m_childIdEntries?.Length ?? 0);
            var seenChildren = new HashSet<GameObject>();
            var usedIds = new HashSet<ulong>();
            var entriesNeedingNewId = new List<ChildIdEntry>();

            if (m_childIdEntries != null)
            {
                foreach (var entry in m_childIdEntries)
                {
                    if (entry == null || entry.Child == null)
                        continue;

                    if (entry.Child == gameObject || !entry.Child.transform.IsChildOf(transform))
                        continue;

                    if (!seenChildren.Add(entry.Child))
                        continue;

                    if (entry.Id != 0 && usedIds.Add(entry.Id))
                    {
                        childEntries.Add(entry);
                    }
                    else
                    {
                        entriesNeedingNewId.Add(entry);
                    }
                }
            }

            ulong nextId = 1;
            foreach (var conflicted in entriesNeedingNewId)
            {
                nextId = GetNextFreeChildId(usedIds, nextId);
                childEntries.Add(new ChildIdEntry(nextId, conflicted.Child));
            }

            Transform[] childTransforms = transform.GetComponentsInChildren<Transform>(true);
            foreach (Transform childTransform in childTransforms)
            {
                if (childTransform == transform)
                    continue;

                GameObject childObject = childTransform.gameObject;
                if (!seenChildren.Add(childObject))
                    continue;

                nextId = GetNextFreeChildId(usedIds, nextId);
                childEntries.Add(new ChildIdEntry(nextId, childObject));
            }

            childEntries.Sort((a, b) => a.Id.CompareTo(b.Id));
            m_childIdEntries = childEntries.ToArray();
        }

        private void BuildChildIdDict()
        {
            m_childIdObjectDict.Clear();
            m_childIdKeyDict.Clear();

            foreach (var childIdEntry in m_childIdEntries)
            {
                ulong id = childIdEntry.Id;
                GameObject child = childIdEntry.Child;

                m_childIdObjectDict[id] = child;
                m_childIdKeyDict[child] = id;
            }
        }

        public static T GetIdentifierById<T>(string id)
            where T : IdentifierBase
        {
            T identifier = null;

            if (s_pool.TryGetValue(id, out var value))
                identifier = (T)value;

            return identifier;
        }

        public static bool TryGetIdentifierById<T>(string id, out T identifier)
            where T : IdentifierBase
        {
            identifier = GetIdentifierById<T>(id);
            return identifier != null;
        }

        internal void UnregisterId()
        {
            Unregister();
        }

        internal bool TryGetChild(ulong id, out GameObject child)
        {
            if (m_childIdEntries != null)
            {
                foreach (var entry in m_childIdEntries)
                {
                    if (entry != null && entry.Id == id)
                    {
                        child = entry.Child;
                        return child != null;
                    }
                }
            }

            child = null;
            return false;
        }

        internal bool TryGetChildId(GameObject child, out ulong id)
        {
            if (child != null && m_childIdEntries != null)
            {
                foreach (var entry in m_childIdEntries)
                {
                    if (entry != null && entry.Child == child)
                    {
                        id = entry.Id;
                        return true;
                    }
                }
            }

            id = 0;
            return false;
        }

#if UNITY_EDITOR
        [InitializeOnLoadMethod]
        private static void InitializeEditorRegistry()
        {
            EditorApplication.delayCall += RebuildPoolInEditor;

            EditorApplication.hierarchyChanged += RebuildPoolInEditor;
            EditorSceneManager.sceneOpened += OnSceneOpened;
        }

        private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
        {
            RebuildPoolInEditor();
        }

        private static void RebuildPoolInEditor()
        {
            s_pool.Clear();

            var identifiers = Resources.FindObjectsOfTypeAll<IdentifierBase>();

            foreach (var identifier in identifiers)
            {
                if (identifier == null)
                    continue;

                var scene = identifier.gameObject.scene;

                if (!scene.IsValid() || !scene.isLoaded)
                    continue;

                identifier.Register();
                identifier.UpdateChildEntries();
            }
        }

        protected virtual void OnValidate()
        {
            Unregister();
            Register();
        }
#endif

        protected virtual void OnDestroy()
        {
            Unregister();
        }

        protected abstract void Register();
        protected abstract void Unregister();
        protected abstract bool HasCollision(out IdentifierBase sameIdIdentifier);
        protected abstract void SetId(string id);
        internal abstract void OverrideId(string id);

        private static ulong GetNextFreeChildId(HashSet<ulong> usedIds, ulong startFrom)
        {
            ulong candidate = startFrom == 0 ? 1 : startFrom;
            while (!usedIds.Add(candidate))
                candidate++;

            return candidate;
        }
    }

    /// <summary>
    /// Provides a base implementation for identifiers that store their values using a specified type.
    /// </summary>
    public abstract class IdentifierBase<T> : IdentifierBase
    {
        [SerializeField] protected T m_id = default;

        protected sealed override void Register()
        {
#if UNITY_EDITOR
            if (EditorApplication.isPlaying &&
                !EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            if (IsInPrefabAssetOrStage())
            {
                if (!CanGenerateId)
                {
                    ResetId();
                    return;
                }

                if (!IsIdAssigned)
                    m_id = GenerateNewId();

                return;
            }
#endif

            if (!IsIdAssigned)
            {
                if (!CanGenerateId)
                    return;

                m_id = GenerateNewId();

                if (!IsIdAssigned)
                {
                    Debug.LogError(
                        $"[{GetType().Name}] Failed to generate a valid identifier for {gameObject.name}!",
                        gameObject
                    );
                    return;
                }
            }
            else if (HasCollision(out var sameIdIdentifier))
            {
                if (sameIdIdentifier.gameObject.scene.name == "DontDestroyOnLoad")
                {
                    Destroy(gameObject);
                    return;
                }

                Debug.LogWarning(
                    $"[{GetType().Name}] Identifier collision detected! " +
                    $"Current: {gameObject.name} " +
                    $"Conflicting: {sameIdIdentifier.gameObject.name} ({sameIdIdentifier.GetType().Name}) " +
                    $"ID: {Id}",
                    gameObject
                );

                if (!CanGenerateId)
                    return;

                m_id = GenerateNewId();

                if (!IsIdAssigned)
                {
                    Debug.LogError(
                        $"[{GetType().Name}] Failed to generate a valid identifier for {gameObject.name}!",
                        gameObject
                    );
                    return;
                }
            }

            s_pool[Id] = this;
        }

        protected sealed override void Unregister()
        {
            var keysToRemove = new List<string>();

            foreach (var pair in s_pool)
            {
                if (pair.Value == null || pair.Value == this)
                    keysToRemove.Add(pair.Key);
            }

            foreach (var key in keysToRemove)
                s_pool.Remove(key);
        }

        protected sealed override bool HasCollision(out IdentifierBase sameIdIdentifier)
        {
            sameIdIdentifier = null;

            if (!s_pool.TryGetValue(Id, out var identifier))
                return false;

            if (identifier == null)
            {
                s_pool.Remove(Id);
                return false;
            }

            if (identifier == this)
                return false;

            sameIdIdentifier = identifier;
            return true;
        }

        internal sealed override void OverrideId(string id)
        {
            Unregister();
            SetId(id);
            Register();
        }

        protected sealed override void SetId(string id)
        {
            m_id = GetTypedId(id);
        }

        protected abstract T GenerateNewId();
        protected abstract T GetTypedId(string idString);

        protected virtual void ResetId()
        {
            m_id = default;
        }

        protected bool IsInPrefabAssetOrStage()
        {
#if UNITY_EDITOR
            if (PrefabUtility.IsPartOfPrefabAsset(gameObject))
                return true;

            if (PrefabStageUtility.GetPrefabStage(gameObject) != null)
                return true;
#endif
            return false;
        }

    }
}