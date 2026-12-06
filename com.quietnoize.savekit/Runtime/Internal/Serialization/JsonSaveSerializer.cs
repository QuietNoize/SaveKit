namespace QuietNoize.SaveKit.Internal.Serialization
{
    using System;
    using UnityEngine;

    internal static class JsonSaveSerializer
    {
        internal static string ToJson<T>(T value, bool prettyPrint = true)
        {
            if (ReferenceEquals(value, null))
                throw new ArgumentNullException(nameof(value));

            return JsonUtility.ToJson(value, prettyPrint);
        }

        internal static T FromJson<T>(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException(
                    "JSON cannot be null or empty.",
                    nameof(json)
                );

            return JsonUtility.FromJson<T>(json);
        }

        internal static bool TryFromJson<T>(string json, out T result)
        {
            result = default;

            if (string.IsNullOrWhiteSpace(json))
                return false;

            try
            {
                result = JsonUtility.FromJson<T>(json);
                return !ReferenceEquals(result, null);
            }
            catch (ArgumentException)
            {
                return false;
            }
        }
    }
}