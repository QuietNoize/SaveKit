
namespace QuietNoize.SaveKit.Editor.Identity
{
#if UNITY_EDITOR
    using QuietNoize.SaveKit.Internal.Identity;
    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(GameIdentityAsset))]
    internal sealed class GameIdentityAssetEditor : Editor
    {
        private SerializedProperty m_identifier;

        private void OnEnable()
        {
            m_identifier = serializedObject.FindProperty("m_identifier");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            EditorGUILayout.LabelField(
                "Game Identity",
                EditorStyles.boldLabel);

            EditorGUILayout.LabelField(
                "Identity information for the current game.",
                EditorStyles.miniLabel);

            EditorGUILayout.Space(8);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField(
                    "Identifier",
                    m_identifier.stringValue);

                EditorGUILayout.TextField(
                    "Name",
                    GameIdentity.Name);

                EditorGUILayout.TextField(
                    "Version",
                    GameIdentity.Version);
            }

            serializedObject.ApplyModifiedProperties();
        }
    }
#endif
}
