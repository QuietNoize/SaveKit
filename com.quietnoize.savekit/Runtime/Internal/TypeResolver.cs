namespace QuietNoize.SaveKit.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Reflection;

    internal static class TypeResolver
    {
        private static readonly object s_lock = new();
        private static readonly Dictionary<string, Type> s_cache = new();

        internal static Type Resolve(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName))
                return null;

            lock (s_lock)
            {
                if (s_cache.TryGetValue(typeName, out Type cached))
                    return cached;
            }

            Type resolved = Type.GetType(typeName);

            if (resolved == null)
            {
                Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (int i = 0; i < assemblies.Length; i++)
                {
                    resolved = assemblies[i].GetType(typeName);
                    if (resolved != null)
                        break;
                }
            }

            if (resolved == null && typeName.EndsWith("[]", StringComparison.Ordinal))
            {
                Type elementType = Resolve(typeName.Substring(0, typeName.Length - 2));
                if (elementType != null)
                    resolved = elementType.MakeArrayType();
            }

            if (resolved != null)
            {
                lock (s_lock)
                {
                    s_cache[typeName] = resolved;
                }
            }

            return resolved;
        }
    }
}
