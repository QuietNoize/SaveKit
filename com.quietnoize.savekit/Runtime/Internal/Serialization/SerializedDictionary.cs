namespace QuietNoize.SaveKit.Internal.Serialization
{
    using System;
    using System.Collections;
    using System.Collections.Generic;
    using System.Reflection;
    using UnityEngine;

    [Serializable]
    internal sealed class SerializedDictionary
    {
        [Serializable]
        internal struct Entry
        {
            [SerializeField] private SerializedValue m_key;
            [SerializeField] private SerializedValue m_value;

            internal SerializedValue Key => m_key;
            internal SerializedValue Value => m_value;

            internal Entry(SerializedValue key, SerializedValue value)
            {
                m_key = key;
                m_value = value;
            }
        }

        [SerializeField]
        private Entry[] m_entries = Array.Empty<Entry>();

        internal IReadOnlyList<Entry> Entries => m_entries;

        public SerializedDictionary() { }

        public SerializedDictionary(IEnumerable dictionary)
        {
            if (dictionary == null)
                throw new ArgumentNullException(nameof(dictionary));

            if (!IsDictionary(dictionary.GetType()))
                throw new ArgumentException(
                    "Value must be a dictionary.",
                    nameof(dictionary)
                );

            var entries = new List<Entry>();

            if (dictionary is IDictionary nonGeneric)
            {
                foreach (DictionaryEntry entry in nonGeneric)
                {
                    entries.Add(new Entry(
                        SerializedValue.FromObject(entry.Key),
                        SerializedValue.FromObject(entry.Value)
                    ));
                }
            }
            else
            {
                PropertyInfo keyProperty = null;
                PropertyInfo valueProperty = null;

                foreach (object item in dictionary)
                {
                    if (item == null)
                        continue;

                    if (keyProperty == null)
                    {
                        Type itemType = item.GetType();
                        keyProperty = itemType.GetProperty("Key");
                        valueProperty = itemType.GetProperty("Value");
                    }

                    entries.Add(new Entry(
                        SerializedValue.FromObject(keyProperty?.GetValue(item)),
                        SerializedValue.FromObject(valueProperty?.GetValue(item))
                    ));
                }
            }

            m_entries = entries.ToArray();
        }

        public object ToDictionary(string dictionaryTypeName)
        {
            if (string.IsNullOrWhiteSpace(dictionaryTypeName))
                throw new ArgumentException(
                    "Dictionary type cannot be null or empty.",
                    nameof(dictionaryTypeName)
                );

            Type dictionaryType = TypeResolver.Resolve(dictionaryTypeName);

            if (dictionaryType == null)
                throw new TypeLoadException(
                    $"Unable to resolve dictionary type '{dictionaryTypeName}'."
                );

            if (!IsDictionary(dictionaryType))
                throw new NotSupportedException(
                    $"Type '{dictionaryType.FullName}' is not a supported dictionary type."
                );

            GetKeyValueTypes(dictionaryType, out Type keyType, out Type valueType);

            Type concreteType = GetConcreteType(dictionaryType, keyType, valueType);
            object dictionary = Activator.CreateInstance(concreteType);

            Entry[] entries = m_entries ?? Array.Empty<Entry>();

            if (dictionary is IDictionary nonGeneric)
            {
                for (int i = 0; i < entries.Length; i++)
                {
                    object key = GetEntryValue(entries[i].Key, keyType, "key");
                    object value = GetEntryValue(entries[i].Value, valueType, "value");
                    nonGeneric.Add(key, value);
                }

                return dictionary;
            }

            MethodInfo addMethod = concreteType.GetMethod(
                "Add",
                BindingFlags.Public | BindingFlags.Instance,
                null,
                new[] { keyType, valueType },
                null
            );

            if (addMethod == null)
                throw new NotSupportedException(
                    $"Dictionary '{concreteType.FullName}' does not have a supported Add method."
                );

            for (int i = 0; i < entries.Length; i++)
            {
                object key = GetEntryValue(entries[i].Key, keyType, "key");
                object value = GetEntryValue(entries[i].Value, valueType, "value");
                addMethod.Invoke(dictionary, new[] { key, value });
            }

            return dictionary;
        }

        private static object GetEntryValue(
            SerializedValue serializedValue,
            Type expectedType,
            string role)
        {
            object value = serializedValue?.ToObject();

            if (value == null)
            {
                if (expectedType.IsValueType &&
                    Nullable.GetUnderlyingType(expectedType) == null)
                {
                    throw new InvalidOperationException(
                        $"Cannot assign null to dictionary {role} of type '{expectedType.FullName}'."
                    );
                }

                return null;
            }

            Type nullableType = Nullable.GetUnderlyingType(expectedType);
            Type targetType = nullableType ?? expectedType;

            if (!targetType.IsAssignableFrom(value.GetType()))
                throw new InvalidCastException(
                    $"Cannot assign '{value.GetType().FullName}' " +
                    $"to dictionary {role} of type '{expectedType.FullName}'."
                );

            return value;
        }

        private static void GetKeyValueTypes(
            Type dictionaryType,
            out Type keyType,
            out Type valueType)
        {
            if (TryGetGenericDictionaryArguments(dictionaryType, out keyType, out valueType))
                return;

            foreach (Type interfaceType in dictionaryType.GetInterfaces())
            {
                if (TryGetGenericDictionaryArguments(interfaceType, out keyType, out valueType))
                    return;
            }

            keyType = typeof(object);
            valueType = typeof(object);
        }

        private static bool TryGetGenericDictionaryArguments(
            Type type,
            out Type keyType,
            out Type valueType)
        {
            if (type.IsGenericType)
            {
                Type definition = type.GetGenericTypeDefinition();

                if (definition == typeof(IDictionary<,>) ||
                    definition == typeof(IReadOnlyDictionary<,>))
                {
                    Type[] args = type.GetGenericArguments();
                    keyType = args[0];
                    valueType = args[1];
                    return true;
                }
            }

            keyType = null;
            valueType = null;
            return false;
        }

        private static Type GetConcreteType(
            Type dictionaryType,
            Type keyType,
            Type valueType)
        {
            if (!dictionaryType.IsInterface && !dictionaryType.IsAbstract)
                return dictionaryType;

            if (dictionaryType == typeof(IDictionary))
                return typeof(Hashtable);

            Type dictType = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);

            if (dictionaryType.IsAssignableFrom(dictType))
                return dictType;

            throw new NotSupportedException(
                $"Unable to determine a concrete dictionary type for '{dictionaryType.FullName}'."
            );
        }

        internal static bool IsDictionary(Type type)
        {
            if (typeof(IDictionary).IsAssignableFrom(type))
                return true;

            if (IsGenericDictionaryInterface(type))
                return true;

            foreach (Type interfaceType in type.GetInterfaces())
            {
                if (IsGenericDictionaryInterface(interfaceType))
                    return true;
            }

            return false;
        }

        private static bool IsGenericDictionaryInterface(Type type)
        {
            if (!type.IsGenericType)
                return false;

            Type definition = type.GetGenericTypeDefinition();
            return definition == typeof(IDictionary<,>) ||
                   definition == typeof(IReadOnlyDictionary<,>);
        }

        internal static bool TryGetKeyValueTypes(
            Type dictionaryType,
            out Type keyType,
            out Type valueType)
        {
            if (TryGetGenericDictionaryArguments(dictionaryType, out keyType, out valueType))
                return true;

            foreach (Type interfaceType in dictionaryType.GetInterfaces())
            {
                if (TryGetGenericDictionaryArguments(interfaceType, out keyType, out valueType))
                    return true;
            }

            keyType = null;
            valueType = null;
            return false;
        }
    }
}