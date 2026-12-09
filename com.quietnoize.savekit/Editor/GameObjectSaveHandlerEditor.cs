namespace QuietNoize.SaveKit.Editor
{
    using QuietNoize.SaveKit.Serialization;
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Editor.Serialization;
    using QuietNoize.SaveKit.Internal.ReferenceManagement;

    using System;
    using System.Collections.Generic;

    using UnityEditor;
    using UnityEngine;

    [CustomEditor(typeof(GameObjectSaveHandler))]
    internal sealed class GameObjectSaveHandlerEditor : Editor
    {
        private const float SectionSpacing = 10f;
        private const float AddButtonHeight = 34f;

        private GUIStyle m_sectionStyle;
        private GUIStyle m_addComponentButtonStyle;

        private SerializedProperty m_identifier;
        private SerializedProperty m_componentDefinitions;
        private SerializedProperty m_prefabGuid;
        private SerializedProperty m_order;

        #region Unity Events

        private void OnEnable()
        {
            m_identifier = serializedObject.FindProperty("m_identifier");
            m_componentDefinitions = serializedObject.FindProperty("m_componentDefinitions");
            m_prefabGuid = serializedObject.FindProperty("m_prefabGuid");
            m_order = serializedObject.FindProperty("m_order");

            if (!EditorApplication.isPlaying)
            {
                RefreshComponentDefinitions();
            }
        }

        public override void OnInspectorGUI()
        {
            if (target == null)
                return;

            InitStyles();

            serializedObject.Update();

            if ((target as GameObjectSaveHandler).IsNested)
            {
                DrawNestedNotice();
                serializedObject.ApplyModifiedProperties();
                return;
            }

            if (EditorApplication.isPlaying)
            {
                EditorGUILayout.Space(SectionSpacing);
                EditorGUILayout.HelpBox(
                    "Editing is disabled in Play Mode.",
                    MessageType.Info
                );
            }
            else
            {
                ComponentSerializerDefinitionEditorUtility
                    .EnsureUniqueLocalNumbers(m_componentDefinitions);
            }

            using (new EditorGUI.DisabledScope(EditorApplication.isPlaying))
            {
                DrawGeneralSettings();
                DrawPrefabSettings();
                DrawComponentDefinitions();
            }

            if (!EditorApplication.isPlaying)
            {
                serializedObject.ApplyModifiedProperties();
            }
        }

        #endregion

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

            m_addComponentButtonStyle = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = AddButtonHeight
            };
        }

        #endregion

        #region General Settings

        private void DrawGeneralSettings()
        {
            DrawSectionHeader("General Settings");

            EditorGUILayout.BeginVertical(m_sectionStyle);

            DrawIdentifierField();

            if (m_order != null)
            {
                EditorGUILayout.PropertyField(
                    m_order,
                    new GUIContent(
                        "Load Order",
                        "Objects with higher load order values are processed earlier."
                    )
                );
            }

            EditorGUILayout.EndVertical();
        }

        private void DrawIdentifierField()
        {
            if (m_identifier == null)
            {
                EditorGUILayout.HelpBox(
                    "Identifier property was not found.",
                    MessageType.Error
                );

                return;
            }

            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.PropertyField(
                m_identifier,
                new GUIContent(
                    "Identifier",
                    "Unique identifier used to track this GameObject."
                )
            );

            if (m_identifier.objectReferenceValue == null)
            {
                if (GUILayout.Button(
                    "+",
                    EditorStyles.miniButton,
                    GUILayout.Width(28f),
                    GUILayout.Height(EditorGUIUtility.singleLineHeight)))
                {
                    ShowAddIdentifierMenu(
                        EditorGUILayout.GetControlRect(false, 0f),
                        target as GameObjectSaveHandler
                    );
                }
            }

            EditorGUILayout.EndHorizontal();

            if (m_identifier.objectReferenceValue == null)
            {
                EditorGUILayout.Space(4);

                EditorGUILayout.HelpBox(
                    "This GameObject does not have an Identifier assigned. " +
                    "Without an Identifier, SaveKit cannot save or track this object. " +
                    "Add an Identifier component to enable serialization.",
                    MessageType.Warning
                );
            }
        }

        #endregion

        #region Prefab Settings

        private void DrawPrefabSettings()
        {
            DrawSectionHeader("Prefab Settings");

            EditorGUILayout.BeginVertical(m_sectionStyle);

            if (m_prefabGuid == null)
            {
                EditorGUILayout.HelpBox(
                    "Prefab GUID property was not found.",
                    MessageType.Error
                );

                EditorGUILayout.EndVertical();
                return;
            }

            AssetRefRegistry registry = AssetRefRegistryProvider.Registry;

            if (registry == null)
            {
                EditorGUILayout.HelpBox(
                    "AssetRefRegistry was not found. " +
                    "Wait for the asset processor to finish or run the registry rebuild.",
                    MessageType.Warning
                );

                EditorGUILayout.EndVertical();
                return;
            }

            string currentGuid = m_prefabGuid.stringValue;
            bool hasGuid = !string.IsNullOrEmpty(currentGuid);

            GameObject prefab = null;

            if (hasGuid && registry.TryGetValue(currentGuid, out UnityEngine.Object found))
                prefab = found as GameObject;

            EditorGUI.BeginChangeCheck();

            GameObject selectedPrefab = (GameObject)EditorGUILayout.ObjectField(
                new GUIContent(
                    "Prefab",
                    "Prefab used to recreate this GameObject. " +
                    "It is registered in the AssetRefRegistry automatically."
                ),
                prefab,
                typeof(GameObject),
                false
            );

            if (EditorGUI.EndChangeCheck())
            {
                m_prefabGuid.stringValue = GetPrefabKey(registry, selectedPrefab);
            }

            DrawPrefabGuid(m_prefabGuid.stringValue);

            if (prefab == null && hasGuid)
            {
                EditorGUILayout.Space(4);

                EditorGUILayout.HelpBox(
                    "The prefab with this key was not found in the AssetRefRegistry. " +
                    "It may have been deleted. Select another prefab.",
                    MessageType.Warning
                );
            }

            EditorGUILayout.EndVertical();
        }

        private static void DrawPrefabGuid(string guid)
        {
            bool hasGuid = !string.IsNullOrEmpty(guid);

            EditorGUILayout.BeginHorizontal();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.TextField(
                    new GUIContent("GUID", "Key of the prefab in the AssetRefRegistry."),
                    guid
                );
            }

            using (new EditorGUI.DisabledScope(!hasGuid))
            {
                if (GUILayout.Button(
                    "Copy",
                    EditorStyles.miniButton,
                    GUILayout.Width(44f)))
                {
                    EditorGUIUtility.systemCopyBuffer = guid;
                }
            }

            EditorGUILayout.EndHorizontal();
        }

        private static string GetPrefabKey(AssetRefRegistry registry, GameObject prefab)
        {
            if (prefab == null)
                return string.Empty;

            if (!EditorUtility.IsPersistent(prefab) ||
                !PrefabUtility.IsPartOfPrefabAsset(prefab))
            {
                Debug.LogWarning("Select a prefab asset, not a scene object.");
                return string.Empty;
            }

            GameObject root = AssetDatabase.LoadAssetAtPath<GameObject>(
                AssetDatabase.GetAssetPath(prefab));

            string key = registry.GetOrAddKey(root);

            if (string.IsNullOrEmpty(key))
            {
                Debug.LogWarning(
                    $"Failed to register prefab '{prefab.name}' in the AssetRefRegistry.");
                return string.Empty;
            }

            AssetDatabase.SaveAssetIfDirty(registry);

            return key;
        }

        #endregion

        #region Component Definitions

        private void DrawComponentDefinitions()
        {
            DrawSectionHeader("Components to Save");

            if (m_componentDefinitions == null)
            {
                EditorGUILayout.HelpBox(
                    "Cannot find 'm_componentDefinitions' property.",
                    MessageType.Error
                );

                return;
            }

            if (m_componentDefinitions.arraySize == 0)
            {
                EditorGUILayout.BeginVertical(m_sectionStyle);

                EditorGUILayout.HelpBox(
                    "No components are currently registered for serialization.\n\n" +
                    "Add a component below to start configuring its members.",
                    MessageType.Info
                );

                EditorGUILayout.EndVertical();
            }

            for (int i = 0; i < m_componentDefinitions.arraySize; i++)
            {
                SerializedProperty element =
                    m_componentDefinitions.GetArrayElementAtIndex(i);

                EditorGUILayout.PropertyField(
                    element,
                    GUIContent.none,
                    true
                );

                EditorGUILayout.Space(SectionSpacing);
            }

            DrawAddComponentControl();
        }

        private void RefreshComponentDefinitions()
        {
            if (m_componentDefinitions == null ||
                !m_componentDefinitions.isArray)
            {
                return;
            }

            serializedObject.Update();

            for (int i = 0; i < m_componentDefinitions.arraySize; i++)
            {
                SerializedProperty element =
                    m_componentDefinitions.GetArrayElementAtIndex(i);

                if (element.managedReferenceValue is
                    ComponentSerializerDefinition definition)
                {
                    definition.RefreshMembers();
                }
            }

            if (serializedObject.ApplyModifiedProperties())
                EditorUtility.SetDirty(target);
        }

        #endregion

        #region Add Component

        private void DrawAddComponentControl()
        {
            GameObjectSaveHandler handler =
                target as GameObjectSaveHandler;

            if (handler == null)
                return;

            EditorGUILayout.BeginVertical(m_sectionStyle);

            Rect buttonRect = EditorGUILayout.GetControlRect(
                false,
                AddButtonHeight,
                GUILayout.ExpandWidth(true)
            );

            if (GUI.Button(
                buttonRect,
                new GUIContent(
                    "+  Track Component",
                    "Select a component to add to the serialization definitions."
                ),
                m_addComponentButtonStyle))
            {
                ShowAddComponentMenu(buttonRect, handler);
            }

            EditorGUILayout.EndVertical();
        }

        private void ShowAddComponentMenu(Rect position, GameObjectSaveHandler handler)
        {
            if (handler == null)
                return;

            GenericMenu menu = new GenericMenu();
            int count = 0;

            List<Component> own =
                ComponentSerializerDefinitionEditorUtility.GetAvailableComponents(
                    handler.gameObject, m_componentDefinitions);

            foreach (Component component in own)
            {
                string displayName = ComponentSerializerDefinitionEditorUtility
                    .GetComponentDisplayName(component, own);

                menu.AddItem(new GUIContent(displayName), false,
                    () => AddComponentDefinition(handler, component));
                count++;
            }

            // Компоненты потомков: подменю по пути в иерархии
            foreach (Transform child in handler.GetComponentsInChildren<Transform>(true))
            {
                if (child == handler.transform)
                    continue;

                // Поддерево с собственным handler сюда не входит
                if (child.GetComponentInParent<GameObjectSaveHandler>(true) != handler)
                    continue;

                string path = AnimationUtility.CalculateTransformPath(child, handler.transform);

                foreach (Component component in child.GetComponents<Component>())
                {
                    if (component == null
                        || component is GameObjectSaveHandler
                        || component is ChildIdentifier
                        || component is IdentifierBase)
                        continue;

                    if (!ComponentSerializerDefinitionEditorUtility
                            .CanCreateDefinition(component.GetType()))
                        continue;

                    if (IsAlreadyTracked(component))
                        continue;

                    Component captured = component;
                    string name = ObjectNames.NicifyVariableName(component.GetType().Name);

                    menu.AddItem(new GUIContent($"Children/{path}/{name}"), false,
                        () => AddComponentDefinition(handler, captured));
                    count++;
                }
            }

            if (count == 0)
                menu.AddDisabledItem(new GUIContent("No additional components available"));

            menu.DropDown(position);
        }

        private bool IsAlreadyTracked(Component component)
        {
            for (int i = 0; i < m_componentDefinitions.arraySize; i++)
            {
                SerializedProperty element = m_componentDefinitions.GetArrayElementAtIndex(i);
                SerializedProperty comp = element.FindPropertyRelative("m_component");

                if (comp != null && comp.objectReferenceValue == component)
                    return true;
            }

            return false;
        }

        private static int GetNextChildNumber(GameObjectSaveHandler handler)
        {
            int max = -1;

            foreach (var id in handler.GetComponentsInChildren<ChildIdentifier>(true))
            {
                if (id.Number > max)
                    max = id.Number;
            }

            return max + 1;
        }

        private void AddComponentDefinition(
            GameObjectSaveHandler handler,
            Component component)
        {
            if (handler == null || component == null)
                return;

            Type componentType = component.GetType();

            if (!ComponentSerializerDefinitionEditorUtility
                .CanCreateDefinition(componentType))
            {
                return;
            }

            SerializedObject handlerObject = new SerializedObject(handler);

            handlerObject.Update();

            SerializedProperty componentDefinitions =
                handlerObject.FindProperty("m_componentDefinitions");

            if (componentDefinitions == null)
            {
                Debug.LogError(
                    "Cannot find 'm_componentDefinitions' property.",
                    handler
                );

                return;
            }

            ComponentSerializerDefinitionEditorUtility
                .EnsureUniqueLocalNumbers(componentDefinitions);

            uint localNumber =
                ComponentSerializerDefinitionEditorUtility.GetNextLocalNumber(
                    componentDefinitions,
                    componentType
                );

            ComponentSerializerDefinition definition =
                ComponentSerializerDefinitionEditorUtility.CreateDefinition(
                    component,
                    localNumber
                );

            if (definition == null)
            {
                Debug.LogWarning(
                    $"Unable to create a serializer definition for " +
                    $"'{componentType.FullName}'.",
                    component
                );

                return;
            }

            int ownerNumber = -1;

            if (component.gameObject != handler.gameObject)
            {
                ChildIdentifier id = component.GetComponent<ChildIdentifier>();

                if (id == null)
                {
                    ChildIdentifier.TryAddToChild(
                        component.gameObject,
                        GetNextChildNumber(handler),
                        out id);
                }
                else if (id.Number < 0)
                {
                    // Идентификатор уже есть, но номер не назначен
                    var idObject = new SerializedObject(id);
                    idObject.FindProperty("m_number").intValue =
                        GetNextChildNumber(handler);
                    idObject.ApplyModifiedProperties();
                }

                if (id == null)
                    return;

                EditorUtility.SetDirty(id);
                ownerNumber = id.Number;
            }

            int index = componentDefinitions.arraySize;

            componentDefinitions.InsertArrayElementAtIndex(index);

            componentDefinitions
                .GetArrayElementAtIndex(index)
                .managedReferenceValue = definition;

            // Сначала сохраняем вставку, иначе Update() её сбросит
            handlerObject.ApplyModifiedProperties();
            handlerObject.Update();

            SerializedProperty added =
                handlerObject.FindProperty("m_componentDefinitions")
                    .GetArrayElementAtIndex(index);

            SerializedProperty owner = added.FindPropertyRelative("m_ownerChildNumber");

            if (owner != null)
                owner.intValue = ownerNumber;

            handlerObject.ApplyModifiedProperties();

            serializedObject.Update();

            Repaint();
        }

        #endregion

        #region Layout

        private static void DrawSectionHeader(string title)
        {
            EditorGUILayout.Space(SectionSpacing);

            EditorGUILayout.LabelField(
                title,
                EditorStyles.boldLabel
            );

            EditorGUILayout.Space(4);
        }

        #endregion

        #region Add Identifier

        private void ShowAddIdentifierMenu(
            Rect position,
            GameObjectSaveHandler handler)
        {
            if (handler == null)
                return;

            GenericMenu menu = new GenericMenu();

            List<Type> identifierTypes = new List<Type>();

            foreach (Type type in TypeCache.GetTypesDerivedFrom<IdentifierBase>())
            {
                if (type.IsAbstract || type.ContainsGenericParameters)
                    continue;

                if (!typeof(IdentifierBase).IsAssignableFrom(type))
                    continue;

                identifierTypes.Add(type);
            }

            identifierTypes.Sort(
                (a, b) => string.Compare(
                    a.Name,
                    b.Name,
                    StringComparison.Ordinal
                )
            );

            if (identifierTypes.Count == 0)
            {
                menu.AddDisabledItem(
                    new GUIContent("No Identifier implementations available")
                );

                menu.DropDown(position);
                return;
            }

            foreach (Type identifierType in identifierTypes)
            {
                menu.AddItem(
                    new GUIContent(ObjectNames.NicifyVariableName(identifierType.Name)),
                    false,
                    () => AddIdentifier(handler, identifierType)
                );
            }

            menu.DropDown(position);
        }

        private void AddIdentifier(
            GameObjectSaveHandler handler,
            Type identifierType)
        {
            if (handler == null || identifierType == null)
                return;

            IdentifierBase identifier =
                handler.GetComponent(identifierType) as IdentifierBase;

            if (identifier == null)
            {
                identifier = Undo.AddComponent(
                    handler.gameObject,
                    identifierType
                ) as IdentifierBase;
            }

            if (identifier == null)
                return;

            SerializedObject handlerObject = new SerializedObject(handler);

            handlerObject.Update();

            SerializedProperty identifierProperty =
                handlerObject.FindProperty("m_identifier");

            if (identifierProperty == null)
            {
                Debug.LogError(
                    "Cannot find 'm_identifier' property.",
                    handler
                );

                return;
            }

            identifierProperty.objectReferenceValue = identifier;

            handlerObject.ApplyModifiedProperties();

            serializedObject.Update();

            Repaint();
        }

        #endregion

        #region Child Object

        private void DrawNestedNotice()
        {
            DrawSectionHeader("Nested Handler");

            EditorGUILayout.HelpBox(
                "This object is a child of another object with a GameObject Save Handler. " +
                "Nothing will be saved from this handler. " +
                "Track this object's components on the parent handler instead.",
                MessageType.Warning
            );
        }

        #endregion
    }
}