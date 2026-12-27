using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace OsuModder.Launcher
{
    internal sealed class LinuxNetBarrierLauncher
    {
        private readonly WinelloConfig _config;

        public LinuxNetBarrierLauncher(WinelloConfig config)
        {
            _config = config;
        }

        public int Run()
        {
            string bwrapPath = FindInPath("bwrap")
                ?? throw new InvalidOperationException("bubblewrap (bwrap) is required for net-barrier isolation.");

            StopExistingWineServer();

            string injectorDir = Path.GetDirectoryName(_config.InjectorExecutable)!;
            string injectorWinePath = ToWinePath(_config.InjectorExecutable);
            string osuWinePath = ToWinePath(_config.OsuExecutable);

            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = bwrapPath,
                WorkingDirectory = _config.OsuDirectory,
                UseShellExecute = false
            };

            psi.ArgumentList.Add("--dev-bind");
            psi.ArgumentList.Add("/");
            psi.ArgumentList.Add("/");
            psi.ArgumentList.Add("--unshare-net");
            psi.ArgumentList.Add("--die-with-parent");
            psi.ArgumentList.Add("--");
            psi.ArgumentList.Add(_config.WineBinary);
            psi.ArgumentList.Add(injectorWinePath);

            ConfigureEnvironment(psi, injectorDir, osuWinePath);

            Console.WriteLine($"[osu-modder] net-barrier active (bwrap --unshare-net + -devserver localhost)");
            Console.WriteLine($"[osu-modder] osu! path: {_config.OsuExecutable}");
            Console.WriteLine($"[osu-modder] wine: {_config.WineBinary}");
            Console.WriteLine($"[osu-modder] injector: {_config.InjectorExecutable}");

            using Process process = Process.Start(psi)
                ?? throw new InvalidOperationException("Failed to start isolated osu! session.");

            ConsoleCancelEventHandler cancelHandler = (_, e) =>
            {
                e.Cancel = true;
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch
                {
                }
            };

            Console.CancelKeyPress += cancelHandler;
            try
            {
                process.WaitForExit();
                return process.ExitCode;
            }
            finally
            {
                Console.CancelKeyPress -= cancelHandler;
            }
        }

        private void StopExistingWineServer()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = _config.WineServerBinary,
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                psi.ArgumentList.Add("-k");
                psi.Environment["WINEPREFIX"] = _config.WinePrefix;
                psi.Environment["WINE"] = _config.WineBinary;
                psi.Environment["WINESERVER"] = _config.WineServerBinary;
                psi.Environment["WINE_INSTALL_PATH"] = _config.WineInstallPath;

                using Process? p = Process.Start(psi);
                p?.WaitForExit(5000);
            }
            catch
            {
            }
        }

        private void ConfigureEnvironment(ProcessStartInfo psi, string injectorDir, string osuWinePath)
        {
            foreach (KeyValuePair<string, string> pair in _config.ExtraEnv)
            {
                if (!string.Equals(pair.Key, "POST_LAUNCH_ARGS", StringComparison.Ordinal) &&
                    !string.Equals(pair.Key, "PRE_LAUNCH_ARGS", StringComparison.Ordinal))
                {
                    psi.Environment[pair.Key] = pair.Value;
                }
            }

            psi.Environment["XDG_DATA_HOME"] = _config.XdgDataHome;
            psi.Environment["WINE"] = _config.WineBinary;
            psi.Environment["WINESERVER"] = _config.WineServerBinary;
            psi.Environment["WINEPREFIX"] = _config.WinePrefix;
            psi.Environment["WINE_INSTALL_PATH"] = _config.WineInstallPath;
            psi.Environment["WINEDLLOVERRIDES"] = "winemenubuilder.exe=;";
            psi.Environment["OSUMODDER_NET_BARRIER"] = "1";
            psi.Environment["OSUMODDER_OSU_EXE"] = osuWinePath;
            psi.Environment["OSUMODDER_DEVSERVER"] = "localhost";

            string existingRw = Environment.GetEnvironmentVariable("PRESSURE_VESSEL_FILESYSTEMS_RW") ?? string.Empty;
            string[] mounts =
            {
                existingRw,
                _config.XdgDataHome,
                _config.OsuDirectory,
                injectorDir,
                "/mnt",
                "/media",
                "/run/media"
            };
            psi.Environment["PRESSURE_VESSEL_FILESYSTEMS_RW"] = string.Join(
                ":",
                mounts.Where(m => !string.IsNullOrWhiteSpace(m)).Distinct(StringComparer.Ordinal));
        }

        private static string ToWinePath(string linuxPath)
        {
            string full = Path.GetFullPath(linuxPath);
            return "Z:" + full.Replace('/', '\\');
        }

        private static string? FindInPath(string command)
        {
            string? pathEnv = Environment.GetEnvironmentVariable("PATH");
            if (string.IsNullOrWhiteSpace(pathEnv))
            {
                return null;
            }

            foreach (string dir in pathEnv.Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                string full = Path.Combine(dir, command);
                if (File.Exists(full))
                {
                    return full;
                }
            }

            return null;
        }
    }
}
