namespace QuietNoize.SaveKit.Editor.Identification
{
#if UNITY_EDITOR
    using QuietNoize.SaveKit.Identification;
    using System;
    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(IdentifierBase), true)]
    internal class IdentifierBaseEditor : Editor
    {
        private GUIStyle m_idStyle;

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            DrawIdHeader();

            EditorGUILayout.Space(4);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                DrawPropertiesExcluding(
                    serializedObject,
                    "m_Script",
                    "m_id",
                    "m_childIdEntries"
                );

                DrawAdditionalInspectorGUI();
            }

            DrawChildIdEntries();

            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.Space(6);

                EditorGUILayout.HelpBox(
                    "Identifier properties cannot be edited in Play Mode.",
                    MessageType.Info
                );
            }

            serializedObject.ApplyModifiedProperties();
        }

        #region Header

        protected virtual void DrawIdHeader()
        {
            InitStyles();

            var rect = EditorGUILayout.GetControlRect(
                false,
                EditorGUIUtility.singleLineHeight
            );

            SerializedProperty idProperty = serializedObject.FindProperty("m_id");

            if (idProperty != null && idProperty.propertyType == SerializedPropertyType.String)
            {
                using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
                {
                    EditorGUI.BeginProperty(rect, GUIContent.none, idProperty);

                    EditorGUI.BeginChangeCheck();

                    string value = EditorGUI.TextField(
                        rect,
                        idProperty.stringValue,
                        m_idStyle
                    );

                    if (EditorGUI.EndChangeCheck() && !EditorApplication.isPlaying)
                        idProperty.stringValue = value;

                    EditorGUI.EndProperty();
                }
            }
            else
            {
                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUI.LabelField(rect, GetIdentifierString(), m_idStyle);
                }
            }

            if (HasAdditionalProperties())
            {
                EditorGUILayout.Space(4);

                var separator = EditorGUILayout.GetControlRect(false, 1f);

                EditorGUI.DrawRect(
                    separator,
                    EditorGUIUtility.isProSkin
                        ? new Color(0f, 0f, 0f, 0.35f)
                        : new Color(0f, 0f, 0f, 0.2f)
                );
            }
        }

        private void InitStyles()
        {
            if (m_idStyle != null)
                return;

            m_idStyle = new GUIStyle(EditorStyles.textField)
            {
                alignment = TextAnchor.MiddleCenter,
                font = EditorStyles.label.font,
                fontSize = EditorStyles.label.fontSize,
                fontStyle = EditorStyles.label.fontStyle,
                wordWrap = false,
                clipping = TextClipping.Clip,
                padding = new RectOffset(0, 0, 0, 0),
                border = new RectOffset(0, 0, 0, 0)
            };

            m_idStyle.normal.background = null;
            m_idStyle.hover.background = null;
            m_idStyle.active.background = null;
            m_idStyle.focused.background = null;

            m_idStyle.onNormal.background = null;
            m_idStyle.onHover.background = null;
            m_idStyle.onActive.background = null;
            m_idStyle.onFocused.background = null;
        }

        protected virtual string GetIdentifierString()
        {
            var field = target.GetType().GetField(
                "m_id",
                System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic
            );

            if (field == null)
                throw new InvalidOperationException(
                    $"Identifier '{target.GetType().Name}' must contain an m_id field."
                );

            object value = field.GetValue(target);

            if (value is byte[] bytes && bytes.Length == 16)
                return new Guid(bytes).ToString("D");

            if (value is string text)
                return string.IsNullOrEmpty(text) ? "Unassigned" : text;

            return "Unassigned";
        }

        #endregion

        #region Child IDs

        private void DrawChildIdEntries()
        {
            SerializedProperty entriesProp = serializedObject.FindProperty("m_childIdEntries");

            if (entriesProp == null || !entriesProp.isArray || entriesProp.arraySize == 0)
                return;

            EditorGUILayout.Space(4);

            entriesProp.isExpanded = EditorGUILayout.Foldout(
                entriesProp.isExpanded,
                $"Child Identifiers ({entriesProp.arraySize})",
                true
            );

            if (!entriesProp.isExpanded)
                return;

            EditorGUI.indentLevel++;

            for (int i = 0; i < entriesProp.arraySize; i++)
            {
                SerializedProperty entry = entriesProp.GetArrayElementAtIndex(i);
                ReadChildEntry(entry, out string idLabel, out UnityEngine.Object targetObject);

                GameObject displayObject = targetObject switch
                {
                    GameObject go => go,
                    Component component => component.gameObject,
                    _ => null
                };

                string rowTitle = string.IsNullOrEmpty(idLabel)
                    ? $"Child [{i}]"
                    : $"Child {idLabel}";

                if (displayObject == null)
                    rowTitle += " (missing)";

                Rect rowRect = EditorGUILayout.GetControlRect(
                    false,
                    EditorGUIUtility.singleLineHeight
                );

                using (new EditorGUI.DisabledScope(true))
                {
                    EditorGUI.ObjectField(
                        rowRect,
                        new GUIContent(rowTitle, "Click to highlight in the Hierarchy."),
                        displayObject,
                        typeof(GameObject),
                        true
                    );
                }

                if (displayObject == null)
                    continue;

                Rect valueRect = new Rect(
                    rowRect.x + EditorGUIUtility.labelWidth,
                    rowRect.y,
                    Mathf.Max(0f, rowRect.width - EditorGUIUtility.labelWidth),
                    rowRect.height
                );

                if (GUI.Button(valueRect, GUIContent.none, GUIStyle.none))
                    EditorGUIUtility.PingObject(displayObject);
            }

            EditorGUI.indentLevel--;
        }

        private static void ReadChildEntry(
            SerializedProperty entry,
            out string idLabel,
            out UnityEngine.Object targetObject)
        {
            idLabel = string.Empty;
            targetObject = null;

            SerializedProperty iterator = entry.Copy();
            SerializedProperty end = iterator.GetEndProperty();

            if (!iterator.NextVisible(true))
                return;

            do
            {
                if (SerializedProperty.EqualContents(iterator, end))
                    break;

                switch (iterator.propertyType)
                {
                    case SerializedPropertyType.Integer when string.IsNullOrEmpty(idLabel):
                        idLabel = $"#{iterator.intValue}";
                        break;

                    case SerializedPropertyType.String when string.IsNullOrEmpty(idLabel):
                        idLabel = iterator.stringValue;
                        break;

                    case SerializedPropertyType.ObjectReference when targetObject == null:
                        targetObject = iterator.objectReferenceValue;
                        break;
                }
            }
            while (iterator.NextVisible(false));
        }

        #endregion

        #region Extensions

        private bool HasAdditionalProperties()
        {
            SerializedProperty iterator = serializedObject.GetIterator();

            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;

                if (iterator.propertyPath == "m_Script" ||
                    iterator.propertyPath == "m_id")
                {
                    continue;
                }

                if (iterator.propertyPath == "m_childIdEntries")
                {
                    if (iterator.isArray && iterator.arraySize > 0)
                        return true;

                    continue;
                }

                return true;
            }

            return false;
        }

        protected virtual void DrawAdditionalInspectorGUI() { }

        #endregion
    }
#endif
}