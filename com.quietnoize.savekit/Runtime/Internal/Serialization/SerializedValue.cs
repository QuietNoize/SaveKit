namespace QuietNoize.SaveKit.Internal.Serialization
{
    using System;
    using System.Reflection;
    using UnityEngine;

    [Serializable]
    internal sealed class SerializedValue
    {
        [Serializable]
        private class ValueWrapper<T>
        {
            public T Value;

            public ValueWrapper(T value)
            {
                Value = value;
            }
        }

        [SerializeField] private string m_type;
        [SerializeField] private string m_json;

        public string TypeName => m_type;
        public string Json => m_json;

        private SerializedValue(string type, string json)
        {
            m_type = type;
            m_json = json;
        }

        public static SerializedValue FromObject(object value)
        {
            if (value == null)
                return new SerializedValue(null, null);

            var valueType = value.GetType();

            var wrapperType = typeof(ValueWrapper<>)
                .MakeGenericType(valueType);

            object wrapper = Activator.CreateInstance(
                wrapperType,
                value
            );

            string json = JsonSaveSerializer.ToJson(wrapper);

            return new SerializedValue(
                valueType.AssemblyQualifiedName,
                json
            );
        }

        public object ToObject()
        {
            if (string.IsNullOrEmpty(m_type))
                return null;

            var valueType = Type.GetType(m_type);

            if (valueType == null)
                throw new TypeLoadException(
                    $"Unable to resolve saved type '{m_type}'."
                );

            var wrapperType = typeof(ValueWrapper<>)
                .MakeGenericType(valueType);

            object wrapper = JsonSaveSerializer.FromJson(
                m_json,
                wrapperType
            );

            FieldInfo field = wrapperType.GetField(
                nameof(ValueWrapper<object>.Value)
            );

            object result = field.GetValue(wrapper);
            return valueType == typeof(string)
                && result == null
                ? string.Empty : result;
        }
    }
}
