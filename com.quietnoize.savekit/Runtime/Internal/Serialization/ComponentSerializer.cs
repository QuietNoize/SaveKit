namespace QuietNoize.SaveKit.Internal.Serialization
{
    using QuietNoize.SaveKit.Internal.Data;
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using UnityEngine;
    using UnityEngine.Events;

    [Serializable]
    internal sealed class ComponentSerializer
    {
        private Component m_component;
        private uint m_localNumber = 0;
        private MemberSerializer[] m_members;
        private readonly UnityEvent m_preLoadEvent;
        private readonly UnityEvent m_postLoadEvent;
        private readonly ulong m_ownerChildIndex;

        internal Type ComponentType => m_component?.GetType();
        internal uint LocalNumber => m_localNumber;
        internal ulong OwnerChildIndex => m_ownerChildIndex;

        internal ComponentSerializer() { }

        internal ComponentSerializer(
            Component component,
            uint localNumber,
            MemberSerializer[] members,
            UnityEvent preLoadEvent,
            UnityEvent postLoadEvent,
            ulong ownerChildIndex = 0)
        {
            if (component == null)
                throw new ArgumentNullException(nameof(component));

            m_component = component;
            m_localNumber = localNumber;
            m_members = members;
            m_preLoadEvent = preLoadEvent;
            m_postLoadEvent = postLoadEvent;
            m_ownerChildIndex = ownerChildIndex;
        }

        internal void OnAwake()
        {
            if (m_component == null)
                return;

            foreach (var member in m_members)
            {
                member.OnAwake(m_component);
            }
        }

        internal ComponentSnapshot ToSnapshot(bool isSceneObject)
        {
            if (m_component == null)
                throw new InvalidOperationException("Component is null.");

            List<MemberSnapshotBase> memberSnapshots = new();

            foreach (var member in m_members)
            {
                object value = member.GetValue(m_component);

                if (isSceneObject && !member.IsDirty(value))
                    continue;

                memberSnapshots.Add(member.ToSnapshot(value));
            }

            bool isEnabled = m_component switch
            {
                Behaviour b => b.enabled,
                Renderer r => r.enabled,
                Collider c => c.enabled,
                _ => true
            };

            return new ComponentSnapshot(
                m_component.GetType().FullName,
                m_localNumber,
                isEnabled,
                memberSnapshots.ToArray(),
                m_ownerChildIndex
            );
        }

        internal void ApplySnapshot(ComponentSnapshot snapshot)
        {
            if (m_component == null)
                throw new InvalidOperationException("Component is null.");

            if (TypeResolver.Resolve(snapshot.Type) != m_component.GetType())
            {
                throw new InvalidOperationException(
                    $"Snapshot type mismatch. Expected '{m_component.GetType().FullName}', " +
                    $"got '{snapshot.Type}'."
                );
            }

            foreach (var member in m_members)
            {
                var memberSnapshot = snapshot.Members?.FirstOrDefault(
                    f => f.Name == member.Name
                );

                if (memberSnapshot == null)
                {
                    member.ResetToInitial(m_component);
                    continue;
                }

                member.ApplySnapshot(m_component, memberSnapshot);
            }

            switch (m_component)
            {
                case Behaviour b: b.enabled = snapshot.IsEnabled; break;
                case Renderer r: r.enabled = snapshot.IsEnabled; break;
                case Collider c: c.enabled = snapshot.IsEnabled; break;
            }
        }

        internal void OverrideComponent(Component component)
        {
            if (component == null)
                throw new ArgumentNullException(nameof(component));

            if (component.GetType() != ComponentType)
            {
                throw new InvalidOperationException(
                    $"Component type mismatch. Expected '{ComponentType}', " +
                    $"got '{component.GetType()}'."
                );
            }

            m_component = component;
        }

        internal void OnPreLoad()
        {
            m_preLoadEvent?.Invoke();

            if (m_component is IPreLoadHandler preLoadHandler)
            {
                preLoadHandler.OnPreLoad();
            }
        }

        internal void OnPostLoad()
        {
            m_postLoadEvent?.Invoke();

            if (m_component is IPostLoadHandler postLoadHandler)
            {
                postLoadHandler.OnPostLoad();
            }
        }
    }
}