using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OsuModder.Osu
{
    public static class OsuAssembly
    {
        private static Assembly? _assembly;
        private static Module? _module;
        private static Type[]? _types;

        public static Assembly Assembly
        {
            get
            {
                EnsureLoaded();
                return _assembly!;
            }
        }

        public static IReadOnlyList<Type> Types
        {
            get
            {
                EnsureLoaded();
                return _types!;
            }
        }

        public static void Initialize(Assembly assembly)
        {
            _assembly = assembly;
            _module = assembly.GetModules().Single();
            _types = LoadTypesSafely(_module);
        }

        public static Type GetType(string fullName)
        {
            EnsureLoaded();
            Type? type = _module!.GetType(fullName, throwOnError: false, ignoreCase: false);
            if (type == null)
            {
                throw new InvalidOperationException($"Type '{fullName}' not found in osu! assembly.");
            }

            return type;
        }

        private static void EnsureLoaded()
        {
            if (_assembly != null && _module != null && _types != null)
            {
                return;
            }

            Assembly? assembly = AppDomain.CurrentDomain
                .GetAssemblies()
                .FirstOrDefault(a => string.Equals(a.GetName().Name, "osu!", StringComparison.Ordinal));

            if (assembly == null)
            {
                throw new InvalidOperationException("Loaded osu! assembly not found in current AppDomain.");
            }

            Initialize(assembly);
        }

        private static Type[] LoadTypesSafely(Module module)
        {
            try
            {
                return module.GetTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                return ex.Types.Where(t => t != null).Cast<Type>().ToArray();
            }
        }
    }
}
