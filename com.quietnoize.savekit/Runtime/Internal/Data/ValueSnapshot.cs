namespace QuietNoize.SaveKit.Internal.Data
{
    using System;
    using QuietNoize.SaveKit.Internal.Serialization;
    using UnityEngine;

    [Serializable]
    internal sealed class ValueSnapshot : MemberSnapshotBase
    {
        [SerializeField] private string m_name;
        [SerializeField] private SerializedValue m_value;

        internal override string Name => m_name;
        internal override object Value => m_value?.ToObject();

        public ValueSnapshot(
            string name,
            object value)
        {
            m_name = name;
            m_value = SerializedValue.FromObject(value);
        }
    }
}
