using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace OsuModder.Hook
{
    public static class EntryPoint
    {
        private static string _baseDirectory = string.Empty;
        private static int _initialized;

        public static int Initialize(string argument)
        {
            if (System.Threading.Interlocked.Exchange(ref _initialized, 1) != 0)
            {
                return 0;
            }

            _baseDirectory = Path.GetDirectoryName(typeof(EntryPoint).Assembly.Location)
                ?? AppDomain.CurrentDomain.BaseDirectory;

            AppDomain.CurrentDomain.AssemblyResolve += ResolveAssembly;

            try
            {
                StartInternal(_baseDirectory);
                return 0;
            }
            catch (Exception ex)
            {
                WriteCrashLog(ex);
                return 1;
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void StartInternal(string baseDirectory)
        {
            Bootstrap.Start(baseDirectory);
        }

        private static Assembly? ResolveAssembly(object sender, ResolveEventArgs args)
        {
            AssemblyName requested = new AssemblyName(args.Name);
            string candidate = Path.Combine(_baseDirectory, requested.Name + ".dll");
            if (File.Exists(candidate))
            {
                return Assembly.LoadFrom(candidate);
            }

            return null;
        }

        private static void WriteCrashLog(Exception ex)
        {
            try
            {
                string logPath = Path.Combine(_baseDirectory, "osu-modder.log");
                File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] FATAL: {ex}{Environment.NewLine}");
            }
            catch
            {
            }
        }
    }
}
