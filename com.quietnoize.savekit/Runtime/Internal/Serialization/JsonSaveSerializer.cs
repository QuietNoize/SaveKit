namespace QuietNoize.SaveKit.Internal.Serialization
{
    using System;
    using System.Collections;
    using System.Collections.Concurrent;
    using System.Collections.Generic;
    using System.Globalization;
    using System.Reflection;
    using System.Runtime.CompilerServices;
    using System.Runtime.Serialization;
    using System.Text;
    using UnityEngine;

    internal static class JsonSaveSerializer
    {
        private static readonly ConcurrentDictionary<Type, SerializableField[]> s_fieldCache = new();
        private static readonly ConcurrentDictionary<string, Type> s_typeCache = new();

        internal static string ToJson<T>(T value, bool prettyPrint = false)
        {
            if (ReferenceEquals(value, null))
                throw new ArgumentNullException(nameof(value));

            return ToJson((object)value, prettyPrint);
        }

        internal static string ToJson(object value, bool prettyPrint = false)
        {
            if (value == null)
                throw new ArgumentNullException(nameof(value));

            var context = new WriteContext(prettyPrint);
            context.WriteRoot(value);
            return context.ToString();
        }

        internal static T FromJson<T>(string json)
        {
            return (T)FromJson(json, typeof(T), null);
        }

        internal static T FromJson<T>(string json, Action<string> onUnresolvedReference)
        {
            return (T)FromJson(json, typeof(T), onUnresolvedReference);
        }

        internal static object FromJson(string json, Type type)
        {
            return FromJson(json, type, null);
        }

        internal static object FromJson(
            string json,
            Type type,
            Action<string> onUnresolvedReference)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException(
                    "JSON cannot be null or empty.",
                    nameof(json)
                );

            if (type == null)
                throw new ArgumentNullException(nameof(type));

            object parsed = JsonParser.Parse(json);
            var context = new ReadContext(parsed, onUnresolvedReference);
            return context.DeserializeRoot(parsed, type);
        }

        internal static bool TryFromJson<T>(string json, out T result)
        {
            result = default;

            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                result = FromJson<T>(json);
                return !ReferenceEquals(result, null);
            }
            catch (ArgumentException)
            {
                return false;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        private readonly struct SerializableField
        {
            public readonly FieldInfo Field;
            public readonly bool IsSerializeReference;

            public SerializableField(FieldInfo field, bool isSerializeReference)
            {
                Field = field;
                IsSerializeReference = isSerializeReference;
            }
        }

        private static SerializableField[] GetSerializableFields(Type type)
        {
            return s_fieldCache.GetOrAdd(type, static t =>
            {
                var hierarchy = new List<Type>();
                for (Type current = t;
                     current != null && current != typeof(object) && current != typeof(ValueType);
                     current = current.BaseType)
                {
                    hierarchy.Add(current);
                }

                hierarchy.Reverse();

                var result = new List<SerializableField>();
                const BindingFlags flags =
                    BindingFlags.Instance |
                    BindingFlags.Public |
                    BindingFlags.NonPublic |
                    BindingFlags.DeclaredOnly;

                foreach (Type current in hierarchy)
                {
                    foreach (FieldInfo field in current.GetFields(flags))
                    {
                        if (field.IsLiteral || field.IsStatic)
                            continue;

                        if (field.IsDefined(typeof(NonSerializedAttribute), true))
                            continue;

                        bool isRef = field.IsDefined(typeof(SerializeReference), true);
                        bool isSer = field.IsDefined(typeof(SerializeField), true);

                        if (!field.IsPublic && !isSer && !isRef)
                            continue;

                        result.Add(new SerializableField(field, isRef));
                    }
                }

                return result.ToArray();
            });
        }

        private static Type ResolveReferenceType(string assemblyName, string ns, string className)
        {
            if (string.IsNullOrEmpty(className))
                return null;

            string fullName = string.IsNullOrEmpty(ns)
                ? className.Replace('/', '+')
                : $"{ns}.{className.Replace('/', '+')}";

            string cacheKey = $"{assemblyName}|{fullName}";

            return s_typeCache.GetOrAdd(cacheKey, _ =>
            {
                // Closed generic types carry their arguments in the class name.
                if (fullName.IndexOf('[') >= 0)
                    return TypeResolver.Resolve(fullName);

                if (!string.IsNullOrEmpty(assemblyName))
                {
                    try
                    {
                        Assembly asm = Assembly.Load(assemblyName);
                        Type type = asm?.GetType(fullName, false);
                        if (IsInstantiable(type))
                            return type;
                    }
                    catch { }
                }

                foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type type = asm.GetType(fullName, false);
                    if (IsInstantiable(type))
                        return type;
                }

                return null;
            });
        }

        // An open generic definition (e.g. a save written before generic arguments were
        // recorded) cannot be instantiated, so it counts as unresolved.
        private static bool IsInstantiable(Type type)
        {
            return type != null && !type.ContainsGenericParameters;
        }

        private static bool IsEmptyOrDefaultField(object value, Type declaredType)
        {
            if (value == null)
                return true;

            if (value is string s)
                return s.Length == 0;

            if (value is ICollection collection)
                return collection.Count == 0;

            Type type = value.GetType();
            if (!type.IsValueType)
                return false;

            if (type == typeof(bool)) return !(bool)value;
            if (type == typeof(char)) return (char)value == '\0';
            if (type == typeof(float)) return (float)value == 0f;
            if (type == typeof(double)) return (double)value == 0d;
            if (type == typeof(decimal)) return (decimal)value == 0m;

            if (type.IsEnum)
                return Convert.ToInt64(value, CultureInfo.InvariantCulture) == 0L;

            if (type.IsPrimitive)
                return Convert.ToDecimal(value, CultureInfo.InvariantCulture) == 0m;

            SerializableField[] fields = GetSerializableFields(type);
            for (int i = 0; i < fields.Length; i++)
            {
                object child = fields[i].Field.GetValue(value);
                if (!IsEmptyOrDefaultField(child, fields[i].Field.FieldType))
                    return false;
            }

            return true;
        }

        private sealed class ReferenceEqualityComparer : IEqualityComparer<object>
        {
            public static readonly ReferenceEqualityComparer Instance = new();
            bool IEqualityComparer<object>.Equals(object x, object y) => ReferenceEquals(x, y);
            int IEqualityComparer<object>.GetHashCode(object obj) => RuntimeHelpers.GetHashCode(obj);
        }

        private sealed class WriteContext
        {
            private readonly StringBuilder m_sb = new();
            private readonly bool m_pretty;
            private readonly Dictionary<object, long> m_refIds = new(ReferenceEqualityComparer.Instance);
            private readonly List<(long Rid, object Instance)> m_pendingRefs = new();
            private long m_nextRid = 1000;
            private int m_depth;

            public WriteContext(bool pretty)
            {
                m_pretty = pretty;
            }

            public override string ToString() => m_sb.ToString();

            public void WriteRoot(object root)
            {
                if (IsSimpleValue(root.GetType()))
                {
                    WriteValue(root, root.GetType(), false);
                    return;
                }

                m_sb.Append('{');
                m_depth++;

                bool first = WriteFields(root, root.GetType());

                if (m_pendingRefs.Count > 0)
                {
                    if (!first) m_sb.Append(',');
                    first = false;

                    WriteIndentOrNothing();
                    WriteString("references");
                    WriteColon();
                    WriteReferencesBlock();
                }

                m_depth--;
                if (!first)
                    WriteIndentOrNothing();

                m_sb.Append('}');
            }

            private bool WriteFields(object instance, Type type)
            {
                SerializableField[] fields = GetSerializableFields(type);
                bool first = true;

                for (int i = 0; i < fields.Length; i++)
                {
                    SerializableField sf = fields[i];
                    object fieldVal = sf.Field.GetValue(instance);

                    if (IsEmptyOrDefaultField(fieldVal, sf.Field.FieldType))
                        continue;

                    if (!first) m_sb.Append(',');
                    first = false;

                    WriteIndentOrNothing();
                    WriteString(sf.Field.Name);
                    WriteColon();
                    WriteValue(fieldVal, sf.Field.FieldType, sf.IsSerializeReference);
                }

                return first;
            }

            private void WriteReferencesBlock()
            {
                m_sb.Append('{');
                m_depth++;

                WriteIndentOrNothing();
                WriteString("version");
                WriteColon();
                m_sb.Append('2');
                m_sb.Append(',');

                WriteIndentOrNothing();
                WriteString("RefIds");
                WriteColon();
                m_sb.Append('[');
                m_depth++;

                for (int i = 0; i < m_pendingRefs.Count; i++)
                {
                    if (i > 0) m_sb.Append(',');
                    (long rid, object instance) = m_pendingRefs[i];
                    Type type = instance.GetType();

                    WriteIndentOrNothing();
                    m_sb.Append('{');
                    m_depth++;

                    WriteIndentOrNothing();
                    WriteString("rid");
                    WriteColon();
                    m_sb.Append(rid.ToString(CultureInfo.InvariantCulture));
                    m_sb.Append(',');

                    WriteIndentOrNothing();
                    WriteString("type");
                    WriteColon();
                    WriteTypeDescriptor(type);
                    m_sb.Append(',');

                    WriteIndentOrNothing();
                    WriteString("data");
                    WriteColon();
                    WriteObjectBody(instance, type);

                    m_depth--;
                    WriteIndentOrNothing();
                    m_sb.Append('}');
                }

                m_depth--;
                WriteIndentOrNothing();
                m_sb.Append(']');

                m_depth--;
                WriteIndentOrNothing();
                m_sb.Append('}');
            }

            private void WriteTypeDescriptor(Type type)
            {
                string className = type.IsNested
                    ? GetNestedClassName(type)
                    : type.Name;

                // Type.Name drops generic arguments ("Box`1" for both Box<int> and Box<string>),
                // so they are appended explicitly or the concrete type cannot be restored.
                if (type.IsGenericType)
                    className += TypeResolver.FormatGenericArguments(type.GetGenericArguments());

                m_sb.Append('{');
                m_depth++;

                WriteIndentOrNothing();
                WriteString("class");
                WriteColon();
                WriteString(className);
                m_sb.Append(',');

                WriteIndentOrNothing();
                WriteString("ns");
                WriteColon();
                WriteString(type.Namespace ?? string.Empty);
                m_sb.Append(',');

                WriteIndentOrNothing();
                WriteString("asm");
                WriteColon();
                WriteString(type.Assembly.GetName().Name);

                m_depth--;
                WriteIndentOrNothing();
                m_sb.Append('}');
            }

            private static string GetNestedClassName(Type type)
            {
                var names = new List<string>();
                Type current = type;
                while (current != null)
                {
                    names.Add(current.Name);
                    current = current.DeclaringType;
                }
                names.Reverse();
                return string.Join("/", names);
            }

            private void WriteValue(object value, Type declaredType, bool isSerializeReference)
            {
                if (isSerializeReference)
                {
                    if (value == null)
                    {
                        WriteRid(-2);
                        return;
                    }

                    if (IsCollectionType(declaredType, out Type elemType))
                    {
                        WriteCollection((IEnumerable)value, elemType, true);
                        return;
                    }

                    long rid = RegisterReference(value);
                    WriteRid(rid);
                    return;
                }

                if (value == null)
                {
                    m_sb.Append("null");
                    return;
                }

                Type runtimeType = value.GetType();

                if (runtimeType == typeof(string))
                {
                    WriteString((string)value);
                    return;
                }

                if (runtimeType == typeof(bool))
                {
                    m_sb.Append((bool)value ? "true" : "false");
                    return;
                }

                if (runtimeType == typeof(char))
                {
                    m_sb.Append(((int)(char)value).ToString(CultureInfo.InvariantCulture));
                    return;
                }

                if (runtimeType.IsEnum)
                {
                    Type underlying = Enum.GetUnderlyingType(runtimeType);
                    object raw = Convert.ChangeType(value, underlying, CultureInfo.InvariantCulture);
                    m_sb.Append(Convert.ToString(raw, CultureInfo.InvariantCulture));
                    return;
                }

                if (runtimeType == typeof(float))
                {
                    float f = (float)value;
                    m_sb.Append(float.IsNaN(f) || float.IsInfinity(f)
                        ? "0"
                        : f.ToString("R", CultureInfo.InvariantCulture));
                    return;
                }

                if (runtimeType == typeof(double))
                {
                    double d = (double)value;
                    m_sb.Append(double.IsNaN(d) || double.IsInfinity(d)
                        ? "0"
                        : d.ToString("R", CultureInfo.InvariantCulture));
                    return;
                }

                if (runtimeType == typeof(decimal))
                {
                    m_sb.Append(((decimal)value).ToString(CultureInfo.InvariantCulture));
                    return;
                }

                if (runtimeType.IsPrimitive)
                {
                    m_sb.Append(Convert.ToString(value, CultureInfo.InvariantCulture));
                    return;
                }

                if (IsCollectionType(runtimeType, out Type elementType))
                {
                    WriteCollection((IEnumerable)value, elementType, false);
                    return;
                }

                WriteObjectBody(value, runtimeType);
            }

            private void WriteCollection(IEnumerable items, Type elementType, bool isSerializeReference)
            {
                m_sb.Append('[');
                m_depth++;

                bool first = true;
                foreach (object item in items)
                {
                    if (!first) m_sb.Append(',');
                    first = false;

                    WriteIndentOrNothing();
                    WriteValue(item, elementType, isSerializeReference);
                }

                m_depth--;
                if (!first)
                    WriteIndentOrNothing();

                m_sb.Append(']');
            }

            private void WriteObjectBody(object instance, Type type)
            {
                m_sb.Append('{');
                m_depth++;

                bool first = WriteFields(instance, type);

                m_depth--;
                if (!first)
                    WriteIndentOrNothing();

                m_sb.Append('}');
            }

            private long RegisterReference(object instance)
            {
                if (m_refIds.TryGetValue(instance, out long existing))
                    return existing;

                long rid = m_nextRid++;
                m_refIds[instance] = rid;
                m_pendingRefs.Add((rid, instance));
                return rid;
            }

            private void WriteRid(long rid)
            {
                m_sb.Append("{\"rid\":");
                if (m_pretty) m_sb.Append(' ');
                m_sb.Append(rid.ToString(CultureInfo.InvariantCulture));
                m_sb.Append('}');
            }

            private void WriteString(string text)
            {
                m_sb.Append('"');
                for (int i = 0; i < text.Length; i++)
                {
                    char c = text[i];
                    switch (c)
                    {
                        case '"': m_sb.Append("\\\""); break;
                        case '\\': m_sb.Append("\\\\"); break;
                        case '\b': m_sb.Append("\\b"); break;
                        case '\f': m_sb.Append("\\f"); break;
                        case '\n': m_sb.Append("\\n"); break;
                        case '\r': m_sb.Append("\\r"); break;
                        case '\t': m_sb.Append("\\t"); break;
                        default:
                            if (c < 0x20)
                            {
                                m_sb.Append("\\u");
                                m_sb.Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                m_sb.Append(c);
                            }
                            break;
                    }
                }
                m_sb.Append('"');
            }

            private void WriteColon()
            {
                m_sb.Append(m_pretty ? ": " : ":");
            }

            private void WriteIndentOrNothing()
            {
                if (!m_pretty)
                    return;

                m_sb.Append('\n');
                for (int i = 0; i < m_depth; i++)
                    m_sb.Append("    ");
            }

            private static bool IsSimpleValue(Type type)
            {
                return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal);
            }
        }

        private sealed class ReadContext
        {
            private readonly Dictionary<long, Dictionary<string, object>> m_refEntries = new();
            private readonly Dictionary<long, object> m_resolvedRefs = new();
            private readonly Action<string> m_onUnresolvedReference;

            public ReadContext(object rootParsed, Action<string> onUnresolvedReference = null)
            {
                m_onUnresolvedReference = onUnresolvedReference;
                if (rootParsed is not Dictionary<string, object> rootDict)
                    return;

                if (!rootDict.TryGetValue("references", out object refsObj) ||
                    refsObj is not Dictionary<string, object> refsDict)
                    return;

                if (!refsDict.TryGetValue("RefIds", out object refIdsObj) ||
                    refIdsObj is not List<object> refList)
                    return;

                foreach (object item in refList)
                {
                    if (item is not Dictionary<string, object> entry)
                        continue;

                    if (entry.TryGetValue("rid", out object ridObj) &&
                        TryConvertToInt64(ridObj, out long rid))
                    {
                        m_refEntries[rid] = entry;
                    }
                }
            }

            public object DeserializeRoot(object parsed, Type type)
            {
                return DeserializeValue(parsed, type, false);
            }

            private object DeserializeValue(object token, Type targetType, bool isSerializeReference)
            {
                Type nullableUnderlying = Nullable.GetUnderlyingType(targetType);
                if (nullableUnderlying != null)
                {
                    if (token == null)
                        return null;
                    targetType = nullableUnderlying;
                }

                if (isSerializeReference)
                {
                    if (token == null)
                        return null;

                    if (IsCollectionType(targetType, out Type elemType))
                        return DeserializeCollection(token, targetType, elemType, true);

                    if (token is Dictionary<string, object> refObj &&
                        refObj.TryGetValue("rid", out object ridObj) &&
                        TryConvertToInt64(ridObj, out long rid))
                    {
                        return ResolveReference(rid);
                    }

                    return null;
                }

                if (token == null)
                    return targetType.IsValueType ? Activator.CreateInstance(targetType) : null;

                if (targetType == typeof(string))
                    return token as string ?? token.ToString();

                if (targetType == typeof(bool))
                    return token is bool b ? b : Convert.ToBoolean(token, CultureInfo.InvariantCulture);

                if (targetType == typeof(char))
                {
                    if (token is string s && s.Length > 0)
                        return s[0];
                    return (char)ConvertToInt32(token);
                }

                if (targetType.IsEnum)
                {
                    if (token is string enumStr)
                        return Enum.Parse(targetType, enumStr, true);

                    Type underlying = Enum.GetUnderlyingType(targetType);
                    object num = ConvertNumber(token, underlying);
                    return Enum.ToObject(targetType, num);
                }

                if (targetType.IsPrimitive || targetType == typeof(decimal))
                    return ConvertNumber(token, targetType);

                if (IsCollectionType(targetType, out Type elementType))
                    return DeserializeCollection(token, targetType, elementType, false);

                if (token is Dictionary<string, object> dict)
                {
                    object instance = CreateInstance(targetType);
                    PopulateObject(instance, targetType, dict);
                    return instance;
                }

                throw new ArgumentException($"Cannot deserialize token into '{targetType.FullName}'.");
            }

            private object ResolveReference(long rid)
            {
                if (rid < 0)
                    return null;

                if (m_resolvedRefs.TryGetValue(rid, out object cached))
                    return cached;

                if (!m_refEntries.TryGetValue(rid, out Dictionary<string, object> entry))
                    return null;

                if (!entry.TryGetValue("type", out object typeObj) ||
                    typeObj is not Dictionary<string, object> typeDict)
                    return null;

                typeDict.TryGetValue("asm", out object asmObj);
                typeDict.TryGetValue("ns", out object nsObj);
                typeDict.TryGetValue("class", out object clsObj);

                Type concreteType = ResolveReferenceType(
                    asmObj as string,
                    nsObj as string,
                    clsObj as string
                );

                if (concreteType == null)
                {
                    string message = $"Unable to resolve [SerializeReference] type '{nsObj}.{clsObj}, {asmObj}'.";
                    if (m_onUnresolvedReference != null)
                    {
                        m_onUnresolvedReference(message);
                        return null;
                    }

                    throw new TypeLoadException(message);
                }

                object instance = CreateInstance(concreteType);
                m_resolvedRefs[rid] = instance;

                if (entry.TryGetValue("data", out object dataObj) &&
                    dataObj is Dictionary<string, object> dataDict)
                {
                    PopulateObject(instance, concreteType, dataDict);
                }

                return instance;
            }

            private void PopulateObject(object instance, Type type, Dictionary<string, object> dict)
            {
                SerializableField[] fields = GetSerializableFields(type);

                for (int i = 0; i < fields.Length; i++)
                {
                    SerializableField sf = fields[i];

                    if (dict.TryGetValue(sf.Field.Name, out object token))
                    {
                        object value = DeserializeValue(token, sf.Field.FieldType, sf.IsSerializeReference);
                        sf.Field.SetValue(instance, value);
                        continue;
                    }

                    if (IsCollectionType(sf.Field.FieldType, out Type elemType) &&
                        sf.Field.GetValue(instance) == null)
                    {
                        object emptyCollection = sf.Field.FieldType.IsArray
                            ? Array.CreateInstance(elemType, 0)
                            : Activator.CreateInstance(sf.Field.FieldType);
                        sf.Field.SetValue(instance, emptyCollection);
                    }
                }
            }

            private object DeserializeCollection(
                object token,
                Type collectionType,
                Type elementType,
                bool isSerializeReference)
            {
                if (token is not List<object> list)
                    return null;

                if (collectionType.IsArray)
                {
                    Array array = Array.CreateInstance(elementType, list.Count);
                    for (int i = 0; i < list.Count; i++)
                    {
                        object item = DeserializeValue(list[i], elementType, isSerializeReference);
                        array.SetValue(item, i);
                    }
                    return array;
                }

                IList result = (IList)CreateInstance(collectionType);
                for (int i = 0; i < list.Count; i++)
                {
                    object item = DeserializeValue(list[i], elementType, isSerializeReference);
                    result.Add(item);
                }
                return result;
            }

            private static object CreateInstance(Type type)
            {
                if (type.IsValueType)
                    return Activator.CreateInstance(type);

                ConstructorInfo ctor = type.GetConstructor(
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                    null,
                    Type.EmptyTypes,
                    null
                );

                return ctor != null
                    ? ctor.Invoke(null)
                    : FormatterServices.GetUninitializedObject(type);
            }

            private static object ConvertNumber(object token, Type targetType)
            {
                string raw = token is JsonNumber num
                    ? num.Raw
                    : Convert.ToString(token, CultureInfo.InvariantCulture);

                if (targetType == typeof(int)) return int.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(uint)) return uint.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(long)) return long.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(ulong)) return ulong.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(float)) return float.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(double)) return double.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(decimal)) return decimal.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(byte)) return byte.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(sbyte)) return sbyte.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(short)) return short.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
                if (targetType == typeof(ushort)) return ushort.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);

                return Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
            }

            private static int ConvertToInt32(object token)
            {
                string raw = token is JsonNumber num
                    ? num.Raw
                    : Convert.ToString(token, CultureInfo.InvariantCulture);
                return int.Parse(raw, NumberStyles.Any, CultureInfo.InvariantCulture);
            }

            private static bool TryConvertToInt64(object token, out long value)
            {
                string raw = token is JsonNumber num
                    ? num.Raw
                    : Convert.ToString(token, CultureInfo.InvariantCulture);
                return long.TryParse(raw, NumberStyles.Any, CultureInfo.InvariantCulture, out value);
            }
        }

        private static bool IsCollectionType(Type type, out Type elementType)
        {
            if (type.IsArray)
            {
                elementType = type.GetElementType();
                return true;
            }

            if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(List<>))
            {
                elementType = type.GetGenericArguments()[0];
                return true;
            }

            elementType = null;
            return false;
        }

        private readonly struct JsonNumber
        {
            public readonly string Raw;
            public JsonNumber(string raw) => Raw = raw;
            public override string ToString() => Raw;
        }

        private ref struct JsonParser
        {
            private readonly string m_json;
            private int m_pos;

            private JsonParser(string json)
            {
                m_json = json;
                m_pos = 0;
            }

            public static object Parse(string json)
            {
                var parser = new JsonParser(json);
                object value = parser.ReadValue();
                parser.SkipWhitespace();

                if (parser.m_pos < parser.m_json.Length)
                    throw new ArgumentException("Unexpected trailing characters in JSON.", nameof(json));

                return value;
            }

            private object ReadValue()
            {
                SkipWhitespace();

                if (m_pos >= m_json.Length)
                    throw new ArgumentException("Unexpected end of JSON.");

                char c = m_json[m_pos];
                switch (c)
                {
                    case '{': return ReadObject();
                    case '[': return ReadArray();
                    case '"': return ReadString();
                    case 't': ExpectLiteral("true"); return true;
                    case 'f': ExpectLiteral("false"); return false;
                    case 'n': ExpectLiteral("null"); return null;
                    default:
                        if (c == '-' || (c >= '0' && c <= '9'))
                            return ReadNumber();
                        throw new ArgumentException($"Unexpected token '{c}' at position {m_pos}.");
                }
            }

            private Dictionary<string, object> ReadObject()
            {
                m_pos++; // '{'
                var dict = new Dictionary<string, object>(StringComparer.Ordinal);
                SkipWhitespace();

                if (m_pos < m_json.Length && m_json[m_pos] == '}')
                {
                    m_pos++;
                    return dict;
                }

                while (true)
                {
                    SkipWhitespace();
                    if (m_pos >= m_json.Length || m_json[m_pos] != '"')
                        throw new ArgumentException($"Expected string key at position {m_pos}.");

                    string key = ReadString();
                    SkipWhitespace();

                    if (m_pos >= m_json.Length || m_json[m_pos] != ':')
                        throw new ArgumentException($"Expected ':' at position {m_pos}.");
                    m_pos++;

                    dict[key] = ReadValue();
                    SkipWhitespace();

                    if (m_pos >= m_json.Length)
                        throw new ArgumentException("Unterminated JSON object.");

                    char next = m_json[m_pos++];
                    if (next == '}')
                        return dict;

                    if (next != ',')
                        throw new ArgumentException($"Expected ',' or '}}' at position {m_pos - 1}.");
                }
            }

            private List<object> ReadArray()
            {
                m_pos++; // '['
                var list = new List<object>();
                SkipWhitespace();

                if (m_pos < m_json.Length && m_json[m_pos] == ']')
                {
                    m_pos++;
                    return list;
                }

                while (true)
                {
                    list.Add(ReadValue());
                    SkipWhitespace();

                    if (m_pos >= m_json.Length)
                        throw new ArgumentException("Unterminated JSON array.");

                    char next = m_json[m_pos++];
                    if (next == ']')
                        return list;

                    if (next != ',')
                        throw new ArgumentException($"Expected ',' or ']' at position {m_pos - 1}.");
                }
            }

            private string ReadString()
            {
                m_pos++; // '"'
                var sb = new StringBuilder();

                while (m_pos < m_json.Length)
                {
                    char c = m_json[m_pos++];
                    if (c == '"')
                        return sb.ToString();

                    if (c != '\\')
                    {
                        sb.Append(c);
                        continue;
                    }

                    if (m_pos >= m_json.Length)
                        throw new ArgumentException("Unterminated escape sequence in JSON string.");

                    char esc = m_json[m_pos++];
                    switch (esc)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (m_pos + 4 > m_json.Length)
                                throw new ArgumentException("Invalid unicode escape in JSON string.");
                            string hex = m_json.Substring(m_pos, 4);
                            sb.Append((char)Convert.ToInt32(hex, 16));
                            m_pos += 4;
                            break;
                        default:
                            throw new ArgumentException($"Invalid escape '\\{esc}' in JSON string.");
                    }
                }

                throw new ArgumentException("Unterminated JSON string.");
            }

            private JsonNumber ReadNumber()
            {
                int start = m_pos;
                if (m_json[m_pos] == '-') m_pos++;

                bool hasDigits = false;
                while (m_pos < m_json.Length && m_json[m_pos] >= '0' && m_json[m_pos] <= '9')
                {
                    hasDigits = true;
                    m_pos++;
                }

                if (!hasDigits)
                    throw new ArgumentException($"Invalid number at position {start}.");

                if (m_pos < m_json.Length && m_json[m_pos] == '.')
                {
                    m_pos++;
                    bool hasFrac = false;
                    while (m_pos < m_json.Length && m_json[m_pos] >= '0' && m_json[m_pos] <= '9')
                    {
                        hasFrac = true;
                        m_pos++;
                    }
                    if (!hasFrac)
                        throw new ArgumentException($"Invalid number fraction at position {start}.");
                }

                if (m_pos < m_json.Length && (m_json[m_pos] == 'e' || m_json[m_pos] == 'E'))
                {
                    m_pos++;
                    if (m_pos < m_json.Length && (m_json[m_pos] == '+' || m_json[m_pos] == '-'))
                        m_pos++;

                    bool hasExp = false;
                    while (m_pos < m_json.Length && m_json[m_pos] >= '0' && m_json[m_pos] <= '9')
                    {
                        hasExp = true;
                        m_pos++;
                    }
                    if (!hasExp)
                        throw new ArgumentException($"Invalid number exponent at position {start}.");
                }

                return new JsonNumber(m_json.Substring(start, m_pos - start));
            }

            private void ExpectLiteral(string literal)
            {
                if (m_pos + literal.Length > m_json.Length ||
                    string.Compare(m_json, m_pos, literal, 0, literal.Length, StringComparison.Ordinal) != 0)
                {
                    throw new ArgumentException($"Expected '{literal}' at position {m_pos}.");
                }

                m_pos += literal.Length;
            }

            private void SkipWhitespace()
            {
                while (m_pos < m_json.Length)
                {
                    char c = m_json[m_pos];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n')
                        m_pos++;
                    else
                        break;
                }
            }
        }
    }
}