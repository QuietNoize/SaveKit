namespace QuietNoize.SaveKit.Serialization
{
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;

    /// <summary>
    /// Defines a component member to be included in serialization,
    /// specifying its name, type, and default selection state.
    /// </summary>
    [Serializable]
    public sealed class MemberSerializerDefinition
    {
        private static readonly BindingFlags FieldFlags =
            BindingFlags.Instance |
            BindingFlags.Public |
            BindingFlags.NonPublic |
            BindingFlags.DeclaredOnly;

        [SerializeField] private string m_name;
        [SerializeField] private string m_memberType;
        [SerializeField] private bool m_isSelected;

        internal string Name => m_name;
        internal Type MemberType => TypeResolver.Resolve(m_memberType);
        internal bool IsSelected => m_isSelected;

        /// <summary>
        /// Initializes a new member serializer definition.
        /// </summary>
        /// <param name="name">The name of the component member.</param>
        /// <param name="memberType">The type of the component member.</param>
        /// <param name="isSelected">
        /// Whether the member should be selected for serialization by default.
        /// </param>
        public MemberSerializerDefinition(
            string name,
            Type memberType,
            bool isSelected = false)
        {
            m_name = name;
            m_memberType = TypeResolver.GetPortableName(memberType);
            m_isSelected = isSelected;
        }

        internal static MemberSerializerDefinition[] GetDefaultMembers(
            Component component)
        {
            if (component == null)
                throw new ArgumentNullException(nameof(component));

            var members = new List<MemberSerializerDefinition>();

            Type currentType = component.GetType();

            while (currentType != null &&
                   currentType != typeof(Component) &&
                   currentType != typeof(Behaviour) &&
                   currentType != typeof(MonoBehaviour))
            {
                FieldInfo[] fields = currentType.GetFields(FieldFlags);

                foreach (FieldInfo field in fields)
                {
                    if (field.IsStatic ||
                        field.IsLiteral ||
                        field.IsInitOnly ||
                        field.IsDefined(typeof(NonSerializedAttribute), false))
                    {
                        continue;
                    }

                    bool isSerializeReference = field.IsDefined(typeof(SerializeReference), true);
                    bool isSerializable =
                        field.IsPublic ||
                        field.IsDefined(typeof(SerializeField), true) ||
                        field.IsDefined(typeof(SaveableMemberAttribute), true) ||
                        isSerializeReference;

                    if (!isSerializable)
                        continue;

                    if (!isSerializeReference && !IsSerializableType(field.FieldType))
                        continue;

                    members.Add(new MemberSerializerDefinition(
                        field.Name,
                        field.FieldType
                    ));
                }

                currentType = currentType.BaseType;
            }

            return members.ToArray();
        }

        private static bool IsSerializableType(Type type, bool allowAssetReferences = true)
        {
            if (type == null)
                return false;

            if (typeof(Delegate).IsAssignableFrom(type))
                return false;

            if (typeof(UnityEngine.Object).IsAssignableFrom(type))
                return allowAssetReferences && IsSupportedUnityObjectType(type);

            if (type.IsArray)
            {
                return type.GetArrayRank() == 1 &&
                       IsSerializableElement(type.GetElementType(), allowAssetReferences);
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                return IsSerializableElement(
                    type.GetGenericArguments()[0],
                    allowAssetReferences);
            }

            if (SerializedDictionary.TryGetKeyValueTypes(
                type,
                out Type keyType,
                out Type valueType))
            {
                return IsSerializableElement(keyType, allowAssetReferences) &&
                       IsSerializableElement(valueType, allowAssetReferences);
            }

            Type nullable = Nullable.GetUnderlyingType(type);
            if (nullable != null)
                return IsSerializableType(nullable, false);

            return type.IsPrimitive ||
                   type.IsEnum ||
                   type == typeof(string) ||
                   type == typeof(decimal) ||
                   type.IsSerializable ||
                   (type.IsValueType && type.Namespace == "UnityEngine");
        }

        private static bool IsSerializableElement(Type elementType, bool allowAssetReferences)
        {
            if (allowAssetReferences && IsSupportedUnityObjectType(elementType))
                return true;

            return IsSerializableType(elementType, false);
        }

        private static bool IsSupportedUnityObjectType(Type type) =>
            IsAssetType(type) || IsComponentType(type);

        private static bool IsAssetType(Type type) =>
            typeof(ScriptableObject).IsAssignableFrom(type);

        private static bool IsComponentType(Type type) =>
            typeof(Component).IsAssignableFrom(type);

        internal MemberSerializer ToSerializer()
        {
            return new MemberSerializer(
                m_name,
                MemberType
            );
        }

        internal void SetSelected(bool isSelected)
        {
            m_isSelected = isSelected;
        }
    }
}