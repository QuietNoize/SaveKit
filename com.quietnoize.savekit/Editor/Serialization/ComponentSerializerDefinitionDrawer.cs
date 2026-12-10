namespace QuietNoize.SaveKit.Editor.Serialization
{
#if UNITY_EDITOR
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Serialization;

    using System;
    using System.Collections.Generic;
    using System.Linq;

    using UnityEditor;
    using UnityEngine;

    [CustomPropertyDrawer(typeof(ComponentSerializerDefinition), true)]
    internal sealed class ComponentSerializerDefinitionDrawer : PropertyDrawer
    {
        private const float Padding = 6f;
        private const float Spacing = 3f;
        private const float RowSpacing = 1f;
        private const float SectionGap = 7f;
        private const float CardMargin = 1f;

        private const float RemoveButtonWidth = 58f;
        private const float LocalNumberWidth = 34f;
        private const float HelpBoxHeight = 32f;
        private const float TypeLabelWidth = 100f;
        private const float MembersLabelWidth = 130f;
        private const float SelectAllWidth = 34f;
        private const float SelectNoneWidth = 44f;
        private const float EventsIndent = 14f;

        private static readonly Dictionary<EntityId, Dictionary<string, string>>
            s_filters = new();

        private static readonly HashSet<string> s_expandedLoadEvents = new();
        private static readonly HashSet<string> s_collapsedMembers = new();
        private static readonly Dictionary<string, Type> s_typeCache = new();

        private static GUIStyle s_sectionFoldoutStyle;
        private static GUIStyle s_typeLabelStyle;
        private static GUIStyle s_localNumberStyle;

        private static string s_cachedIdentifierList;

        #region Property Height

        public override float GetPropertyHeight(
            SerializedProperty property,
            GUIContent label)
        {
            float lineHeight = EditorGUIUtility.singleLineHeight;

            // Card margin + padding + header.
            float height = CardMargin * 2f + Padding + lineHeight;

            if (HasOwner(property))
                height += lineHeight + RowSpacing;

            if (GetComponent(property) == null)
            {
                height += Spacing + HelpBoxHeight + Padding;
                return height;
            }

            // Custom definition settings.
            List<SerializedProperty> customProperties =
                GetCustomProperties(property);

            if (customProperties.Count > 0)
            {
                height += SectionGap;

                foreach (SerializedProperty customProperty in customProperties)
                {
                    height += EditorGUI.GetPropertyHeight(
                        customProperty,
                        true
                    ) + RowSpacing;
                }
            }

            // Members.
            height += SectionGap;
            height += GetMembersHeight(property);

            // Load events.
            height += SectionGap;
            height += GetLoadEventsHeight(property);

            height += Padding;

            return height;
        }

        #endregion

        #region GUI

        public override void OnGUI(
            Rect position,
            SerializedProperty property,
            GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            position.y += CardMargin;
            position.height -= CardMargin * 2f;

            DrawCardBackground(position);

            Rect content = new Rect(
                position.x + Padding,
                position.y + Padding,
                position.width - Padding * 2f,
                position.height - Padding * 2f
            );

            float lineHeight = EditorGUIUtility.singleLineHeight;
            Component component = GetComponent(property);

            bool removeRequested = DrawHeader(
                new Rect(
                    content.x,
                    content.y,
                    content.width,
                    lineHeight
                ),
                component,
                property.FindPropertyRelative("m_localNumber")
            );

            content.y += lineHeight;

            // Компонент дочернего объекта: строка с владельцем под заголовком
            if (HasOwner(property))
            {
                DrawOwnerRow(
                    new Rect(content.x, content.y, content.width, lineHeight),
                    property
                );

                content.y += lineHeight + RowSpacing;
            }

            if (component == null)
            {
                content.y += Spacing;

                EditorGUI.HelpBox(
                    new Rect(
                        content.x,
                        content.y,
                        content.width,
                        HelpBoxHeight
                    ),
                    "The referenced component is missing.",
                    MessageType.Warning
                );

                EditorGUI.EndProperty();

                if (removeRequested)
                    RemoveDefinition(property);

                return;
            }

            if (GetCustomProperties(property).Count > 0)
            {
                content.y = DrawSeparatorAndAdvance(content);
                content.y = DrawCustomProperties(content, property);
            }

            content.y = DrawSeparatorAndAdvance(content);

            content.y = DrawMembers(
                content,
                property.FindPropertyRelative("m_members"),
                property
            );

            content.y = DrawSeparatorAndAdvance(content);

            DrawLoadEvents(content, property);

            EditorGUI.EndProperty();

            if (removeRequested)
                RemoveDefinition(property);
        }

        private static void DrawCardBackground(Rect position)
        {
            GUI.Box(
                position,
                GUIContent.none,
                EditorStyles.helpBox
            );
        }

        private static float DrawSeparatorAndAdvance(Rect content)
        {
            if (Event.current.type == EventType.Repaint)
            {
                Color color = EditorGUIUtility.isProSkin
                    ? new Color(1f, 1f, 1f, 0.08f)
                    : new Color(0f, 0f, 0f, 0.12f);

                EditorGUI.DrawRect(
                    new Rect(
                        content.x,
                        content.y + Mathf.Floor(SectionGap * 0.5f),
                        content.width,
                        1f
                    ),
                    color
                );
            }

            return content.y + SectionGap;
        }

        private static void EnsureStyles()
        {
            if (s_sectionFoldoutStyle == null)
            {
                s_sectionFoldoutStyle = new GUIStyle(EditorStyles.foldout)
                {
                    fontStyle = FontStyle.Bold,
                    padding = new RectOffset(0, 0, 0, 0),
                    margin = new RectOffset(0, 0, 0, 0)
                };
            }

            if (s_typeLabelStyle == null)
            {
                s_typeLabelStyle = EditorStyles.miniLabel;
            }

            s_localNumberStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.MiddleRight
            };
        }

        #endregion

        #region Header (Component + Local Number + Remove)

        private static bool DrawHeader(
            Rect position,
            Component component,
            SerializedProperty localNumberProperty)
        {
            EnsureStyles();

            Rect removeRect = new Rect(
                position.xMax - RemoveButtonWidth,
                position.y,
                RemoveButtonWidth,
                position.height
            );

            float numberWidth = localNumberProperty != null
                ? LocalNumberWidth
                : 0f;

            Rect numberRect = new Rect(
                removeRect.x - Spacing - numberWidth,
                position.y,
                numberWidth,
                position.height
            );

            Rect componentRect = new Rect(
                position.x,
                position.y,
                Mathf.Max(
                    0f,
                    numberRect.x - Spacing - position.x
                ),
                position.height
            );

            GUIContent componentContent = GetComponentContent(component);

            Vector2 previousIconSize = EditorGUIUtility.GetIconSize();
            EditorGUIUtility.SetIconSize(new Vector2(16f, 16f));

            EditorGUI.LabelField(
                componentRect,
                componentContent,
                EditorStyles.boldLabel
            );

            EditorGUIUtility.SetIconSize(previousIconSize);

            if (localNumberProperty != null &&
                localNumberProperty.propertyType == SerializedPropertyType.Integer)
            {
                EditorGUI.LabelField(
                    numberRect,
                    new GUIContent(
                        $"#{localNumberProperty.intValue}",
                        "Local Number: unique number among serialized components of the same type."
                    ),
                    s_localNumberStyle
                );
            }

            Color previousColor = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.85f, 0.35f, 0.35f);

            bool removeRequested = GUI.Button(
                removeRect,
                "Remove",
                EditorStyles.miniButton
            );

            GUI.backgroundColor = previousColor;

            return removeRequested;
        }

        private static GUIContent GetComponentContent(Component component)
        {
            if (component == null)
                return new GUIContent("Missing Component");

            GUIContent objectContent = EditorGUIUtility.ObjectContent(
                component,
                component.GetType()
            );

            Component[] sameTypeComponents =
                component.GetComponents(component.GetType());

            string componentName = component.GetType().Name;

            if (sameTypeComponents.Length > 1)
            {
                int componentIndex = Array.IndexOf(
                    sameTypeComponents,
                    component
                );

                componentName +=
                    $" [{componentIndex + 1}/{sameTypeComponents.Length}]";
            }

            return new GUIContent(componentName, objectContent.image);
        }

        #endregion

        #region Custom Definition Properties

        private float DrawCustomProperties(
            Rect position,
            SerializedProperty definitionProperty)
        {
            List<SerializedProperty> properties =
                GetCustomProperties(definitionProperty);

            foreach (SerializedProperty property in properties)
            {
                float propertyHeight = EditorGUI.GetPropertyHeight(
                    property,
                    true
                );

                EditorGUI.PropertyField(
                    new Rect(
                        position.x,
                        position.y,
                        position.width,
                        propertyHeight
                    ),
                    property,
                    true
                );

                position.y += propertyHeight + RowSpacing;
            }

            return position.y;
        }

        private static List<SerializedProperty> GetCustomProperties(
            SerializedProperty definitionProperty)
        {
            var result = new List<SerializedProperty>();

            SerializedProperty iterator = definitionProperty.Copy();
            SerializedProperty end = iterator.GetEndProperty();

            bool enterChildren = true;

            while (iterator.NextVisible(enterChildren) &&
                   !SerializedProperty.EqualContents(iterator, end))
            {
                enterChildren = false;

                if (iterator.depth != definitionProperty.depth + 1)
                    continue;

                if (iterator.name == "m_component" ||
                    iterator.name == "m_members" ||
                    iterator.name == "m_localNumber" ||
                    iterator.name == "m_ownerChildIndex" ||
                    iterator.name == "m_onPreLoad" ||
                    iterator.name == "m_onPostLoad")
                {
                    continue;
                }

                result.Add(iterator.Copy());
            }

            return result;
        }

        #endregion

        #region Members

        private static float GetMembersHeight(
            SerializedProperty definitionProperty)
        {
            float lineHeight = EditorGUIUtility.singleLineHeight;

            SerializedProperty membersProperty =
                definitionProperty.FindPropertyRelative("m_members");

            if (membersProperty == null || !membersProperty.isArray)
                return lineHeight;

            float height = lineHeight;

            if (s_collapsedMembers.Contains(GetKey(definitionProperty)))
                return height;

            height += Spacing;

            string filter = GetFilter(definitionProperty);
            bool anyShown = false;

            for (int i = 0; i < membersProperty.arraySize; i++)
            {
                SerializedProperty member = membersProperty.GetArrayElementAtIndex(i);
                SerializedProperty nameProperty = member.FindPropertyRelative("m_name");
                SerializedProperty typeProperty = member.FindPropertyRelative("m_memberType");
                SerializedProperty selectedProperty = member.FindPropertyRelative("m_isSelected");

                if (nameProperty == null || typeProperty == null || selectedProperty == null)
                    continue;

                Type memberType = GetCachedType(typeProperty.stringValue);

                if (!MatchesFilter(nameProperty.stringValue, memberType, filter))
                    continue;

                if (anyShown)
                    height += RowSpacing;

                anyShown = true;
                height += lineHeight;

                if (ShouldShowComponentWarning(selectedProperty, memberType))
                {
                    string message = BuildComponentWarningMessage(
                        nameProperty.stringValue,
                        memberType
                    );
                    height += RowSpacing + GetComponentWarningHeight(message);
                }
            }

            if (!anyShown)
                height += lineHeight;

            return height;
        }

        private static float DrawMembers(
            Rect position,
            SerializedProperty membersProperty,
            SerializedProperty definitionProperty)
        {
            EnsureStyles();

            float lineHeight = EditorGUIUtility.singleLineHeight;

            if (membersProperty == null || !membersProperty.isArray)
            {
                EditorGUI.LabelField(
                    new Rect(position.x, position.y, position.width, lineHeight),
                    "Member definitions were not found.",
                    EditorStyles.miniLabel
                );

                return position.y + lineHeight;
            }

            string key = GetKey(definitionProperty);
            bool expanded = !s_collapsedMembers.Contains(key);

            GetSelectionCounts(
                membersProperty,
                out int selectedCount,
                out int totalCount
            );

            // ---- Header row: [▼ Members (x/y)] [filter] [All] [None] ----

            float foldoutWidth = expanded
                ? Mathf.Min(MembersLabelWidth, position.width * 0.4f)
                : position.width;

            Rect foldoutRect = new Rect(
                position.x,
                position.y,
                foldoutWidth,
                lineHeight
            );

            if (GUI.Button(
                foldoutRect,
                $"{(expanded ? "▼" : "▶")} Members ({selectedCount}/{totalCount})",
                s_sectionFoldoutStyle))
            {
                expanded = !expanded;

                if (expanded)
                    s_collapsedMembers.Remove(key);
                else
                    s_collapsedMembers.Add(key);

                GUIUtility.ExitGUI();
            }

            if (!expanded)
                return position.y + lineHeight;

            float buttonsWidth = SelectAllWidth + SelectNoneWidth;

            Rect noneRect = new Rect(
                position.xMax - SelectNoneWidth,
                position.y,
                SelectNoneWidth,
                lineHeight
            );

            Rect allRect = new Rect(
                noneRect.x - SelectAllWidth,
                position.y,
                SelectAllWidth,
                lineHeight
            );

            Rect filterRect = new Rect(
                foldoutRect.xMax + Spacing,
                position.y + 1f,
                Mathf.Max(
                    20f,
                    position.width - foldoutWidth - buttonsWidth - Spacing * 2f
                ),
                lineHeight - 1f
            );

            string filter = GetFilter(definitionProperty);

            string newFilter = EditorGUI.TextField(
                filterRect,
                filter,
                EditorStyles.toolbarSearchField
            );

            if (newFilter != filter)
            {
                filter = newFilter;
                SetFilter(definitionProperty, filter);
            }

            if (GUI.Button(
                allRect,
                new GUIContent("All", "Select All"),
                EditorStyles.miniButtonLeft))
            {
                SetAllMembersSelected(membersProperty, true);
            }

            if (GUI.Button(
                noneRect,
                new GUIContent("None", "Deselect All"),
                EditorStyles.miniButtonRight))
            {
                SetAllMembersSelected(membersProperty, false);
            }

            position.y += lineHeight + Spacing;

            // ---- Member rows ----

            bool anyShown = false;

            for (int i = 0; i < membersProperty.arraySize; i++)
            {
                SerializedProperty member =
                    membersProperty.GetArrayElementAtIndex(i);

                SerializedProperty nameProperty =
                    member.FindPropertyRelative("m_name");

                SerializedProperty typeProperty =
                    member.FindPropertyRelative("m_memberType");

                SerializedProperty selectedProperty =
                    member.FindPropertyRelative("m_isSelected");

                if (nameProperty == null ||
                    typeProperty == null ||
                    selectedProperty == null)
                {
                    continue;
                }

                Type memberType = GetCachedType(typeProperty.stringValue);

                if (!MatchesFilter(nameProperty.stringValue, memberType, filter))
                    continue;

                if (anyShown)
                    position.y += RowSpacing;

                anyShown = true;

                DrawMemberToggle(
                    new Rect(
                        position.x,
                        position.y,
                        position.width,
                        lineHeight
                    ),
                    nameProperty,
                    typeProperty,
                    selectedProperty,
                    memberType
                );

                position.y += lineHeight;

                if (ShouldShowComponentWarning(selectedProperty, memberType))
                {
                    position.y += RowSpacing;

                    string message = BuildComponentWarningMessage(
                        nameProperty.stringValue,
                        memberType
                    );
                    float warningHeight = Mathf.Max(
                        HelpBoxHeight,
                        EditorStyles.helpBox.CalcHeight(new GUIContent(message), position.width)
                    );

                    EditorGUI.HelpBox(
                        new Rect(position.x, position.y, position.width, warningHeight),
                        message,
                        MessageType.Warning
                    );

                    position.y += warningHeight;
                }
            }

            if (!anyShown)
            {
                EditorGUI.LabelField(
                    new Rect(position.x, position.y, position.width, lineHeight),
                    string.IsNullOrEmpty(filter)
                        ? "This component has no serializable members."
                        : "No members match your search.",
                    EditorStyles.miniLabel
                );

                position.y += lineHeight;
            }

            return position.y;
        }

        private static void DrawMemberToggle(
            Rect position,
            SerializedProperty nameProperty,
            SerializedProperty typeProperty,
            SerializedProperty selectedProperty,
            Type memberType)
        {
            string memberName = nameProperty.stringValue;

            // Subtle highlight for selected rows.
            if (selectedProperty.boolValue &&
                Event.current.type == EventType.Repaint)
            {
                Color tint = EditorGUIUtility.isProSkin
                    ? new Color(0.35f, 0.8f, 0.4f, 0.16f)
                    : new Color(0.25f, 0.7f, 0.3f, 0.2f);

                EditorGUI.DrawRect(position, tint);
            }

            float typeWidth = Mathf.Min(
                TypeLabelWidth,
                position.width * 0.35f
            );

            Rect toggleRect = new Rect(
                position.x + 2f,
                position.y,
                position.width - typeWidth - Spacing - 2f,
                position.height
            );

            Rect typeRect = new Rect(
                position.xMax - typeWidth - 2f,
                position.y,
                typeWidth,
                position.height
            );

            selectedProperty.boolValue = EditorGUI.ToggleLeft(
                toggleRect,
                new GUIContent(
                    ObjectNames.NicifyVariableName(memberName),
                    $"{typeProperty.stringValue}\n{memberName}"
                ),
                selectedProperty.boolValue
            );

            GUI.Label(
                typeRect,
                memberType != null
                    ? GetFriendlyTypeName(memberType)
                    : "Unknown",
                s_typeLabelStyle
            );
        }

        private static void SetAllMembersSelected(
            SerializedProperty membersProperty,
            bool selected)
        {
            for (int i = 0; i < membersProperty.arraySize; i++)
            {
                SerializedProperty member =
                    membersProperty.GetArrayElementAtIndex(i);

                SerializedProperty selectedProperty =
                    member.FindPropertyRelative("m_isSelected");

                if (selectedProperty != null)
                    selectedProperty.boolValue = selected;
            }
        }

        private static bool ShouldShowComponentWarning(
            SerializedProperty selectedProperty,
            Type memberType)
        {
            return selectedProperty.boolValue &&
                   memberType != null &&
                   typeof(Component).IsAssignableFrom(memberType);
        }

        private static string GetAllowedIdentifierNames()
        {
            if (s_cachedIdentifierList != null)
                return s_cachedIdentifierList;

            List<string> names = TypeCache.GetTypesDerivedFrom<IdentifierBase>()
                .Where(t => !t.IsAbstract)
                .Select(t => t.Name)
                .OrderBy(n => n, StringComparer.Ordinal)
                .ToList();

            s_cachedIdentifierList = string.Join(", ", names);
            return s_cachedIdentifierList;
        }

        private static string BuildComponentWarningMessage(
            string memberName,
            Type memberType)
        {
            string displayName = ObjectNames.NicifyVariableName(memberName);
            string typeName = GetFriendlyTypeName(memberType);

            return $"'{displayName}' ({typeName}) is a Component field. " +
                $"To save this reference, ensure the target GameObject (or a parent GameObject) has one of: " +
                $"{GetAllowedIdentifierNames()}.";
        }

        private static float GetComponentWarningHeight(string message)
        {
            float estimatedWidth = Mathf.Max(120f, EditorGUIUtility.currentViewWidth - 48f);
            float textHeight = EditorStyles.helpBox.CalcHeight(
                new GUIContent(message),
                estimatedWidth
            );

            return Mathf.Max(HelpBoxHeight, textHeight);
        }

        private static void GetSelectionCounts(
            SerializedProperty membersProperty,
            out int selected,
            out int total)
        {
            selected = 0;
            total = membersProperty.arraySize;

            for (int i = 0; i < total; i++)
            {
                SerializedProperty selectedProperty = membersProperty
                    .GetArrayElementAtIndex(i)
                    .FindPropertyRelative("m_isSelected");

                if (selectedProperty != null && selectedProperty.boolValue)
                    selected++;
            }
        }

        private static int GetVisibleMemberCount(
            SerializedProperty membersProperty,
            string filter)
        {
            int count = 0;

            for (int i = 0; i < membersProperty.arraySize; i++)
            {
                SerializedProperty member =
                    membersProperty.GetArrayElementAtIndex(i);

                SerializedProperty nameProperty =
                    member.FindPropertyRelative("m_name");

                SerializedProperty typeProperty =
                    member.FindPropertyRelative("m_memberType");

                SerializedProperty selectedProperty =
                    member.FindPropertyRelative("m_isSelected");

                // Must mirror the checks in DrawMembers.
                if (nameProperty == null ||
                    typeProperty == null ||
                    selectedProperty == null)
                {
                    continue;
                }

                Type memberType = GetCachedType(typeProperty.stringValue);

                if (MatchesFilter(
                    nameProperty.stringValue,
                    memberType,
                    filter))
                {
                    count++;
                }
            }

            return count;
        }

        private static bool MatchesFilter(
            string memberName,
            Type memberType,
            string filter)
        {
            if (string.IsNullOrWhiteSpace(filter))
                return true;

            bool matchesName = memberName.IndexOf(
                filter,
                StringComparison.OrdinalIgnoreCase
            ) >= 0;

            bool matchesType = memberType != null &&
                memberType.Name.IndexOf(
                    filter,
                    StringComparison.OrdinalIgnoreCase
                ) >= 0;

            return matchesName || matchesType;
        }

        private static Type GetCachedType(string typeName)
        {
            if (string.IsNullOrEmpty(typeName))
                return null;

            if (s_typeCache.TryGetValue(typeName, out Type type))
                return type;

            type = TypeResolver.Resolve(typeName);
            s_typeCache[typeName] = type;

            return type;
        }

        #endregion

        #region Load Events

        private static void DrawLoadEvents(
            Rect position,
            SerializedProperty definitionProperty)
        {
            EnsureStyles();

            float lineHeight = EditorGUIUtility.singleLineHeight;

            string key = GetKey(definitionProperty);
            bool expanded = s_expandedLoadEvents.Contains(key);

            bool clicked = GUI.Button(
                new Rect(
                    position.x,
                    position.y,
                    position.width,
                    lineHeight
                ),
                expanded ? "▼ Load Events" : "▶ Load Events",
                s_sectionFoldoutStyle
            );

            if (clicked)
            {
                expanded = !expanded;

                if (expanded)
                    s_expandedLoadEvents.Add(key);
                else
                    s_expandedLoadEvents.Remove(key);

                GUIUtility.ExitGUI();
            }

            if (!expanded)
                return;

            position.y += lineHeight;

            position.x += EventsIndent;
            position.width -= EventsIndent;

            DrawEvent(
                ref position,
                definitionProperty.FindPropertyRelative("m_onPreLoad"),
                "On Pre Load"
            );

            DrawEvent(
                ref position,
                definitionProperty.FindPropertyRelative("m_onPostLoad"),
                "On Post Load"
            );
        }

        private static float GetLoadEventsHeight(
            SerializedProperty definitionProperty)
        {
            float height = EditorGUIUtility.singleLineHeight;

            if (!s_expandedLoadEvents.Contains(GetKey(definitionProperty)))
                return height;

            SerializedProperty preLoadEvent =
                definitionProperty.FindPropertyRelative("m_onPreLoad");

            SerializedProperty postLoadEvent =
                definitionProperty.FindPropertyRelative("m_onPostLoad");

            if (preLoadEvent != null)
            {
                height += Spacing + EditorGUI.GetPropertyHeight(
                    preLoadEvent,
                    true
                );
            }

            if (postLoadEvent != null)
            {
                height += Spacing + EditorGUI.GetPropertyHeight(
                    postLoadEvent,
                    true
                );
            }

            return height;
        }

        private static void DrawEvent(
            ref Rect position,
            SerializedProperty eventProperty,
            string label)
        {
            if (eventProperty == null)
                return;

            position.y += Spacing;

            float height = EditorGUI.GetPropertyHeight(
                eventProperty,
                true
            );

            EditorGUI.PropertyField(
                new Rect(
                    position.x,
                    position.y,
                    position.width,
                    height
                ),
                eventProperty,
                new GUIContent(label),
                true
            );

            position.y += height;
        }

        private static string GetKey(SerializedProperty property)
        {
            UnityEngine.Object targetObject =
                property.serializedObject.targetObject;

            string targetId = targetObject != null
                ? targetObject.GetEntityId().ToString()
                : "0";

            return $"{targetId}:{property.propertyPath}";
        }

        #endregion

        #region Filtering

        private static Dictionary<string, string> GetTargetFilters(
            SerializedProperty property,
            bool create)
        {
            UnityEngine.Object targetObject =
                property.serializedObject.targetObject;

            if (targetObject == null)
                return null;

            EntityId entityId = targetObject.GetEntityId();

            if (s_filters.TryGetValue(entityId, out var filters))
                return filters;

            if (!create)
                return null;

            filters = new Dictionary<string, string>();

            s_filters.Add(entityId, filters);

            return filters;
        }

        private static string GetFilter(SerializedProperty property)
        {
            Dictionary<string, string> filters =
                GetTargetFilters(property, false);

            if (filters == null)
                return string.Empty;

            return filters.TryGetValue(
                property.propertyPath,
                out string filter)
                ? filter
                : string.Empty;
        }

        private static void SetFilter(
            SerializedProperty property,
            string filter)
        {
            Dictionary<string, string> filters =
                GetTargetFilters(property, true);

            if (filters == null)
                return;

            filters[property.propertyPath] = filter;
        }

        #endregion

        #region Definition Management

        private static void RemoveDefinition(
            SerializedProperty definitionProperty)
        {
            if (!TryGetDefinitionsArray(
                definitionProperty,
                out SerializedProperty definitions,
                out int index))
            {
                return;
            }

            Undo.RecordObject(
                definitionProperty.serializedObject.targetObject,
                "Remove Component Serializer Definition"
            );

            definitions.DeleteArrayElementAtIndex(index);

            definitionProperty.serializedObject.ApplyModifiedProperties();

            GUIUtility.ExitGUI();
        }

        private static bool TryGetDefinitionsArray(
            SerializedProperty definitionProperty,
            out SerializedProperty definitions,
            out int index)
        {
            definitions = null;
            index = -1;

            const string marker = ".Array.data[";

            string path = definitionProperty.propertyPath;

            int markerIndex = path.LastIndexOf(
                marker,
                StringComparison.Ordinal
            );

            if (markerIndex < 0)
                return false;

            int indexStart = markerIndex + marker.Length;

            int indexEnd = path.IndexOf(']', indexStart);

            if (indexEnd < 0 ||
                !int.TryParse(
                    path.Substring(
                        indexStart,
                        indexEnd - indexStart
                    ),
                    out index))
            {
                return false;
            }

            string arrayPath = path.Substring(0, markerIndex);

            definitions =
                definitionProperty.serializedObject.FindProperty(arrayPath);

            return definitions != null && definitions.isArray;
        }

        #endregion

        #region Utilities

        private static bool HasOwner(SerializedProperty definitionProperty)
        {
            SerializedProperty ownerProperty =
                definitionProperty.FindPropertyRelative("m_ownerChildIndex");

            return ownerProperty != null && ownerProperty.ulongValue > 0;
        }

        private static GameObject FindOwner(
            SerializedProperty definitionProperty,
            ulong childIndex)
        {
            if (childIndex == 0)
                return null;

            if (definitionProperty.serializedObject.targetObject
                is not GameObjectSaveHandler handler)
            {
                return null;
            }

            IdentifierBase identifier =
                definitionProperty.serializedObject
                    .FindProperty("m_identifier")
                    ?.objectReferenceValue as IdentifierBase;

            if (identifier == null)
                identifier = handler.GetComponent<IdentifierBase>();

            if (identifier == null)
                return null;

            return identifier.TryGetChild(childIndex, out GameObject child)
                ? child
                : null;
        }

        internal static void TryRestoreMissingComponents(
            SerializedProperty componentDefinitions)
        {
            if (componentDefinitions == null || !componentDefinitions.isArray)
                return;

            if (componentDefinitions.serializedObject.targetObject
                is not GameObjectSaveHandler handler)
            {
                return;
            }

            bool changed = false;

            for (int i = 0; i < componentDefinitions.arraySize; i++)
            {
                SerializedProperty element =
                    componentDefinitions.GetArrayElementAtIndex(i);

                SerializedProperty componentProp =
                    element.FindPropertyRelative("m_component");

                if (componentProp == null || componentProp.objectReferenceValue != null)
                    continue;

                Type componentType =
                    GetExpectedComponentType(element.managedReferenceValue);

                if (componentType == null)
                    continue;

                ulong ownerChildIndex =
                    element.FindPropertyRelative("m_ownerChildIndex")?.ulongValue ?? 0;

                GameObject owner = ownerChildIndex == 0
                    ? handler.gameObject
                    : FindOwner(element, ownerChildIndex);

                if (owner == null)
                    continue;

                Component[] candidates = owner.GetComponents(componentType);
                if (candidates == null || candidates.Length == 0)
                    continue;

                uint localNumber = (uint)(
                    element.FindPropertyRelative("m_localNumber")?.intValue ?? 0);

                Component restored = PickAvailableCandidate(
                    componentDefinitions,
                    i,
                    candidates,
                    localNumber
                );

                if (restored == null)
                    continue;

                componentProp.objectReferenceValue = restored;

                if (element.managedReferenceValue is ComponentSerializerDefinition def)
                    def.RefreshMembers();

                changed = true;
            }

            if (changed)
            {
                componentDefinitions.serializedObject.ApplyModifiedProperties();
                EditorUtility.SetDirty(handler);
            }
        }

        private static Type GetExpectedComponentType(object definition)
        {
            for (Type t = definition?.GetType();
                 t != null && t != typeof(object);
                 t = t.BaseType)
            {
                if (t.IsGenericType &&
                    t.GetGenericTypeDefinition() == typeof(ComponentSerializerDefinition<>))
                {
                    return t.GetGenericArguments()[0];
                }
            }

            return null;
        }

        private static Component PickAvailableCandidate(
            SerializedProperty componentDefinitions,
            int currentIndex,
            Component[] candidates,
            uint preferredLocalNumber)
        {
            if (preferredLocalNumber < candidates.Length)
            {
                Component preferred = candidates[preferredLocalNumber];
                if (preferred != null &&
                    !IsComponentTrackedElsewhere(componentDefinitions, currentIndex, preferred))
                {
                    return preferred;
                }
            }

            foreach (Component candidate in candidates)
            {
                if (candidate != null &&
                    !IsComponentTrackedElsewhere(componentDefinitions, currentIndex, candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static bool IsComponentTrackedElsewhere(
            SerializedProperty componentDefinitions,
            int currentIndex,
            Component candidate)
        {
            for (int i = 0; i < componentDefinitions.arraySize; i++)
            {
                if (i == currentIndex)
                    continue;

                SerializedProperty other =
                    componentDefinitions.GetArrayElementAtIndex(i)
                        .FindPropertyRelative("m_component");

                if (other != null && other.objectReferenceValue == candidate)
                    return true;
            }

            return false;
        }

        private static void DrawOwnerRow(
            Rect position,
            SerializedProperty definitionProperty)
        {
            ulong childIndex = definitionProperty
                .FindPropertyRelative("m_ownerChildIndex")?.ulongValue ?? 0;

            GameObject owner = FindOwner(definitionProperty, childIndex);

            GUIContent label = new GUIContent(
                owner != null ? "Owner" : $"Owner (missing #{childIndex})",
                "Child object that holds this component. " +
                "Click to highlight it in the Hierarchy."
            );

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUI.ObjectField(
                    position,
                    label,
                    owner,
                    typeof(GameObject),
                    true
                );
            }

            if (owner == null)
                return;

            // Неактивное поле не реагирует на клики, поэтому поверх него
            // кладём невидимую кнопку на область значения
            Rect valueRect = new Rect(
                position.x + EditorGUIUtility.labelWidth,
                position.y,
                Mathf.Max(0f, position.width - EditorGUIUtility.labelWidth),
                position.height
            );

            if (GUI.Button(valueRect, GUIContent.none, GUIStyle.none))
                EditorGUIUtility.PingObject(owner);
        }

        private static Component GetComponent(
            SerializedProperty property)
        {
            return property
                .FindPropertyRelative("m_component")
                ?.objectReferenceValue as Component;
        }

        private static string GetFriendlyTypeName(Type type)
        {
            if (type == null)
                return "Unknown";

            if (type == typeof(bool)) return "bool";
            if (type == typeof(byte)) return "byte";
            if (type == typeof(sbyte)) return "sbyte";
            if (type == typeof(char)) return "char";
            if (type == typeof(short)) return "short";
            if (type == typeof(ushort)) return "ushort";
            if (type == typeof(int)) return "int";
            if (type == typeof(uint)) return "uint";
            if (type == typeof(long)) return "long";
            if (type == typeof(ulong)) return "ulong";
            if (type == typeof(float)) return "float";
            if (type == typeof(double)) return "double";
            if (type == typeof(decimal)) return "decimal";
            if (type == typeof(string)) return "string";
            if (type == typeof(object)) return "object";

            if (type.IsArray)
            {
                return GetFriendlyTypeName(type.GetElementType()) + "[]";
            }

            if (type.IsGenericType)
            {
                string typeName = type.Name;

                int backtickIndex = typeName.IndexOf('`');

                if (backtickIndex > 0)
                {
                    typeName = typeName.Substring(
                        0,
                        backtickIndex
                    );
                }

                string[] arguments = type.GetGenericArguments()
                    .Select(GetFriendlyTypeName)
                    .ToArray();

                return $"{typeName}<{string.Join(", ", arguments)}>";
            }

            return type.Name;
        }

        #endregion
    }
#endif
}