using System;

namespace OsuModder.Launcher
{
    internal static class Program
    {
        public static int Main(string[] args)
        {
            string? osuPathOverride = ParseOsuPathArg(args);

            try
            {
                if (OperatingSystem.IsLinux())
                {
                    WinelloConfig config = WinelloConfig.Discover(osuPathOverride);
                    LinuxNetBarrierLauncher launcher = new LinuxNetBarrierLauncher(config);
                    return launcher.Run();
                }

                if (OperatingSystem.IsWindows())
                {
                    WindowsConfig config = WindowsConfig.Discover(osuPathOverride);
                    WindowsNetBarrierLauncher launcher = new WindowsNetBarrierLauncher(config);
                    return launcher.Run();
                }

                Console.Error.WriteLine("[osu-modder] unsupported operating system.");
                return 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[osu-modder] fatal: {ex.Message}");
                return 1;
            }
        }

        private static string? ParseOsuPathArg(string[] args)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], "--osu", StringComparison.Ordinal))
                {
                    return args[i + 1];
                }
            }

            return null;
        }
    }
}
