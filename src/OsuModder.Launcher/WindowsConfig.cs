using System;
using System.Diagnostics;
using System.IO;

namespace OsuModder.Launcher
{
    internal sealed class WindowsConfig
    {
        public string OsuDirectory { get; }
        public string OsuExecutable { get; }
        public string InjectorExecutable { get; }

        private WindowsConfig(string osuDirectory, string osuExecutable, string injectorExecutable)
        {
            OsuDirectory = osuDirectory;
            OsuExecutable = osuExecutable;
            InjectorExecutable = injectorExecutable;
        }

        public static WindowsConfig Discover(string? osuPathOverride)
        {
            string osuExecutable = ResolveOsuExecutable(osuPathOverride);
            string osuDirectory = Path.GetDirectoryName(osuExecutable)!;
            string injectorExecutable = ResolveInjectorPath();

            return new WindowsConfig(osuDirectory, osuExecutable, injectorExecutable);
        }

        private static string ResolveOsuExecutable(string? osuPathOverride)
        {
            if (!string.IsNullOrWhiteSpace(osuPathOverride))
            {
                string full = Path.GetFullPath(osuPathOverride);
                string candidate = Directory.Exists(full) ? Path.Combine(full, "osu!.exe") : full;
                if (!File.Exists(candidate))
                {
                    throw new FileNotFoundException($"osu!.exe not found at '{candidate}'.");
                }

                return Path.GetFullPath(candidate);
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string[] candidates =
            {
                Path.Combine(localAppData, "osu!", "osu!.exe"),
                @"C:\osu!\osu!.exe",
                Path.Combine(Environment.CurrentDirectory, "osu!.exe")
            };

            foreach (string candidate in candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate) && File.Exists(candidate))
                {
                    return Path.GetFullPath(candidate);
                }
            }

            string? fromRegistry = TryFindFromRegistry();
            if (fromRegistry != null && File.Exists(fromRegistry))
            {
                return Path.GetFullPath(fromRegistry);
            }

            throw new FileNotFoundException("osu!.exe not found. Pass --osu <path> to specify its location.");
        }

        private static string? TryFindFromRegistry()
        {
            string[] keys =
            {
                @"HKCU\Software\Classes\osu!\shell\open\command",
                @"HKCR\osu!\shell\open\command",
                @"HKCU\Software\Classes\osu\shell\open\command",
                @"HKCR\osu\shell\open\command"
            };

            foreach (string key in keys)
            {
                try
                {
                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = "reg.exe",
                        UseShellExecute = false,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        CreateNoWindow = true
                    };
                    psi.ArgumentList.Add("query");
                    psi.ArgumentList.Add(key);
                    psi.ArgumentList.Add("/ve");

                    using Process? p = Process.Start(psi);
                    if (p == null)
                    {
                        continue;
                    }

                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(3000);
                    if (p.ExitCode != 0)
                    {
                        continue;
                    }

                    string? extracted = ExtractExecutablePath(output);
                    if (extracted != null && File.Exists(extracted))
                    {
                        return extracted;
                    }
                }
                catch
                {
                }
            }

            return null;
        }

        private static string? ExtractExecutablePath(string registryOutput)
        {
            int idx = registryOutput.IndexOf("osu!.exe", StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return null;
            }

            int end = idx + "osu!.exe".Length;
            int start = registryOutput.LastIndexOf('"', idx);
            if (start >= 0)
            {
                return registryOutput.Substring(start + 1, end - start - 1);
            }

            start = registryOutput.LastIndexOf("REG_SZ", idx, StringComparison.OrdinalIgnoreCase);
            if (start < 0)
            {
                return null;
            }

            return registryOutput.Substring(start + 6, end - start - 6).Trim();
        }

        private static string ResolveInjectorPath()
        {
            string payloadCandidate = Path.Combine(AppContext.BaseDirectory, "payload", "OsuModder.Injector.exe");
            if (File.Exists(payloadCandidate))
            {
                return Path.GetFullPath(payloadCandidate);
            }

            string siblingCandidate = Path.Combine(AppContext.BaseDirectory, "OsuModder.Injector.exe");
            if (File.Exists(siblingCandidate))
            {
                return Path.GetFullPath(siblingCandidate);
            }

            throw new FileNotFoundException($"OsuModder.Injector.exe not found near '{AppContext.BaseDirectory}'.");
        }
    }
}
