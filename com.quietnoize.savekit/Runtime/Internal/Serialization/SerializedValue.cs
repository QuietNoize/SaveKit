namespace QuietNoize.SaveKit.Internal.Serialization
{
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.ReferenceManagement;
    using System;
    using System.Reflection;
    using UnityEngine;

    [Serializable]
    internal sealed class SerializedValue
    {
        private enum ReferenceKind : byte
        {
            None = 0,
            Asset = 1,
            SceneObject = 2
        }

        [Serializable]
        private class ValueWrapper<T>
        {
            public T Value;

            public ValueWrapper(T value)
            {
                Value = value;
            }
        }

        [Serializable]
        private struct SceneRefPayload
        {
            public string IdentifierId;
            public int ComponentIndex;
            public bool HasChild;
            public int ChildNumber;

            public SceneRefPayload(
                string identifierId,
                int componentIndex,
                bool hasChild,
                int childNumber)
            {
                IdentifierId = identifierId;
                ComponentIndex = componentIndex;
                HasChild = hasChild;
                ChildNumber = childNumber;
            }
        }

        [SerializeField] private string m_type;
        [SerializeField] private string m_json;
        [SerializeField] private ReferenceKind m_refKind;

        public string TypeName => m_type;
        public string Json => m_json;

        private SerializedValue(string type, string json, ReferenceKind refKind = ReferenceKind.None)
        {
            m_type = type;
            m_json = json;
            m_refKind = refKind;
        }

        public static SerializedValue FromObject(object value)
        {
            if (value == null)
                return new SerializedValue(null, null);

            if (value is UnityEngine.Object unityObject)
                return FromUnityObject(unityObject);

            var valueType = value.GetType();
            var wrapperType = typeof(ValueWrapper<>).MakeGenericType(valueType);
            object wrapper = Activator.CreateInstance(wrapperType, value);
            string json = JsonSaveSerializer.ToJson(wrapper);

            return new SerializedValue(
                valueType.FullName,
                json,
                ReferenceKind.None
            );
        }

        private static SerializedValue FromUnityObject(UnityEngine.Object unityObject)
        {
            if (unityObject == null)
                return new SerializedValue(null, null);

            AssetRefRegistry registry = AssetRefRegistryProvider.Registry;
            if (registry != null && registry.TryGetKey(unityObject, out string key))
            {
                string json = JsonSaveSerializer.ToJson(new ValueWrapper<string>(key));
                return new SerializedValue(
                    unityObject.GetType().FullName,
                    json,
                    ReferenceKind.Asset
                );
            }

            if (unityObject is GameObject gameObject)
                return FromSceneObject(gameObject, null);

            if (unityObject is Component component)
                return FromSceneObject(component.gameObject, component);

            Debug.LogWarning(
                $"[{nameof(SerializedValue)}] '{unityObject.name}' " +
                $"({unityObject.GetType().Name}) is not a registered asset " +
                "and cannot be saved. The reference will be saved as null."
            );

            return new SerializedValue(null, null);
        }

        private static SerializedValue FromSceneObject(GameObject targetObject, Component targetComponent)
        {
            if (targetObject == null)
                return new SerializedValue(null, null);

            if (!targetObject.scene.IsValid())
            {
                Debug.LogWarning(
                    $"[{nameof(SerializedValue)}] '{targetObject.name}' is a prefab asset " +
                    "not registered in AssetRefRegistry. The reference will be saved as null."
                );
                return new SerializedValue(null, null);
            }

            if (!TryGetSceneOwner(
                targetObject,
                out string rootId,
                out bool hasChild,
                out int childNumber))
            {
                string targetName = targetComponent != null
                    ? $"{targetObject.name} ({targetComponent.GetType().Name})"
                    : targetObject.name;

                Debug.LogWarning(
                    $"[{nameof(SerializedValue)}] Scene object '{targetName}' has no valid " +
                    $"{nameof(IdentifierBase)} and is not a tracked child " +
                    $"(no {nameof(ChildIdentifier)} with a number). " +
                    "The reference will be saved as null."
                );
                return new SerializedValue(null, null);
            }

            int componentIndex = -1;
            Type savedType = typeof(GameObject);

            if (targetComponent != null)
            {
                savedType = targetComponent.GetType();
                Component[] components = targetObject.GetComponents(savedType);
                componentIndex = Array.IndexOf(components, targetComponent);
            }

            var payload = new SceneRefPayload(rootId, componentIndex, hasChild, childNumber);
            string json = JsonSaveSerializer.ToJson(new ValueWrapper<SceneRefPayload>(payload));

            return new SerializedValue(
                savedType.FullName,
                json,
                ReferenceKind.SceneObject
            );
        }

        private static bool TryGetSceneOwner(
            GameObject target,
            out string rootId,
            out bool hasChild,
            out int childNumber)
        {
            rootId = null;
            hasChild = false;
            childNumber = -1;

            if (target.TryGetComponent(out IdentifierBase ownIdentifier))
            {
                rootId = ownIdentifier.Id;
                return !string.IsNullOrEmpty(rootId);
            }

            if (!target.TryGetComponent(out ChildIdentifier childIdentifier) ||
                childIdentifier.Number < 0)
            {
                return false;
            }

            GameObjectSaveHandler owner = null;

            foreach (GameObjectSaveHandler handler in
                target.GetComponentsInParent<GameObjectSaveHandler>(true))
            {
                if (!handler.IsNested)
                {
                    owner = handler;
                    break;
                }
            }

            if (owner == null ||
                !owner.TryGetComponent(out IdentifierBase ownerIdentifier) ||
                string.IsNullOrEmpty(ownerIdentifier.Id))
            {
                return false;
            }

            rootId = ownerIdentifier.Id;
            hasChild = true;
            childNumber = childIdentifier.Number;

            return true;
        }

        public object ToObject()
        {
            if (string.IsNullOrEmpty(m_type))
                return null;

            var valueType = TypeResolver.Resolve(m_type);
            if (valueType == null)
                throw new TypeLoadException($"Unable to resolve saved type '{m_type}'.");

            if (m_refKind == ReferenceKind.Asset)
                return ResolveAsset(valueType);

            if (m_refKind == ReferenceKind.SceneObject)
                return ResolveSceneObject(valueType);

            var wrapperType = typeof(ValueWrapper<>).MakeGenericType(valueType);
            object wrapper = JsonSaveSerializer.FromJson(m_json, wrapperType);
            FieldInfo field = wrapperType.GetField(nameof(ValueWrapper<object>.Value));
            object result = field.GetValue(wrapper);

            return valueType == typeof(string) && result == null
                ? string.Empty
                : result;
        }

        private object ResolveAsset(Type expectedType)
        {
            AssetRefRegistry registry = AssetRefRegistryProvider.Registry;
            string key = JsonSaveSerializer.FromJson<ValueWrapper<string>>(m_json)?.Value;

            if (registry == null ||
                !registry.TryGetValue(key, out UnityEngine.Object asset) ||
                asset == null)
            {
                Debug.LogWarning(
                    $"[{nameof(SerializedValue)}] Asset with key '{key}' " +
                    $"({expectedType.Name}) was not found in the registry. " +
                    "The reference will be restored as null."
                );
                return null;
            }

            if (!expectedType.IsInstanceOfType(asset))
            {
                Debug.LogWarning(
                    $"[{nameof(SerializedValue)}] Asset with key '{key}' " +
                    $"is a {asset.GetType().Name}, expected {expectedType.Name}. " +
                    "The reference will be restored as null."
                );
                return null;
            }

            return asset;
        }

        private object ResolveSceneObject(Type expectedType)
        {
            var wrapper = JsonSaveSerializer.FromJson<ValueWrapper<SceneRefPayload>>(m_json);
            if (wrapper == null || string.IsNullOrEmpty(wrapper.Value.IdentifierId))
                return null;

            SceneRefPayload payload = wrapper.Value;

            if (!IdentifierBase.TryGetIdentifierById(payload.IdentifierId, out IdentifierBase identifier) ||
                identifier == null)
            {
                Debug.LogWarning(
                    $"[{nameof(SerializedValue)}] Scene object with ID '{payload.IdentifierId}' " +
                    $"({expectedType.Name}) was not found. The reference will be restored as null."
                );
                return null;
            }

            GameObject targetObject = identifier.gameObject;

            if (payload.HasChild)
            {
                targetObject = FindChild(identifier, payload.ChildNumber);

                if (targetObject == null)
                {
                    Debug.LogWarning(
                        $"[{nameof(SerializedValue)}] Child #{payload.ChildNumber} of " +
                        $"'{identifier.name}' was not found. " +
                        "The reference will be restored as null."
                    );
                    return null;
                }
            }

            if (expectedType == typeof(GameObject) || payload.ComponentIndex < 0)
                return targetObject;

            Component[] components = targetObject.GetComponents(expectedType);
            if (payload.ComponentIndex >= components.Length)
            {
                Debug.LogWarning(
                    $"[{nameof(SerializedValue)}] Component {expectedType.Name} at index " +
                    $"{payload.ComponentIndex} on '{targetObject.name}' was not found. " +
                    "The reference will be restored as null."
                );
                return null;
            }

            return components[payload.ComponentIndex];
        }

        private static GameObject FindChild(IdentifierBase root, int number)
        {
            foreach (ChildIdentifier child in
                root.GetComponentsInChildren<ChildIdentifier>(true))
            {
                if (child.Number == number)
                    return child.gameObject;
            }

            return null;
        }
    }
}