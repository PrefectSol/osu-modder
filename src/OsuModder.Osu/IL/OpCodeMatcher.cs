using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;

namespace OsuModder.Osu.IL
{
    public static class OpCodeMatcher
    {
        private const BindingFlags AllMethods =
            BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static MethodInfo FindMethod(
            OpCode[] signature,
            Type? declaringType = null,
            bool exact = false,
            Func<MethodInfo, bool>? predicate = null)
        {
            IEnumerable<Type> types = declaringType != null
                ? new[] { declaringType }
                : OsuAssembly.Types;

            foreach (Type type in types)
            {
                MethodInfo[] methods;
                try
                {
                    methods = type.GetMethods(AllMethods);
                }
                catch
                {
                    continue;
                }

                foreach (MethodInfo method in methods)
                {
                    if (predicate != null && !predicate(method))
                    {
                        continue;
                    }

                    byte[]? il;
                    try
                    {
                        il = method.GetMethodBody()?.GetILAsByteArray();
                    }
                    catch
                    {
                        continue;
                    }

                    if (il == null || il.Length == 0)
                    {
                        continue;
                    }

                    if (Matches(il, signature, exact))
                    {
                        return method;
                    }
                }
            }

            throw new InvalidOperationException("Failed to resolve osu! method by IL signature.");
        }

        private static bool Matches(byte[] il, OpCode[] signature, bool exact)
        {
            if (signature.Length == 0)
            {
                return false;
            }

            int[]? prefix = exact ? null : BuildPrefixTable(signature);
            int matched = 0;
            int total = 0;
            foreach (OpCode opCode in new OpCodeReader(il).ReadAll())
            {
                total++;
                if (exact)
                {
                    if (matched >= signature.Length || opCode != signature[matched])
                    {
                        return false;
                    }

                    matched++;
                }
                else
                {
                    while (matched > 0 && opCode != signature[matched])
                    {
                        matched = prefix![matched - 1];
                    }

                    if (opCode == signature[matched])
                    {
                        matched++;
                        if (matched == signature.Length)
                        {
                            return true;
                        }
                    }
                }
            }

            return exact && matched == signature.Length && total == signature.Length;
        }

        private static int[] BuildPrefixTable(OpCode[] pattern)
        {
            int[] table = new int[pattern.Length];
            int length = 0;
            for (int i = 1; i < pattern.Length; i++)
            {
                while (length > 0 && pattern[i] != pattern[length])
                {
                    length = table[length - 1];
                }

                if (pattern[i] == pattern[length])
                {
                    length++;
                }

                table[i] = length;
            }

            return table;
        }
    }
}
