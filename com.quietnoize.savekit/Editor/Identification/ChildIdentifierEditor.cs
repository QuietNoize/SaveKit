namespace QuietNoize.SaveKit.Editor.Identification
{
    using QuietNoize.SaveKit.Identification;

    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(ChildIdentifier))]
    [CanEditMultipleObjects]
    internal sealed class ChildIdentifierEditor : Editor
    {
        private SerializedProperty m_number;

        private void OnEnable()
        {
            m_number = serializedObject.FindProperty("m_number");
        }

        // Рисуем только номер: m_Script не выводится, потому что
        // base.OnInspectorGUI() / DrawDefaultInspector() здесь не вызываются.
        public override void OnInspectorGUI()
        {
            if (m_number == null)
            {
                EditorGUILayout.HelpBox(
                    "Property 'm_number' was not found.",
                    MessageType.Error
                );

                return;
            }

            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.PropertyField(
                    m_number,
                    new GUIContent(
                        "Number",
                        "Local number of this child within its parent GameObject Save Handler. " +
                        "Assigned automatically, do not change it manually."
                    )
                );
            }

            // Изменений нет, ApplyModifiedProperties не нужен
        }
    }
}
