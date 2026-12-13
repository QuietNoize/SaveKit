namespace QuietNoize.SaveKit.Internal.Data
{
    using QuietNoize.SaveKit.Internal.Serialization;
    using System;
    using System.Collections;
    using UnityEngine;

    [Serializable]
    internal sealed class DictionarySnapshot : MemberSnapshotBase
    {
        [SerializeField] private string m_name;
        [SerializeField] private string m_dictionaryType;
        [SerializeField] private bool m_isNull;
        [SerializeField] private SerializedDictionary m_entries;

        internal override string Name => m_name;
        internal bool IsNull => m_isNull;

        internal override object Value
        {
            get
            {
                if (m_isNull)
                    return null;

                if (m_entries == null)
                    throw new InvalidOperationException(
                        $"Serialized entries are missing for dictionary '{m_name}'."
                    );

                return m_entries.ToDictionary(m_dictionaryType);
            }
        }

        internal DictionarySnapshot(
            string name,
            object value)
        {
            m_name = name;

            if (value == null)
            {
                m_dictionaryType = null;
                m_isNull = true;
                m_entries = null;
                return;
            }

            if (!(value is IEnumerable items) ||
                !SerializedDictionary.IsDictionary(value.GetType()))
            {
                throw new ArgumentException(
                    "Value must be a dictionary.",
                    nameof(value)
                );
            }

            m_dictionaryType = TypeResolver.GetPortableName(value.GetType());
            m_isNull = false;
            m_entries = new SerializedDictionary(items);
        }
    }
}