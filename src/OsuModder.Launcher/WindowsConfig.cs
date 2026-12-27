using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;

namespace OsuModder.Launcher
{
    internal sealed class WindowsConfig
    {
        private static readonly HashSet<string> SkippedDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Windows",
            "$Recycle.Bin",
            "System Volume Information",
            "Recovery",
            "PerfLogs",
            "MSOCache",
            "Config.Msi",
            "ProgramData",
            "WinSxS",
            "node_modules",
            ".git",
            ".cache",
            "Temp",
            "Cache",
            "osulazer",
            "osu-lazer"
        };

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
            string injectorExecutable = PayloadResolver.ResolveInjectorPath();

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

                if (!IsOsuStableExecutable(candidate))
                {
                    throw new InvalidOperationException(
                        $"'{candidate}' is not osu!stable (osu!lazer is not supported).");
                }

                return Path.GetFullPath(candidate);
            }

            string? fromDefaults = TryFindInDefaultLocations();
            if (fromDefaults != null)
            {
                return Path.GetFullPath(fromDefaults);
            }

            string? fromRegistry = TryFindFromRegistry();
            if (fromRegistry != null)
            {
                return Path.GetFullPath(fromRegistry);
            }

            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string? fromAppFolders = TryScanRoots(GetPriorityScanRoots(), visited, maxDepth: 4);
            if (fromAppFolders != null)
            {
                return Path.GetFullPath(fromAppFolders);
            }

            Console.WriteLine("[osu-modder] scanning drives for osu!.exe...");
            string? fromDrives = TryScanRoots(GetSystemScanRoots(), visited, maxDepth: 6);
            if (fromDrives != null)
            {
                return Path.GetFullPath(fromDrives);
            }

            throw new FileNotFoundException("osu!.exe not found. Pass --osu <path> to specify its location.");
        }

        private static string? TryFindInDefaultLocations()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string roamingAppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

            string[] candidates =
            {
                string.IsNullOrWhiteSpace(localAppData) ? string.Empty : Path.Combine(localAppData, "osu!", "osu!.exe"),
                string.IsNullOrWhiteSpace(roamingAppData) ? string.Empty : Path.Combine(roamingAppData, "osu!", "osu!.exe"),
                string.IsNullOrWhiteSpace(programFilesX86) ? string.Empty : Path.Combine(programFilesX86, "osu!", "osu!.exe"),
                string.IsNullOrWhiteSpace(programFiles) ? string.Empty : Path.Combine(programFiles, "osu!", "osu!.exe"),
                Path.Combine(AppContext.BaseDirectory, "osu!.exe"),
                Path.Combine(Environment.CurrentDirectory, "osu!.exe")
            };

            foreach (string candidate in candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate) && IsOsuStableExecutable(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static IEnumerable<string?> GetPriorityScanRoots()
        {
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrWhiteSpace(userProfile))
            {
                yield return Path.Combine(userProfile, "AppData");
            }

            yield return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            yield return Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        }

        private static IEnumerable<string?> GetSystemScanRoots()
        {
            yield return AppContext.BaseDirectory;
            yield return Environment.CurrentDirectory;
            yield return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            DriveInfo[] drives;
            try
            {
                drives = DriveInfo.GetDrives();
            }
            catch
            {
                yield break;
            }

            foreach (DriveInfo drive in drives)
            {
                if (drive.DriveType == DriveType.Fixed && drive.IsReady)
                {
                    yield return drive.RootDirectory.FullName;
                }
            }
        }

        private static string? TryFindFromRegistry()
        {
            List<string> progIds = new List<string> { "osu!", "osu" };
            string? oszProgId = QueryRegistryValue(@"HKCR\.osz");
            if (!string.IsNullOrWhiteSpace(oszProgId) && !progIds.Contains(oszProgId))
            {
                progIds.Insert(0, oszProgId);
            }

            string[] roots =
            {
                "HKCR",
                @"HKCU\Software\Classes",
                @"HKLM\SOFTWARE\Classes"
            };

            foreach (string progId in progIds)
            {
                foreach (string root in roots)
                {
                    string? fromCommand = QueryRegistryForExecutable("query", $@"{root}\{progId}\shell\open\command", "/ve");
                    if (fromCommand != null)
                    {
                        return fromCommand;
                    }

                    string? fromIcon = QueryRegistryForExecutable("query", $@"{root}\{progId}\DefaultIcon", "/ve");
                    if (fromIcon != null)
                    {
                        return fromIcon;
                    }
                }
            }

            string[] uninstallRoots =
            {
                @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall",
                @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall",
                @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall"
            };

            foreach (string root in uninstallRoots)
            {
                string? found = QueryRegistryForExecutable("query", root, "/s", "/f", "osu!.exe", "/d");
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        private static string? TryScanRoots(IEnumerable<string?> roots, HashSet<string> visited, int maxDepth)
        {
            Queue<(string Path, int Depth)> queue = new Queue<(string, int)>();

            foreach (string? root in roots)
            {
                EnqueueRoot(queue, visited, root);
            }

            while (queue.Count > 0)
            {
                (string dir, int depth) = queue.Dequeue();

                string candidate = Path.Combine(dir, "osu!.exe");
                if (IsOsuStableExecutable(candidate))
                {
                    return candidate;
                }

                if (depth >= maxDepth)
                {
                    continue;
                }

                IEnumerable<string> subDirs;
                try
                {
                    subDirs = Directory.EnumerateDirectories(dir);
                }
                catch
                {
                    continue;
                }

                foreach (string subDir in subDirs)
                {
                    string name = Path.GetFileName(subDir);
                    if (string.IsNullOrEmpty(name) || SkippedDirectories.Contains(name))
                    {
                        continue;
                    }

                    try
                    {
                        if ((File.GetAttributes(subDir) & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }
                    }
                    catch
                    {
                        continue;
                    }

                    if (visited.Add(subDir))
                    {
                        queue.Enqueue((subDir, depth + 1));
                    }
                }
            }

            return null;
        }

        private static void EnqueueRoot(Queue<(string Path, int Depth)> queue, HashSet<string> visited, string? path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path))
            {
                return;
            }

            string full = Path.GetFullPath(path);
            if (visited.Add(full))
            {
                queue.Enqueue((full, 0));
            }
        }

        private static string? QueryRegistryValue(string key)
        {
            string? output = RunRegQuery("query", key, "/ve");
            if (output == null)
            {
                return null;
            }

            string[] lines = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                int regIdx = line.IndexOf("REG_", StringComparison.OrdinalIgnoreCase);
                if (regIdx < 0)
                {
                    continue;
                }

                int spaceIdx = line.IndexOf(' ', regIdx);
                if (spaceIdx < 0)
                {
                    continue;
                }

                string val = line.Substring(spaceIdx).Trim();
                if (val.Length > 0)
                {
                    return val;
                }
            }

            return null;
        }

        private static string? QueryRegistryForExecutable(params string[] args)
        {
            string? output = RunRegQuery(args);
            return output == null ? null : ExtractExecutablePath(output);
        }

        private static string? RunRegQuery(params string[] args)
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

                foreach (string arg in args)
                {
                    psi.ArgumentList.Add(arg);
                }

                using Process? p = Process.Start(psi);
                if (p == null)
                {
                    return null;
                }

                string output = p.StandardOutput.ReadToEnd();
                p.WaitForExit(5000);
                return p.ExitCode == 0 ? output : null;
            }
            catch
            {
                return null;
            }
        }

        private static string? ExtractExecutablePath(string registryOutput)
        {
            string[] lines = registryOutput.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string line in lines)
            {
                int idx = line.IndexOf("osu!.exe", StringComparison.OrdinalIgnoreCase);
                if (idx < 0)
                {
                    continue;
                }

                int end = idx + "osu!.exe".Length;
                int quoteStart = line.LastIndexOf('"', idx);
                string? candidate = null;

                if (quoteStart >= 0)
                {
                    candidate = line.Substring(quoteStart + 1, end - quoteStart - 1).Trim();
                }
                else
                {
                    int regIdx = line.IndexOf("REG_", StringComparison.OrdinalIgnoreCase);
                    if (regIdx >= 0)
                    {
                        int spaceIdx = line.IndexOf(' ', regIdx);
                        if (spaceIdx >= 0 && spaceIdx < idx)
                        {
                            candidate = line.Substring(spaceIdx, end - spaceIdx).Trim().Trim('"');
                        }
                    }
                }

                if (!string.IsNullOrWhiteSpace(candidate) && IsOsuStableExecutable(candidate))
                {
                    return candidate;
                }
            }

            return null;
        }

        private static bool IsOsuStableExecutable(string path)
        {
            if (!File.Exists(path))
            {
                return false;
            }

            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                if (File.Exists(Path.Combine(dir, "osu.Game.dll")) ||
                    File.Exists(Path.Combine(dir, "osu.Framework.dll")))
                {
                    return false;
                }
            }

            return IsPe32X86(path);
        }

        private static bool IsPe32X86(string path)
        {
            try
            {
                using FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (stream.Length < 64)
                {
                    return false;
                }

                using BinaryReader reader = new BinaryReader(stream);
                if (reader.ReadUInt16() != 0x5A4D)
                {
                    return false;
                }

                stream.Seek(0x3C, SeekOrigin.Begin);
                int peOffset = reader.ReadInt32();
                if (peOffset < 0 || peOffset + 26 > stream.Length)
                {
                    return false;
                }

                stream.Seek(peOffset, SeekOrigin.Begin);
                if (reader.ReadUInt32() != 0x00004550)
                {
                    return false;
                }

                ushort machine = reader.ReadUInt16();
                stream.Seek(peOffset + 24, SeekOrigin.Begin);
                ushort optionalMagic = reader.ReadUInt16();

                return machine == 0x014C && optionalMagic == 0x010B;
            }
            catch
            {
                return false;
            }
        }
    }
}
