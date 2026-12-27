using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using HoLLy.ManagedInjector;

namespace OsuModder.Injector
{
    internal static class Program
    {
        public static int Main(string[] args)
        {
            try
            {
                string netBarrier = Environment.GetEnvironmentVariable("OSUMODDER_NET_BARRIER") ?? string.Empty;
                if (!string.Equals(netBarrier, "1", StringComparison.Ordinal))
                {
                    Console.Error.WriteLine("[osu-modder-injector] refusing to start without active net-barrier.");
                    return 2;
                }

                string devServer = Environment.GetEnvironmentVariable("OSUMODDER_DEVSERVER") ?? "localhost";
                if (string.IsNullOrWhiteSpace(devServer) ||
                    devServer.IndexOf("ppy.sh", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    Console.Error.WriteLine("[osu-modder-injector] refusing to connect to official Bancho server.");
                    return 3;
                }

                string osuExe = ResolveOsuExecutable(args);
                string hookDll = ResolveHookLibrary();

                Console.WriteLine($"[osu-modder-injector] starting {osuExe} -devserver {devServer}");

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = osuExe,
                    Arguments = $"-devserver {devServer}",
                    WorkingDirectory = Path.GetDirectoryName(osuExe) ?? Environment.CurrentDirectory,
                    UseShellExecute = false
                };

                using Process osuProcess = Process.Start(psi)
                    ?? throw new InvalidOperationException("Failed to launch osu!.exe.");

                WaitForOsuWindow(osuProcess, TimeSpan.FromSeconds(30));

                if (osuProcess.HasExited)
                {
                    Console.Error.WriteLine($"[osu-modder-injector] osu!.exe exited early with code {osuProcess.ExitCode}.");
                    return osuProcess.ExitCode;
                }

                Thread.Sleep(1000);

                Console.WriteLine($"[osu-modder-injector] injecting {hookDll} into pid {osuProcess.Id}");
                using (InjectableProcess target = new InjectableProcess((uint)osuProcess.Id))
                {
                    target.Inject(hookDll, "OsuModder.Hook.EntryPoint", "Initialize");
                }

                Console.WriteLine("[osu-modder-injector] injection complete, waiting for osu!.exe exit");
                osuProcess.WaitForExit();
                return osuProcess.ExitCode;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[osu-modder-injector] error: {ex}");
                return 1;
            }
        }

        private static string ResolveOsuExecutable(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--osu", StringComparison.Ordinal))
                {
                    return Path.GetFullPath(args[i + 1]);
                }
            }

            string envPath = Environment.GetEnvironmentVariable("OSUMODDER_OSU_EXE") ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(envPath) && File.Exists(envPath))
            {
                return Path.GetFullPath(envPath);
            }

            string localPath = Path.Combine(Environment.CurrentDirectory, "osu!.exe");
            if (File.Exists(localPath))
            {
                return Path.GetFullPath(localPath);
            }

            throw new FileNotFoundException("osu!.exe could not be located.");
        }

        private static string ResolveHookLibrary()
        {
            string baseDir = Path.GetDirectoryName(typeof(Program).Assembly.Location)
                ?? AppDomain.CurrentDomain.BaseDirectory;
            string hookPath = Path.Combine(baseDir, "OsuModder.Hook.dll");
            if (!File.Exists(hookPath))
            {
                throw new FileNotFoundException($"OsuModder.Hook.dll not found at '{hookPath}'.");
            }

            return Path.GetFullPath(hookPath);
        }

        private static void WaitForOsuWindow(Process process, TimeSpan timeout)
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.Elapsed < timeout)
            {
                process.Refresh();
                if (process.HasExited)
                {
                    return;
                }

                if (process.MainWindowHandle != IntPtr.Zero)
                {
                    return;
                }

                Thread.Sleep(200);
            }
        }
    }
}
