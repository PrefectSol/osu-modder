using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OsuModder.Launcher
{
    internal sealed class WinelloConfig
    {
        public string OsuDirectory { get; }
        public string OsuExecutable { get; }
        public string WineBinary { get; }
        public string WineServerBinary { get; }
        public string WinePrefix { get; }
        public string WineInstallPath { get; }
        public string XdgDataHome { get; }
        public string InjectorExecutable { get; }
        public IReadOnlyDictionary<string, string> ExtraEnv { get; }

        private WinelloConfig(
            string osuDirectory,
            string osuExecutable,
            string wineBinary,
            string wineServerBinary,
            string winePrefix,
            string wineInstallPath,
            string xdgDataHome,
            string injectorExecutable,
            Dictionary<string, string> extraEnv)
        {
            OsuDirectory = osuDirectory;
            OsuExecutable = osuExecutable;
            WineBinary = wineBinary;
            WineServerBinary = wineServerBinary;
            WinePrefix = winePrefix;
            WineInstallPath = wineInstallPath;
            XdgDataHome = xdgDataHome;
            InjectorExecutable = injectorExecutable;
            ExtraEnv = extraEnv;
        }

        public static WinelloConfig Discover(string? osuPathOverride)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string? xdgDataHome = Environment.GetEnvironmentVariable("XDG_DATA_HOME");
            if (string.IsNullOrWhiteSpace(xdgDataHome))
            {
                xdgDataHome = Path.Combine(home, ".local", "share");
            }

            string osuConfigDir = Path.Combine(xdgDataHome, "osuconfig");
            Dictionary<string, string> parsedEnv = ReadConfigFiles(Path.Combine(osuConfigDir, "configs"));

            string osuDirectory = ResolveOsuDirectory(osuPathOverride, osuConfigDir);
            string osuExecutable = Path.Combine(osuDirectory, "osu!.exe");
            if (!File.Exists(osuExecutable))
            {
                throw new FileNotFoundException($"osu!.exe not found at '{osuExecutable}'.");
            }

            bool useCachy = parsedEnv.TryGetValue("WINE_USE_CACHY", out string? cachyVal)
                && string.Equals(cachyVal, "true", StringComparison.OrdinalIgnoreCase);

            string defaultWine = useCachy
                ? Path.Combine(osuConfigDir, "yawl-winello-cachy")
                : Path.Combine(osuConfigDir, "yawl-winello");

            string defaultWineInstall = useCachy
                ? Path.Combine(osuConfigDir, "wine-osu-cachy")
                : Path.Combine(osuConfigDir, "wine-osu");

            string wineBinary = GetSetting(parsedEnv, "WINE", defaultWine);
            if (!File.Exists(wineBinary))
            {
                string fallbackWine = Path.Combine(defaultWineInstall, "bin", "wine");
                wineBinary = File.Exists(fallbackWine) ? fallbackWine : "wine";
            }

            string wineServerBinary = GetSetting(parsedEnv, "WINESERVER", wineBinary + "server");
            if (!File.Exists(wineServerBinary))
            {
                string fallbackServer = Path.Combine(defaultWineInstall, "bin", "wineserver");
                wineServerBinary = File.Exists(fallbackServer) ? fallbackServer : "wineserver";
            }

            string winePrefix = GetSetting(
                parsedEnv,
                "WINEPREFIX",
                Path.Combine(xdgDataHome, "wineprefixes", "osu-wineprefix"));

            string wineInstallPath = GetSetting(parsedEnv, "WINE_INSTALL_PATH", defaultWineInstall);
            string injectorExecutable = ResolveInjectorPath();

            return new WinelloConfig(
                osuDirectory,
                osuExecutable,
                wineBinary,
                wineServerBinary,
                winePrefix,
                wineInstallPath,
                xdgDataHome,
                injectorExecutable,
                parsedEnv);
        }

        private static string ResolveOsuDirectory(string? osuPathOverride, string osuConfigDir)
        {
            if (!string.IsNullOrWhiteSpace(osuPathOverride))
            {
                string full = Path.GetFullPath(osuPathOverride);
                return File.Exists(full) ? Path.GetDirectoryName(full)! : full;
            }

            string osuPathFile = Path.Combine(osuConfigDir, "osupath");
            if (!File.Exists(osuPathFile))
            {
                throw new FileNotFoundException($"osu-winello osupath file not found at '{osuPathFile}'.");
            }

            string path = File.ReadAllText(osuPathFile).Trim();
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            {
                throw new DirectoryNotFoundException($"osu! directory not found at '{path}'.");
            }

            return Path.GetFullPath(path);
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

        private static string GetSetting(Dictionary<string, string> env, string key, string fallback)
        {
            string? processVal = Environment.GetEnvironmentVariable(key);
            if (!string.IsNullOrWhiteSpace(processVal))
            {
                return processVal;
            }

            if (env.TryGetValue(key, out string? cfgVal) && !string.IsNullOrWhiteSpace(cfgVal))
            {
                return cfgVal;
            }

            return fallback;
        }

        private static Dictionary<string, string> ReadConfigFiles(string configsDir)
        {
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.Ordinal);
            if (!Directory.Exists(configsDir))
            {
                return result;
            }

            foreach (string file in Directory.GetFiles(configsDir, "*.cfg").OrderBy(f => f, StringComparer.Ordinal))
            {
                foreach (string rawLine in File.ReadAllLines(file))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#", StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (line.StartsWith("export ", StringComparison.Ordinal))
                    {
                        line = line.Substring(7).Trim();
                    }

                    int eq = line.IndexOf('=');
                    if (eq <= 0)
                    {
                        continue;
                    }

                    string key = line.Substring(0, eq).Trim();
                    string value = line.Substring(eq + 1).Trim();
                    if (value.Length >= 2 &&
                        ((value[0] == '"' && value[value.Length - 1] == '"') ||
                         (value[0] == '\'' && value[value.Length - 1] == '\'')))
                    {
                        value = value.Substring(1, value.Length - 2);
                    }

                    result[key] = value;
                }
            }

            return result;
        }
    }
}
