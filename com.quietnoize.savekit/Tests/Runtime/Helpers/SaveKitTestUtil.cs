[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("QuietNoize.SaveKit.Tests.Editor")]

namespace QuietNoize.SaveKit.Tests
{
    using QuietNoize.SaveKit.Identification;
    using QuietNoize.SaveKit.Internal;
    using QuietNoize.SaveKit.Serialization;
    using System;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;
    using Object = UnityEngine.Object;

    /// <summary>
    /// Helpers that build SaveKit objects the same way the Inspector would,
    /// without needing a scene or serialized assets.
    /// </summary>
    internal static class SaveKitTestUtil
    {
        private const BindingFlags NonPublicInstance =
            BindingFlags.Instance | BindingFlags.NonPublic;

        public static string UniqueName(string prefix)
        {
            return prefix + "_" + Guid.NewGuid().ToString("N");
        }

        /// <summary>
        /// Creates a definition for <paramref name="component"/> and selects the
        /// given members. With no names, every discovered member is selected.
        /// </summary>
        public static ComponentSerializerDefinition CreateDefinition<T>(
            T component,
            uint localNumber = 0,
            params string[] selectedMembers)
            where T : Component
        {
            if (!ComponentSerializerDefinition<T>.TryCreate(
                    component,
                    localNumber,
                    out ComponentSerializerDefinition<T> definition))
            {
                throw new InvalidOperationException(
                    "Unable to create a definition for " + typeof(T).Name + "."
                );
            }

            FieldInfo membersField = typeof(ComponentSerializerDefinition)
                .GetField("m_members", NonPublicInstance);

            var members = (MemberSerializerDefinition[])membersField.GetValue(definition);

            bool selectAll = selectedMembers == null || selectedMembers.Length == 0;

            foreach (MemberSerializerDefinition member in members)
            {
                if (selectAll || Array.IndexOf(selectedMembers, member.Name) >= 0)
                    member.SetSelected(true);
            }

            return definition;
        }

        /// <summary>
        /// Creates an INACTIVE GameObject with an identifier on it. Add your components,
        /// then call <see cref="FinishSaveObject"/> to attach the handler and activate it.
        /// The handler must be configured while the object is inactive, otherwise its
        /// Awake would run before the definitions are injected.
        /// </summary>
        public static GameObject BeginSaveObject(string name, Type identifierType = null)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.AddComponent(identifierType ?? typeof(StringIdentifier));
            return go;
        }

        public static GameObjectSaveHandler FinishSaveObject(
            GameObject go,
            int order,
            params ComponentSerializerDefinition[] definitions)
        {
            var handler = go.AddComponent<GameObjectSaveHandler>();

            SetPrivate(
                handler,
                "m_componentDefinitions",
                new List<ComponentSerializerDefinition>(definitions)
            );

            SetPrivate(handler, "m_order", order);
            SetPrivate(handler, "m_isSceneObject", true);

            go.SetActive(true);

            return handler;
        }

        /// <summary>
        /// One-call setup: identifier + <see cref="SaveKitTestBehaviour"/> + handler.
        /// </summary>
        public static GameObjectSaveHandler CreateSaveObject(
            string name,
            int order,
            out SaveKitTestBehaviour behaviour,
            Type identifierType = null,
            string[] selectedMembers = null)
        {
            GameObject go = BeginSaveObject(name, identifierType);

            behaviour = go.AddComponent<SaveKitTestBehaviour>();

            ComponentSerializerDefinition definition =
                CreateDefinition(behaviour, 0, selectedMembers);

            return FinishSaveObject(go, order, definition);
        }

        public static void DestroyAllTombstones()
        {
            TombstoneSaveHandler[] tombstones = Object.FindObjectsByType<TombstoneSaveHandler>(
                FindObjectsInactive.Include
            );

            foreach (TombstoneSaveHandler tombstone in tombstones)
            {
                if (tombstone != null)
                    Object.Destroy(tombstone.gameObject);
            }
        }

        private static void SetPrivate(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, NonPublicInstance);

            if (field == null)
                throw new MissingFieldException(target.GetType().Name, fieldName);

            field.SetValue(target, value);
        }
    }
}
