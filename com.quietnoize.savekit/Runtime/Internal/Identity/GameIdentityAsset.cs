namespace QuietNoize.SaveKit.Internal.Identity
{
    using System;
    using UnityEngine;

    internal sealed class GameIdentityAsset : ScriptableObject
    {
        [SerializeField] private string m_identifier = Guid.NewGuid().ToString();

        internal string Identifier => m_identifier;

#if UNITY_EDITOR
        [NonSerialized] private string m_lockedIdentifier;

        private void OnEnable()
        {
            if (!string.IsNullOrEmpty(m_identifier))
                m_lockedIdentifier = m_identifier;
        }

        private void Reset()
        {
            if (!string.IsNullOrEmpty(m_lockedIdentifier))
            {
                m_identifier = m_lockedIdentifier;
                UnityEditor.EditorUtility.SetDirty(this);
                return;
            }

            if (string.IsNullOrEmpty(m_identifier))
                m_identifier = Guid.NewGuid().ToString();

            m_lockedIdentifier = m_identifier;
        }
#endif
    }
}
