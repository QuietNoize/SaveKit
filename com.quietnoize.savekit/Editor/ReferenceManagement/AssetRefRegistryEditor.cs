namespace QuietNoize.SaveKit.Editor.ReferenceManagement
{
#if UNITY_EDITOR
    using System;
    using QuietNoize.SaveKit.Internal.ReferenceManagement;
    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(AssetRefRegistry))]
    internal sealed class AssetRefRegistryEditor : Editor
    {
        private const float SectionSpacing = 10f;
        private const int PageSize = 50;

        private static readonly SupportedAssetTypes[] s_selectableTypes =
        {
            SupportedAssetTypes.Prefabs,
            SupportedAssetTypes.ScriptableObjects,
            SupportedAssetTypes.Materials,
            SupportedAssetTypes.Textures,
            SupportedAssetTypes.Meshes,
            SupportedAssetTypes.Sprites,
            SupportedAssetTypes.AnimationClips,
            SupportedAssetTypes.AnimatorControllers,
            SupportedAssetTypes.Avatars,
            SupportedAssetTypes.AudioClips,
            SupportedAssetTypes.AudioMixers,
            SupportedAssetTypes.Shaders,
            SupportedAssetTypes.ComputeShaders,
            SupportedAssetTypes.Fonts,
            SupportedAssetTypes.VideoClips,
            SupportedAssetTypes.PhysicsMaterials,
            SupportedAssetTypes.PhysicsMaterials2D,
        };

        private SerializedProperty m_enabledTypes;
        private SerializedProperty m_refs;

        private GUIStyle m_sectionStyle;
        private GUIStyle m_rowStyle;

        private string m_searchQuery = string.Empty;
        private int m_currentPage;
        private bool m_showTypes = true;
        private bool m_showRefs = true;

        void OnEnable()
        {
            m_enabledTypes = serializedObject.FindProperty("m_enabledTypes");
            m_refs = serializedObject.FindProperty("m_refs");

            AssetRefRegistryProcessor.OnRegistryProcessed -= OnRegistryProcessed;
            AssetRefRegistryProcessor.OnRegistryProcessed += OnRegistryProcessed;
        }

        void OnDisable()
        {
            AssetRefRegistryProcessor.OnRegistryProcessed -= OnRegistryProcessed;
        }

        public override void OnInspectorGUI()
        {
            if (target == null)
                return;

            InitStyles();

            serializedObject.Update();

            DrawHeader();
            DrawTypeSettings();
            DrawRegisteredAssets();

            serializedObject.ApplyModifiedProperties();
        }

        private void OnRegistryProcessed()
        {
            Repaint();
        }

        #region Styles

        private void InitStyles()
        {
            if (m_sectionStyle != null)
                return;

            m_sectionStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(10, 10, 10, 10),
                margin = new RectOffset(0, 0, 0, 0)
            };

            m_rowStyle = new GUIStyle(EditorStyles.helpBox)
            {
                padding = new RectOffset(8, 8, 6, 6),
                margin = new RectOffset(0, 0, 2, 2)
            };
        }

        #endregion

        #region Header

        private new void DrawHeader()
        {
            EditorGUILayout.BeginVertical(m_sectionStyle);

            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField("Asset Reference Registry", EditorStyles.boldLabel);

            if (GUILayout.Button("Rebuild", EditorStyles.miniButton, GUILayout.Width(68f)))
                AssetRefRegistryProcessor.RebuildRegistry();

            EditorGUILayout.EndHorizontal();

            int totalCount = m_refs != null ? m_refs.arraySize : 0;
            EditorGUILayout.LabelField(
                $"Registered assets: {totalCount} (read-only)",
                EditorStyles.miniLabel);

            EditorGUILayout.EndVertical();
        }

        #endregion

        #region Type Settings

        private void DrawTypeSettings()
        {
            EditorGUILayout.Space(SectionSpacing);

            m_showTypes = EditorGUILayout.Foldout(
                m_showTypes,
                "Serialized Asset Types",
                true,
                EditorStyles.foldoutHeader);

            if (!m_showTypes)
                return;

            EditorGUILayout.BeginVertical(m_sectionStyle);

            if (m_enabledTypes == null)
            {
                EditorGUILayout.HelpBox(
                    "Property 'm_enabledTypes' was not found.",
                    MessageType.Error);
                EditorGUILayout.EndVertical();
                return;
            }

            SupportedAssetTypes current = (SupportedAssetTypes)m_enabledTypes.intValue;
            SupportedAssetTypes updated = current;

            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button("Defaults", EditorStyles.miniButton))
            {
                updated = SupportedAssetTypes.Prefabs
                    | SupportedAssetTypes.ScriptableObjects;
            }

            if (GUILayout.Button("All", EditorStyles.miniButton))
                updated = SupportedAssetTypes.All;

            if (GUILayout.Button("None", EditorStyles.miniButton))
                updated = SupportedAssetTypes.None;

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(6);

            for (int i = 0; i < s_selectableTypes.Length; i += 2)
            {
                EditorGUILayout.BeginHorizontal();

                updated = DrawTypeToggle(updated, s_selectableTypes[i]);

                if (i + 1 < s_selectableTypes.Length)
                    updated = DrawTypeToggle(updated, s_selectableTypes[i + 1]);
                else
                    GUILayout.FlexibleSpace();

                EditorGUILayout.EndHorizontal();
            }

            if (updated != current)
                m_enabledTypes.intValue = (int)updated;

            EditorGUILayout.EndVertical();
        }

        private static SupportedAssetTypes DrawTypeToggle(
            SupportedAssetTypes mask,
            SupportedAssetTypes flag)
        {
            bool isEnabled = (mask & flag) == flag;
            string label = ObjectNames.NicifyVariableName(flag.ToString());

            bool next = EditorGUILayout.ToggleLeft(
                label,
                isEnabled,
                GUILayout.MinWidth(140f));

            if (next == isEnabled)
                return mask;

            return next ? mask | flag : mask & ~flag;
        }

        #endregion

        #region Registered Assets

        private void DrawRegisteredAssets()
        {
            EditorGUILayout.Space(SectionSpacing);

            int totalCount = m_refs != null ? m_refs.arraySize : 0;

            m_showRefs = EditorGUILayout.Foldout(
                m_showRefs,
                $"Registered Assets ({totalCount})",
                true,
                EditorStyles.foldoutHeader);

            if (!m_showRefs)
                return;

            EditorGUILayout.BeginVertical(m_sectionStyle);

            if (m_refs == null || !m_refs.isArray)
            {
                EditorGUILayout.HelpBox(
                    "Property 'm_refs' was not found.",
                    MessageType.Error);
                EditorGUILayout.EndVertical();
                return;
            }

            DrawSearchBar();

            if (totalCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No assets are currently registered.",
                    MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            int matchedCount = CountMatches();

            if (matchedCount == 0)
            {
                EditorGUILayout.HelpBox(
                    "No registered assets match the current filter.",
                    MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            int totalPages = Mathf.Max(1, Mathf.CeilToInt(matchedCount / (float)PageSize));
            m_currentPage = Mathf.Clamp(m_currentPage, 0, totalPages - 1);

            if (totalPages > 1)
                DrawPagination(matchedCount, totalPages);

            int startIndex = m_currentPage * PageSize;
            int endIndex = startIndex + PageSize;
            int matchIndex = 0;

            for (int i = 0; i < m_refs.arraySize; i++)
            {
                SerializedProperty element = m_refs.GetArrayElementAtIndex(i);
                SerializedProperty assetProp = element.FindPropertyRelative("m_asset");
                SerializedProperty guidProp = element.FindPropertyRelative("m_guid");

                UnityEngine.Object asset = assetProp != null ? assetProp.objectReferenceValue : null;
                string guid = guidProp != null ? guidProp.stringValue : string.Empty;

                if (!MatchesFilter(asset, guid))
                    continue;

                if (matchIndex >= startIndex && matchIndex < endIndex)
                    DrawAssetRow(asset, guid);

                matchIndex++;

                if (matchIndex >= endIndex)
                    break;
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawSearchBar()
        {
            EditorGUILayout.BeginHorizontal();

            EditorGUI.BeginChangeCheck();
            string nextQuery = EditorGUILayout.TextField(
                m_searchQuery,
                EditorStyles.toolbarSearchField);

            if (EditorGUI.EndChangeCheck())
            {
                m_searchQuery = nextQuery;
                m_currentPage = 0;
            }

            if (!string.IsNullOrEmpty(m_searchQuery))
            {
                if (GUILayout.Button("×", EditorStyles.miniButton, GUILayout.Width(22f)))
                {
                    m_searchQuery = string.Empty;
                    m_currentPage = 0;
                    GUI.FocusControl(null);
                }
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4);
        }

        private void DrawPagination(int matchedCount, int totalPages)
        {
            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(m_currentPage <= 0))
            {
                if (GUILayout.Button("<", EditorStyles.miniButton, GUILayout.Width(28f)))
                    m_currentPage--;
            }

            EditorGUILayout.LabelField(
                $"Page {m_currentPage + 1} / {totalPages}  ({matchedCount} items)",
                EditorStyles.centeredGreyMiniLabel);

            using (new EditorGUI.DisabledScope(m_currentPage >= totalPages - 1))
            {
                if (GUILayout.Button(">", EditorStyles.miniButton, GUILayout.Width(28f)))
                    m_currentPage++;
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4);
        }

        private void DrawAssetRow(UnityEngine.Object asset, string guid)
        {
            EditorGUILayout.BeginVertical(m_rowStyle);

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.ObjectField(
                    asset,
                    typeof(UnityEngine.Object),
                    false);
            }

            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField(guid);
            }

            using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(guid)))
            {
                if (GUILayout.Button("Copy", EditorStyles.miniButton, GUILayout.Width(44f)))
                    EditorGUIUtility.systemCopyBuffer = guid;
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();
        }

        private int CountMatches()
        {
            if (string.IsNullOrEmpty(m_searchQuery))
                return m_refs.arraySize;

            int count = 0;

            for (int i = 0; i < m_refs.arraySize; i++)
            {
                SerializedProperty element = m_refs.GetArrayElementAtIndex(i);
                SerializedProperty assetProp = element.FindPropertyRelative("m_asset");
                SerializedProperty guidProp = element.FindPropertyRelative("m_guid");

                UnityEngine.Object asset = assetProp != null ? assetProp.objectReferenceValue : null;
                string guid = guidProp != null ? guidProp.stringValue : string.Empty;

                if (MatchesFilter(asset, guid))
                    count++;
            }

            return count;
        }

        private bool MatchesFilter(UnityEngine.Object asset, string guid)
        {
            if (string.IsNullOrEmpty(m_searchQuery))
                return true;

            if (!string.IsNullOrEmpty(guid)
                && guid.Contains(m_searchQuery, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (asset != null
                && asset.name.Contains(m_searchQuery, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return false;
        }

        #endregion
    }
#endif
}