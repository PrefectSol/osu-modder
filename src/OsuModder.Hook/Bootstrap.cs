using System;
using System.IO;
using HarmonyLib;
using OsuModder.Hook.Mods;
using OsuModder.Hook.Patches;
using OsuModder.Hook.UI;
using OsuModder.Osu.Stubs;

namespace OsuModder.Hook
{
    internal static class Bootstrap
    {
        private static Harmony? _harmony;
        private static ModRegistry? _registry;
        private static OverlayMenu? _menu;

        public static void Start(string baseDirectory)
        {
            Log(baseDirectory, "Initializing osu! modder hook...");

            _registry = new ModRegistry();
            _registry.Register(new NetBarrierMod());
            NoSpamMod noSpam = new NoSpamMod();
            _registry.Register(noSpam);

            _menu = new OverlayMenu(_registry);
            _harmony = new Harmony("osumodder.hook");

            NoSpamPatch.Install(_harmony, noSpam);
            OverlayPatch.Install(_harmony, _menu, baseDirectory);

            Log(baseDirectory, "osu! modder patches installed successfully.");

            try
            {
                GraphicsStub.ShowNotification("osu! modder active", 235, 108, 168, 4000);
            }
            catch (Exception ex)
            {
                Log(baseDirectory, $"Notification failed: {ex.Message}");
            }
        }

        private static void Log(string baseDirectory, string message)
        {
            try
            {
                string logPath = Path.Combine(baseDirectory, "osu-modder.log");
                File.AppendAllText(logPath, $"[{DateTime.Now:HH:mm:ss}] {message}{Environment.NewLine}");
            }
            catch
            {
            }
        }
    }
}
