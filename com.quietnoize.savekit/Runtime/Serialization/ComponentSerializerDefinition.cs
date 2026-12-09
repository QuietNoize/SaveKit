namespace QuietNoize.SaveKit.Serialization
{
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Reflection;
    using UnityEngine;
    using UnityEngine.Events;

    /// <summary>
    /// Defines the serialization settings for a component, including
    /// the members that should be serialized and its local identifier.
    /// </summary>
    [Serializable]
    public abstract class ComponentSerializerDefinition
    {
        [SerializeField] protected MemberSerializerDefinition[] m_members;
        [SerializeField] protected uint m_localNumber = 0;
        [SerializeField] protected int m_ownerChildNumber = -1;

        [SerializeField] private UnityEvent m_onPreLoad = new();
        [SerializeField] private UnityEvent m_onPostLoad = new();

        protected static readonly Dictionary<Type, Type> s_definitionTypes = new();

        private protected ComponentSerializer CreateSerializer(
            Component component,
            uint localNumber,
            int ownerChildNumber,
            MemberSerializer[] members)
        {
            return new ComponentSerializer(
                component,
                localNumber,
                members,
                m_onPreLoad,
                m_onPostLoad,
                ownerChildNumber
            );
        }

        internal abstract ComponentSerializer ToSerializer();

#if UNITY_EDITOR
        /// <summary>
        /// Refreshes the member definitions based on the current component state.
        /// Preserves selection states for members that still exist.
        /// </summary>
        /// <remarks>
        /// This method is intended for internal editor use only.
        /// Do not call it manually or from custom inspectors.
        /// Member definitions are refreshed automatically when the
        /// GameObjectSaveHandler inspector is enabled.
        /// </remarks>
        public abstract void RefreshMembers();
#endif
    }

    /// <summary>
    /// Defines the serialization settings for a specific component type.
    /// Provides default member discovery and allows custom serialization
    /// definitions through inheritance.
    /// </summary>
    /// <typeparam name="T">The type of component to serialize.</typeparam>
    [Serializable]
    public class ComponentSerializerDefinition<T>
        : ComponentSerializerDefinition
        where T : Component
    {
        [SerializeField] protected T m_component;

        internal static bool CanCreate()
        {
            Type componentType = typeof(T);

            return FindDefinitionType(componentType) != null ||
                   typeof(MonoBehaviour).IsAssignableFrom(componentType);
        }

        internal static bool TryCreate(
            Component component,
            uint localNumber,
            out ComponentSerializerDefinition<T> definition)
        {
            if (component == null || component.GetType() != typeof(T))
            {
                definition = null;
                return false;
            }

            Type componentType = typeof(T);
            Type definitionType = FindDefinitionType(componentType);

            if (definitionType == null &&
                !typeof(MonoBehaviour).IsAssignableFrom(componentType))
            {
                definition = null;
                return false;
            }

            definition = definitionType != null
                ? (ComponentSerializerDefinition<T>)Activator.CreateInstance(
                    definitionType,
                    true)
                : new ComponentSerializerDefinition<T>();

            definition.m_component = (T)component;
            definition.m_localNumber = localNumber;

            definition.InitializeMembers();
            return true;
        }

        private void InitializeMembers()
        {
            var newMembers = GetMembers();

            if (m_members != null)
            {
                foreach (var newMember in newMembers)
                {
                    var oldMember = m_members.FirstOrDefault(
                        m => m.Name == newMember.Name &&
                             m.MemberType == newMember.MemberType
                    );

                    if (oldMember != null)
                        newMember.SetSelected(oldMember.IsSelected);
                }
            }

            m_members = newMembers;
        }

        private static Type FindDefinitionType(Type componentType)
        {
            if (s_definitionTypes.TryGetValue(componentType, out Type cachedType))
                return cachedType;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                foreach (Type type in GetAssemblyTypes(assembly))
                {
                    if (type.IsAbstract || type.IsInterface)
                        continue;

                    Type currentType = type;

                    while (currentType != null)
                    {
                        if (currentType.IsGenericType &&
                            currentType.GetGenericTypeDefinition() ==
                            typeof(ComponentSerializerDefinition<>))
                        {
                            Type genericArgument = currentType.GetGenericArguments()[0];

                            if (genericArgument == componentType)
                            {
                                s_definitionTypes[componentType] = type;
                                return type;
                            }
                        }

                        currentType = currentType.BaseType;
                    }
                }
            }

            s_definitionTypes[componentType] = null;
            return null;

            IEnumerable<Type> GetAssemblyTypes(Assembly assembly)
            {
                try
                {
                    return assembly.GetTypes();
                }
                catch (ReflectionTypeLoadException exception)
                {
                    return exception.Types;
                }
            }
        }

        internal sealed override ComponentSerializer ToSerializer()
        {
            if (m_component == null)
                return null;

            var memberSerializers = new List<MemberSerializer>();

            foreach (var member in m_members ?? Array.Empty<MemberSerializerDefinition>())
            {
                if (!member.IsSelected)
                    continue;

                var newMemberSerializer = member.ToSerializer();
                memberSerializers.Add(newMemberSerializer);
            }

            return CreateSerializer(
                m_component,
                m_localNumber,
                m_ownerChildNumber,
                memberSerializers.ToArray()
            );
        }

        /// <summary>
        /// Gets the members that should be included in serialization.
        /// By default, discovers serializable members of the component.
        /// </summary>
        /// <returns>The member serialization definitions.</returns>
        protected virtual MemberSerializerDefinition[] GetMembers()
        {
            return MemberSerializerDefinition.GetDefaultMembers(m_component);
        }

#if UNITY_EDITOR
        /// <inheritdoc/>
        public override sealed void RefreshMembers()
        {
            if (m_component == null)
                return;

            InitializeMembers();
        }
#endif
    }
}
