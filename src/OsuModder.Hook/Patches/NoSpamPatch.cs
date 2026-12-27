using System;
using System.Collections;
using System.Reflection;
using HarmonyLib;
using OsuModder.Hook.Mods;
using OsuModder.Osu.Stubs;

namespace OsuModder.Hook.Patches
{
    internal static class NoSpamPatch
    {
        private static NoSpamMod? _mod;
        private static object? _activePlayer;
        private static object? _forcedMissTarget;
        private static bool _suppressRecursion;
        private static bool _handledClick;

        public static void Install(Harmony harmony, NoSpamMod mod)
        {
            _mod = mod;

            MethodInfo onClickPrefix = typeof(NoSpamPatch).GetMethod(
                nameof(OnClickPrefix),
                BindingFlags.Static | BindingFlags.NonPublic)!;
            MethodInfo onClickFinalizer = typeof(NoSpamPatch).GetMethod(
                nameof(OnClickFinalizer),
                BindingFlags.Static | BindingFlags.NonPublic)!;

            harmony.Patch(
                GameplayStub.PlayerOnClick,
                prefix: new HarmonyMethod(onClickPrefix),
                finalizer: new HarmonyMethod(onClickFinalizer));

            MethodInfo findPostfix = typeof(NoSpamPatch).GetMethod(
                nameof(FindHitObjectPostfix),
                BindingFlags.Static | BindingFlags.NonPublic)!;

            harmony.Patch(GameplayStub.FindHitObject4, postfix: new HarmonyMethod(findPostfix));

            MethodInfo hitPrefix = typeof(NoSpamPatch).GetMethod(
                nameof(HitObjectHitPrefix),
                BindingFlags.Static | BindingFlags.NonPublic)!;

            foreach (MethodInfo hitOverride in GameplayStub.HitObjectHitOverrides)
            {
                harmony.Patch(hitOverride, prefix: new HarmonyMethod(hitPrefix));
            }
        }

        private static void OnClickPrefix(object __instance, object? __0)
        {
            _handledClick = false;
            if (ReferenceEquals(__0, __instance))
            {
                _activePlayer = null;
                return;
            }

            _activePlayer = __instance;
        }

        private static void OnClickFinalizer()
        {
            _activePlayer = null;
            _handledClick = false;
        }

        private static void FindHitObjectPostfix(object __instance, object? __result)
        {
            if (_suppressRecursion || _handledClick || _activePlayer == null || __result != null)
            {
                return;
            }

            if (_mod == null || !_mod.Enabled || !GameplayStub.IsStandardMode())
            {
                return;
            }

            _handledClick = true;

            object? target = FindNearestVisibleNote(__instance, _activePlayer);
            if (target == null)
            {
                return;
            }

            object? sliderHead = GameplayStub.TryGetSliderStartCircle(target);
            if (sliderHead != null)
            {
                _suppressRecursion = true;
                try
                {
                    GameplayStub.ApplyForcedMissState(sliderHead);
                    GameplayStub.IncreaseScoreSliderStartMissOnPlayer(_activePlayer, target);
                }
                finally
                {
                    _suppressRecursion = false;
                }

                return;
            }

            _suppressRecursion = true;
            _forcedMissTarget = target;
            try
            {
                GameplayStub.TriggerHit(__instance, target);
            }
            finally
            {
                _forcedMissTarget = null;
                _suppressRecursion = false;
            }
        }

        private static bool HitObjectHitPrefix(object __instance, ref object __result)
        {
            if (_forcedMissTarget == null || !ReferenceEquals(__instance, _forcedMissTarget))
            {
                return true;
            }

            GameplayStub.ApplyForcedMissState(__instance);
            __result = GameplayStub.BoxMissScore();
            return false;
        }

        private static object? FindNearestVisibleNote(object hitObjectManager, object player)
        {
            IList? activeObjects = GameplayStub.GetActiveStreamObjects(hitObjectManager);
            if (activeObjects == null || activeObjects.Count == 0)
            {
                return null;
            }

            object? activeSlider = GameplayStub.GetActiveSlider(player);
            int audioTime = GameplayStub.GetAudioTime();
            int preEmpt = GameplayStub.GetPreEmpt(hitObjectManager);
            object? nearest = null;
            int earliestTime = int.MaxValue;

            for (int i = 0; i < activeObjects.Count; i++)
            {
                object? candidate = activeObjects[i];
                if (candidate == null)
                {
                    continue;
                }

                if (ReferenceEquals(candidate, activeSlider))
                {
                    continue;
                }

                if (GameplayStub.IsHit(candidate))
                {
                    continue;
                }

                int typeFlags = GameplayStub.GetHitObjectType(candidate);
                if ((typeFlags & OsuTypes.HitObjectSpinner) != 0)
                {
                    continue;
                }

                if ((typeFlags & (OsuTypes.HitObjectNormal | OsuTypes.HitObjectSlider)) == 0)
                {
                    continue;
                }

                int startTime = GameplayStub.GetStartTime(candidate);
                int endTime = GameplayStub.GetEndTime(candidate);
                if (audioTime < startTime - preEmpt || audioTime > endTime + 200)
                {
                    continue;
                }

                object? sliderHead = GameplayStub.TryGetSliderStartCircle(candidate);
                if (sliderHead != null)
                {
                    if (GameplayStub.IsHit(sliderHead) || !GameplayStub.IsVisible(sliderHead))
                    {
                        continue;
                    }
                }
                else if (!GameplayStub.IsVisible(candidate))
                {
                    continue;
                }

                if (startTime < earliestTime)
                {
                    earliestTime = startTime;
                    nearest = candidate;
                }
            }

            return nearest;
        }
    }
}
