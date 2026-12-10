namespace QuietNoize.SaveKit.Identification
{
    using QuietNoize.SaveKit;
    using UnityEngine;

#if UNITY_EDITOR
    using UnityEditor;
#endif

    [DisallowMultipleComponent]
    [AddComponentMenu("SaveKit/Child Identifier")]
    public sealed class ChildIdentifier : MonoBehaviour
    {
        [SerializeField] private int m_number = -1;

        public int Number => m_number;

        private void Awake()
        {
            if (GetComponent<IdentifierBase>() != null)
            {
                Debug.LogError(
                    $"[{nameof(ChildIdentifier)}] Cannot coexist with {nameof(IdentifierBase)} on '{gameObject.name}'.",
                    gameObject
                );
                Destroy(this);
                return;
            }

            if (!HasParentSaveHandler(transform))
            {
                Debug.LogError(
                    $"[{nameof(ChildIdentifier)}] '{gameObject.name}' requires a {nameof(GameObjectSaveHandler)} on a parent object.",
                    gameObject
                );
                Destroy(this);
            }
        }

        internal static bool TryAddToChild(GameObject child, int num, out ChildIdentifier identifier)
        {
            identifier = null;

            if (child == null)
                return false;

            if (child.GetComponent<IdentifierBase>() != null)
                return false;

            if (!HasParentSaveHandler(child.transform))
                return false;

            identifier = child.GetComponent<ChildIdentifier>();

            if (identifier != null)
                return false;

            identifier = child.AddComponent<ChildIdentifier>();
            identifier.m_number = num;

            return identifier != null;
        }

        private static bool HasParentSaveHandler(Transform targetTransform)
        {
            return targetTransform.parent != null &&
                   targetTransform.parent.GetComponentInParent<GameObjectSaveHandler>(true) != null;
        }

#if UNITY_EDITOR
        private void Reset()
        {
            string message = null;

            if (GetComponent<IdentifierBase>() != null)
            {
                message =
                    $"Cannot add {nameof(ChildIdentifier)} to '{gameObject.name}' because it already has an {nameof(IdentifierBase)}.";
            }
            else if (!HasParentSaveHandler(transform))
            {
                message =
                    $"Cannot add {nameof(ChildIdentifier)} to '{gameObject.name}' because none of its parent objects have a {nameof(GameObjectSaveHandler)}.";
            }

            if (message == null)
                return;

            GameObject target = gameObject;

            Debug.LogError($"[{nameof(ChildIdentifier)}] {message}", target);

            EditorApplication.delayCall += () =>
            {
                if (this == null)
                    return;

                Undo.DestroyObjectImmediate(this);

                EditorUtility.DisplayDialog(
                    "Invalid ChildIdentifier",
                    message,
                    "OK"
                );
            };
        }
#endif
    }
}
