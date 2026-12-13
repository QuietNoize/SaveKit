namespace QuietNoize.SaveKit.Internal
{
    using System;
    using System.Collections.Generic;
    using System.Text;

    /// <summary>
    /// Turns the type names stored in save files back into <see cref="Type"/> instances.
    /// <para>
    /// Understands plain names (<c>Game.Foo</c>), assembly-qualified names, single-dimensional
    /// arrays, and closed generic types in three spellings:
    /// <c>Ns.Box`1[[System.Int32, mscorlib, Version=...]]</c> (<see cref="Type.FullName"/>),
    /// <c>Ns.Box`1[[System.Int32]]</c> (<see cref="GetPortableName"/>) and
    /// <c>Ns.Box`1[System.Int32]</c> (<see cref="Type.ToString"/>).
    /// Generic arguments are resolved one by one, so a differing assembly version or
    /// name in an argument does not prevent the type from being found.
    /// </para>
    /// </summary>
    internal static class TypeResolver
    {
        private static readonly object s_lock = new();
        private static readonly Dictionary<string, Type> s_cache = new();
        private static readonly HashSet<string> s_missing = new();

        static TypeResolver()
        {
            // A type that was missing may appear once another assembly gets loaded.
            AppDomain.CurrentDomain.AssemblyLoad += (sender, args) =>
            {
                lock (s_lock)
                {
                    s_missing.Clear();
                }
            };
        }

        internal static Type Resolve(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName))
                return null;

            lock (s_lock)
            {
                if (s_cache.TryGetValue(typeName, out Type cached))
                    return cached;

                if (s_missing.Contains(typeName))
                    return null;
            }

            Type resolved = ResolveUncached(typeName);

            lock (s_lock)
            {
                if (resolved != null)
                    s_cache[typeName] = resolved;
                else
                    s_missing.Add(typeName);
            }

            return resolved;
        }

        /// <summary>
        /// Writes a type name without any assembly information, in a form
        /// <see cref="Resolve"/> understands. Unlike <see cref="Type.FullName"/> it stays
        /// stable when a generic argument lives in a differently named or versioned assembly.
        /// </summary>
        internal static string GetPortableName(Type type)
        {
            if (type == null)
                throw new ArgumentNullException(nameof(type));

            if (type.IsArray)
            {
                int rank = type.GetArrayRank();
                string suffix = rank == 1 ? "[]" : "[" + new string(',', rank - 1) + "]";
                return GetPortableName(type.GetElementType()) + suffix;
            }

            if (type.IsGenericType && !type.IsGenericTypeDefinition)
            {
                return type.GetGenericTypeDefinition().FullName +
                       FormatGenericArguments(type.GetGenericArguments());
            }

            return type.FullName ?? type.Name;
        }

        /// <summary>Formats generic arguments as <c>[[A],[B]]</c> using portable names.</summary>
        internal static string FormatGenericArguments(Type[] arguments)
        {
            var builder = new StringBuilder("[");

            for (int i = 0; i < arguments.Length; i++)
            {
                if (i > 0)
                    builder.Append(',');

                builder.Append('[').Append(GetPortableName(arguments[i])).Append(']');
            }

            return builder.Append(']').ToString();
        }

        private static Type ResolveUncached(string typeName)
        {
            Type resolved = GetTypeExact(typeName) ?? ScanAssemblies(typeName);
            if (resolved != null)
                return resolved;

            if (typeName.EndsWith("[]", StringComparison.Ordinal))
            {
                Type elementType = Resolve(typeName.Substring(0, typeName.Length - 2));
                return elementType?.MakeArrayType();
            }

            if (typeName.IndexOf('[') > 0)
                return ResolveGeneric(typeName);

            return null;
        }

        private static Type GetTypeExact(string typeName)
        {
            try
            {
                return Type.GetType(typeName);
            }
            catch (Exception)
            {
                // Malformed name or an assembly named in it cannot be loaded.
                return null;
            }
        }

        private static Type ScanAssemblies(string typeName)
        {
            System.Reflection.Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();

            for (int i = 0; i < assemblies.Length; i++)
            {
                try
                {
                    Type type = assemblies[i].GetType(typeName);
                    if (type != null)
                        return type;
                }
                catch (Exception)
                {
                    // Some assemblies throw on names they cannot parse; keep looking.
                }
            }

            return null;
        }

        private static Type ResolveGeneric(string typeName)
        {
            int open = typeName.IndexOf('[');
            string definitionName = typeName.Substring(0, open);

            if (definitionName.IndexOf('`') < 0)
                return null;

            int position = open;
            if (!TryReadArguments(typeName, ref position, out List<string> arguments) ||
                position != typeName.Length)
            {
                return null;
            }

            Type definition = Resolve(definitionName);
            if (definition == null ||
                !definition.IsGenericTypeDefinition ||
                definition.GetGenericArguments().Length != arguments.Count)
            {
                return null;
            }

            var argumentTypes = new Type[arguments.Count];
            for (int i = 0; i < argumentTypes.Length; i++)
            {
                argumentTypes[i] = ResolveArgument(arguments[i]);
                if (argumentTypes[i] == null)
                    return null;
            }

            try
            {
                return definition.MakeGenericType(argumentTypes);
            }
            catch (ArgumentException)
            {
                // Argument violates a generic constraint.
                return null;
            }
        }

        private static Type ResolveArgument(string argument)
        {
            string name = StripAssembly(argument);

            // Prefer the exact assembly-qualified type when the name carries one.
            if (name.Length != argument.Trim().Length)
            {
                Type exact = GetTypeExact(argument);
                if (exact != null)
                    return exact;
            }

            return Resolve(name);
        }

        /// <summary>Removes the trailing <c>, Assembly, Version=...</c> part at bracket depth 0.</summary>
        private static string StripAssembly(string argument)
        {
            int depth = 0;

            for (int i = 0; i < argument.Length; i++)
            {
                char c = argument[i];

                if (c == '[')
                    depth++;
                else if (c == ']')
                    depth--;
                else if (c == ',' && depth == 0)
                    return argument.Substring(0, i).Trim();
            }

            return argument.Trim();
        }

        /// <summary>
        /// Reads <c>[[A, asm],[B]]</c> or <c>[A,B]</c> starting at <paramref name="position"/>,
        /// leaving it just past the closing bracket.
        /// </summary>
        private static bool TryReadArguments(string text, ref int position, out List<string> arguments)
        {
            arguments = new List<string>();

            if (position >= text.Length || text[position] != '[')
                return false;

            position++;
            bool bracketed = position < text.Length && text[position] == '[';

            while (true)
            {
                if (bracketed)
                {
                    SkipWhitespace(text, ref position);

                    if (position >= text.Length || text[position] != '[')
                        return false;

                    int end = FindClosingBracket(text, position);
                    if (end < 0)
                        return false;

                    arguments.Add(text.Substring(position + 1, end - position - 1));
                    position = end + 1;
                }
                else
                {
                    int start = position;
                    int depth = 0;

                    while (position < text.Length)
                    {
                        char c = text[position];

                        if (c == '[')
                            depth++;
                        else if (c == ']' && depth == 0)
                            break;
                        else if (c == ']')
                            depth--;
                        else if (c == ',' && depth == 0)
                            break;

                        position++;
                    }

                    if (position >= text.Length || position == start)
                        return false;

                    arguments.Add(text.Substring(start, position - start));
                }

                SkipWhitespace(text, ref position);

                if (position >= text.Length)
                    return false;

                if (text[position] == ',')
                {
                    position++;
                    continue;
                }

                if (text[position] == ']')
                {
                    position++;
                    return arguments.Count > 0;
                }

                return false;
            }
        }

        private static int FindClosingBracket(string text, int openIndex)
        {
            int depth = 0;

            for (int i = openIndex; i < text.Length; i++)
            {
                if (text[i] == '[')
                {
                    depth++;
                }
                else if (text[i] == ']')
                {
                    depth--;
                    if (depth == 0)
                        return i;
                }
            }

            return -1;
        }

        private static void SkipWhitespace(string text, ref int position)
        {
            while (position < text.Length && char.IsWhiteSpace(text[position]))
                position++;
        }
    }
}
