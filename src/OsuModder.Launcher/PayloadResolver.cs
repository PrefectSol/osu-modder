using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;

namespace OsuModder.Launcher
{
    internal static class PayloadResolver
    {
        private const string PayloadResourceName = "OsuModder.Payload.zip";
        private const string InjectorFileName = "OsuModder.Injector.exe";

        public static string ResolveInjectorPath()
        {
            string? diskPath = TryFindAdjacentInjector();
            if (diskPath != null)
            {
                return diskPath;
            }

            string? extractedPath = TryExtractEmbeddedPayload();
            if (extractedPath != null)
            {
                return extractedPath;
            }

            throw new FileNotFoundException($"{InjectorFileName} not found near '{AppContext.BaseDirectory}'.");
        }

        private static string? TryFindAdjacentInjector()
        {
            string[] roots =
            {
                NormalizeDirectory(Path.GetDirectoryName(Environment.ProcessPath)),
                NormalizeDirectory(AppContext.BaseDirectory),
                NormalizeDirectory(Environment.CurrentDirectory)
            };

            foreach (string root in roots)
            {
                if (string.IsNullOrEmpty(root))
                {
                    continue;
                }

                string payloadCandidate = Path.Combine(root, "payload", InjectorFileName);
                if (File.Exists(payloadCandidate))
                {
                    return Path.GetFullPath(payloadCandidate);
                }

                string siblingCandidate = Path.Combine(root, InjectorFileName);
                if (File.Exists(siblingCandidate))
                {
                    return Path.GetFullPath(siblingCandidate);
                }
            }

            return null;
        }

        private static string? TryExtractEmbeddedPayload()
        {
            Assembly assembly = typeof(PayloadResolver).Assembly;
            using Stream? resource = assembly.GetManifestResourceStream(PayloadResourceName);
            if (resource == null)
            {
                return null;
            }

            byte[] zipBytes;
            using (MemoryStream ms = new MemoryStream())
            {
                resource.CopyTo(ms);
                zipBytes = ms.ToArray();
            }

            string hash = ComputeShortHash(zipBytes);
            string cacheRoot = GetCacheRoot();
            string targetDir = Path.Combine(cacheRoot, "payload", hash);
            string injectorPath = Path.Combine(targetDir, InjectorFileName);
            string markerPath = Path.Combine(targetDir, ".ready");

            if (File.Exists(markerPath) && File.Exists(injectorPath))
            {
                return Path.GetFullPath(injectorPath);
            }

            string tempDir = targetDir + ".tmp." + Environment.ProcessId;
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }

            Directory.CreateDirectory(tempDir);
            using (MemoryStream ms = new MemoryStream(zipBytes))
            using (ZipArchive archive = new ZipArchive(ms, ZipArchiveMode.Read))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        continue;
                    }

                    string destPath = Path.Combine(tempDir, entry.FullName);
                    string? destDir = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrEmpty(destDir))
                    {
                        Directory.CreateDirectory(destDir);
                    }

                    entry.ExtractToFile(destPath, overwrite: true);
                }
            }

            File.WriteAllText(markerPath.Replace(targetDir, tempDir), hash);

            try
            {
                if (Directory.Exists(targetDir))
                {
                    Directory.Delete(targetDir, recursive: true);
                }

                Directory.Move(tempDir, targetDir);
            }
            catch
            {
                if (File.Exists(injectorPath))
                {
                    try
                    {
                        Directory.Delete(tempDir, recursive: true);
                    }
                    catch
                    {
                    }

                    return Path.GetFullPath(injectorPath);
                }

                throw;
            }

            return File.Exists(injectorPath) ? Path.GetFullPath(injectorPath) : null;
        }

        private static string GetCacheRoot()
        {
            if (OperatingSystem.IsWindows())
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (!string.IsNullOrWhiteSpace(localAppData))
                {
                    return Path.Combine(localAppData, "osu-modder");
                }
            }
            else
            {
                string? xdgCache = Environment.GetEnvironmentVariable("XDG_CACHE_HOME");
                if (!string.IsNullOrWhiteSpace(xdgCache))
                {
                    return Path.Combine(xdgCache, "osu-modder");
                }

                string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrWhiteSpace(home))
                {
                    return Path.Combine(home, ".cache", "osu-modder");
                }
            }

            return Path.Combine(Path.GetTempPath(), "osu-modder");
        }

        private static string ComputeShortHash(byte[] data)
        {
            byte[] digest = SHA256.HashData(data);
            return Convert.ToHexString(digest).Substring(0, 16).ToLowerInvariant();
        }

        private static string NormalizeDirectory(string? path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            string trimmed = path.Trim();
            if (trimmed.Length == 2 && trimmed[1] == ':')
            {
                return trimmed + Path.DirectorySeparatorChar;
            }

            return trimmed;
        }
    }
}
