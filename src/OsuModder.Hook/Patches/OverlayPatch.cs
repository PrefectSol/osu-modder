using System;
using System.IO;
using System.Reflection;
using HarmonyLib;
using OsuModder.Hook.UI;
using OsuModder.Osu.Stubs;

namespace OsuModder.Hook.Patches
{
    internal static class OverlayPatch
    {
        private static OverlayMenu? _menu;
        private static string _logDirectory = string.Empty;
        private static bool _drawingOverlay;
        private static bool _loggedError;

        public static void Install(Harmony harmony, OverlayMenu menu, string logDirectory)
        {
            _menu = menu;
            _logDirectory = logDirectory;

            MethodInfo drawPrefix = typeof(OverlayPatch).GetMethod(
                nameof(SpriteManagerDrawPrefix),
                BindingFlags.Static | BindingFlags.NonPublic)!;

            harmony.Patch(GraphicsStub.SpriteManagerDraw, prefix: new HarmonyMethod(drawPrefix));

            MethodInfo clickPrefix = typeof(OverlayPatch).GetMethod(
                nameof(DrawableClickPrefix),
                BindingFlags.Static | BindingFlags.NonPublic)!;

            harmony.Patch(GraphicsStub.DrawableClick, prefix: new HarmonyMethod(clickPrefix));

            MethodInfo smClickPrefix = typeof(OverlayPatch).GetMethod(
                nameof(SpriteManagerClickPrefix),
                BindingFlags.Static | BindingFlags.NonPublic)!;

            harmony.Patch(GraphicsStub.SpriteManagerClickAll, prefix: new HarmonyMethod(smClickPrefix));
            harmony.Patch(GraphicsStub.SpriteManagerHandleClick, prefix: new HarmonyMethod(smClickPrefix));

            MethodInfo triggerPrefix = typeof(OverlayPatch).GetMethod(
                nameof(InputTriggerEventPrefix),
                BindingFlags.Static | BindingFlags.NonPublic)!;

            harmony.Patch(InputStub.InputTriggerEvent, prefix: new HarmonyMethod(triggerPrefix));
        }

        private static bool InputTriggerEventPrefix(object __0)
        {
            if (_menu == null || !_menu.IsPointerOverMenu())
            {
                return true;
            }

            int eventType = Convert.ToInt32(__0);
            if (eventType == 7)
            {
                _menu.HandleLeftClick();
                return false;
            }

            if (eventType == 0 || eventType == 1 || eventType == 8)
            {
                return false;
            }

            return true;
        }

        private static bool SpriteManagerClickPrefix()
        {
            return _menu == null || !_menu.IsPointerOverMenu();
        }

        private static bool DrawableClickPrefix(ref bool __result)
        {
            if (_menu != null && _menu.IsPointerOverMenu())
            {
                __result = false;
                return false;
            }

            return true;
        }

        private static void SpriteManagerDrawPrefix(object __instance)
        {
            if (_drawingOverlay || _menu == null)
            {
                return;
            }

            object? cursorManager = GameBaseStub.GetCursorSpriteManager();
            if (cursorManager == null || !ReferenceEquals(__instance, cursorManager))
            {
                return;
            }

            _drawingOverlay = true;
            try
            {
                _menu.TickAndDraw();
            }
            catch (Exception ex)
            {
                if (!_loggedError)
                {
                    _loggedError = true;
                    try
                    {
                        File.AppendAllText(
                            Path.Combine(_logDirectory, "osu-modder.log"),
                            $"[{DateTime.Now:HH:mm:ss}] OVERLAY ERROR: {ex}{Environment.NewLine}");
                    }
                    catch
                    {
                    }
                }
            }
            finally
            {
                _drawingOverlay = false;
            }
        }
    }
}
