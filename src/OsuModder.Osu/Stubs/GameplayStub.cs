using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using OsuModder.Osu.IL;

namespace OsuModder.Osu.Stubs
{
    public static class GameplayStub
    {
        private const BindingFlags AllInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Lazy<MethodInfo> PlayerOnClickLazy = new Lazy<MethodInfo>(() =>
            OpCodeMatcher.FindMethod(new[]
            {
                OpCodes.Ldloc_1,
                OpCodes.Ldfld,
                OpCodes.Ldloc_1,
                OpCodes.Ldfld,
                OpCodes.Ldc_I4_1,
                OpCodes.Ldc_R4,
                OpCodes.Callvirt,
                OpCodes.Stloc_0,
                OpCodes.Br_S,
                OpCodes.Ldarg_0,
                OpCodes.Ldfld,
                OpCodes.Ldloc_1,
                OpCodes.Ldfld,
                OpCodes.Ldloc_1,
                OpCodes.Ldfld,
                OpCodes.Ldc_I4_1,
                OpCodes.Callvirt,
                OpCodes.Stloc_0
            }));

        private static readonly Lazy<MethodInfo> FindHitObject4Lazy = new Lazy<MethodInfo>(() =>
            PatchProcessor.ReadMethodBody(PlayerOnClick)
                .Where(i =>
                    i.Key == OpCodes.Callvirt &&
                    i.Value is MethodInfo m &&
                    m.GetParameters().Length == 4 &&
                    m.GetParameters()[0].ParameterType == typeof(float) &&
                    m.GetParameters()[1].ParameterType == typeof(float) &&
                    m.GetParameters()[2].ParameterType == typeof(bool) &&
                    m.GetParameters()[3].ParameterType == typeof(float))
                .Select(i => (MethodInfo)i.Value)
                .First());

        private static readonly Lazy<FieldInfo> HitObjectManagerFieldOnPlayerLazy = new Lazy<FieldInfo>(() =>
            PatchProcessor.ReadMethodBody(PlayerOnClick)
                .Where(i => i.Key == OpCodes.Ldfld && i.Value is FieldInfo f && f.FieldType == HitObjectManagerClass)
                .Select(i => (FieldInfo)i.Value)
                .First());

        private static readonly Lazy<FieldInfo> ActiveSliderFieldOnPlayerLazy = new Lazy<FieldInfo>(() =>
            PatchProcessor.ReadMethodBody(PlayerOnClick)
                .Where(i =>
                    i.Key == OpCodes.Stfld &&
                    i.Value is FieldInfo f &&
                    f.DeclaringType == PlayerClass &&
                    f.FieldType == HitObjectClass)
                .Select(i => (FieldInfo)i.Value)
                .First());

        private static readonly Lazy<MethodInfo> HitObjectManagerHitLazy = new Lazy<MethodInfo>(() =>
            PatchProcessor.ReadMethodBody(PlayerOnClick)
                .Where(i =>
                    i.Key == OpCodes.Callvirt &&
                    i.Value is MethodInfo m &&
                    m.DeclaringType == HitObjectManagerClass &&
                    m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType == HitObjectClass)
                .Select(i => (MethodInfo)i.Value)
                .First());

        private static readonly Lazy<(FieldInfo RulesetField, MethodInfo CheckHitMethod, MethodInfo IncreaseScoreMethod)> RulesetLazy =
            new Lazy<(FieldInfo, MethodInfo, MethodInfo)>(() =>
            {
                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(PlayerOnClick).ToList();
                MethodInfo increaseScore = body
                    .Where(i =>
                        i.Key == OpCodes.Callvirt &&
                        i.Value is MethodInfo m &&
                        m.ReturnType == typeof(void) &&
                        m.GetParameters().Length == 2 &&
                        m.GetParameters()[0].ParameterType == IncreaseScoreType &&
                        m.GetParameters()[1].ParameterType == HitObjectClass)
                    .Select(i => (MethodInfo)i.Value)
                    .First();

                Type rulesetType = increaseScore.DeclaringType!;

                FieldInfo rulesetField = body
                    .Where(i =>
                        i.Key == OpCodes.Ldfld &&
                        i.Value is FieldInfo f &&
                        f.DeclaringType == PlayerClass &&
                        f.FieldType == rulesetType)
                    .Select(i => (FieldInfo)i.Value)
                    .First();

                MethodInfo checkHit = body
                    .Where(i =>
                        i.Key == OpCodes.Callvirt &&
                        i.Value is MethodInfo m &&
                        m.DeclaringType == rulesetType &&
                        m.GetParameters().Length == 1 &&
                        m.GetParameters()[0].ParameterType == HitObjectClass &&
                        m.ReturnType.IsEnum)
                    .Select(i => (MethodInfo)i.Value)
                    .First();

                return (rulesetField, checkHit, increaseScore);
            });

        private static readonly Lazy<FieldInfo> ActiveStreamObjectsFieldLazy = new Lazy<FieldInfo>(() =>
        {
            Type listType = typeof(List<>).MakeGenericType(HitObjectClass);
            return PatchProcessor.ReadMethodBody(FindHitObject4)
                .Where(i => i.Key == OpCodes.Ldfld && i.Value is FieldInfo f && f.FieldType == listType)
                .Select(i => (FieldInfo)i.Value)
                .First();
        });

        private static readonly Lazy<FieldInfo> HitObjectIsHitFieldLazy = new Lazy<FieldInfo>(() =>
            PatchProcessor.ReadMethodBody(HitObjectManagerHit)
                .Where(i =>
                    i.Key == OpCodes.Ldfld &&
                    i.Value is FieldInfo f &&
                    f.DeclaringType == HitObjectClass &&
                    f.FieldType == typeof(bool))
                .Select(i => (FieldInfo)i.Value)
                .First());

        private static readonly Lazy<MethodInfo> HitObjectVirtualHitLazy = new Lazy<MethodInfo>(() =>
            PatchProcessor.ReadMethodBody(HitObjectManagerHit)
                .Where(i =>
                    i.Key == OpCodes.Callvirt &&
                    i.Value is MethodInfo m &&
                    m.DeclaringType == HitObjectClass &&
                    m.GetParameters().Length == 0 &&
                    m.ReturnType == IncreaseScoreType)
                .Select(i => (MethodInfo)i.Value)
                .First());

        private static readonly Lazy<MethodInfo> HitObjectIsVisibleLazy = new Lazy<MethodInfo>(() =>
            PatchProcessor.ReadMethodBody(RulesetLazy.Value.CheckHitMethod)
                .Where(i =>
                    i.Key == OpCodes.Callvirt &&
                    i.Value is MethodInfo m &&
                    m.DeclaringType == HitObjectClass &&
                    m.GetParameters().Length == 0 &&
                    m.ReturnType == typeof(bool))
                .Select(i => (MethodInfo)i.Value)
                .First());

        private static readonly Lazy<(FieldInfo StartTime, FieldInfo EndTime)> HitObjectTimeFieldsLazy =
            new Lazy<(FieldInfo, FieldInfo)>(() =>
            {
                MethodInfo compareTo = HitObjectClass.GetMethod("CompareTo", AllInstance, null, new[] { HitObjectClass }, null)
                    ?? throw new InvalidOperationException("HitObject.CompareTo(HitObject) not found.");

                FieldInfo[] fields = PatchProcessor.ReadMethodBody(compareTo)
                    .Where(i => i.Key == OpCodes.Ldflda && i.Value is FieldInfo f && f.FieldType == typeof(int))
                    .Select(i => (FieldInfo)i.Value)
                    .ToArray();

                return (fields[fields.Length - 1], fields[0]);
            });

        private static readonly Lazy<FieldInfo> HitObjectTypeFieldLazy = new Lazy<FieldInfo>(() =>
        {
            Type baseType = HitObjectClass.BaseType
                ?? throw new InvalidOperationException("HitObject base type not found.");

            return baseType.GetFields(AllInstance | BindingFlags.DeclaredOnly)
                .Single(f =>
                    f.FieldType.IsEnum &&
                    Enum.GetNames(f.FieldType).Contains("Normal") &&
                    Enum.GetNames(f.FieldType).Contains("Slider") &&
                    Enum.GetNames(f.FieldType).Contains("Spinner"));
        });

        private static readonly Lazy<FieldInfo> HitObjectHitValueFieldLazy = new Lazy<FieldInfo>(() =>
            HitObjectClass.GetFields(AllInstance | BindingFlags.DeclaredOnly)
                .Single(f => f.FieldType == IncreaseScoreType));

        private static readonly Lazy<(Type SliderType, FieldInfo StartCircleField)> SliderStartCircleLazy =
            new Lazy<(Type, FieldInfo)>(() =>
            {
                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(PlayerOnClick).ToList();
                Type sliderType = body
                    .Where(i => i.Key == OpCodes.Isinst && i.Value is Type t && HitObjectClass.IsAssignableFrom(t))
                    .Select(i => (Type)i.Value)
                    .First();

                FieldInfo startCircle = sliderType
                    .GetFields(AllInstance | BindingFlags.DeclaredOnly)
                    .First(f => HitObjectClass.IsAssignableFrom(f.FieldType));

                return (sliderType, startCircle);
            });

        private static readonly Lazy<MethodInfo[]> HitObjectHitOverridesLazy = new Lazy<MethodInfo[]>(() =>
        {
            MethodInfo baseMethod = HitObjectVirtualHitLazy.Value;
            Type sliderStartCircleType = SliderStartCircleLazy.Value.StartCircleField.FieldType;
            List<MethodInfo> overrides = new List<MethodInfo>();

            Type? current = sliderStartCircleType;
            while (current != null && current != HitObjectClass)
            {
                foreach (MethodInfo method in current.GetMethods(AllInstance | BindingFlags.DeclaredOnly))
                {
                    if (method.ReturnType == IncreaseScoreType &&
                        method.GetParameters().Length == 0 &&
                        method.GetBaseDefinition() == baseMethod)
                    {
                        overrides.Add(method);
                        break;
                    }
                }

                if (overrides.Count > 0)
                {
                    break;
                }

                current = current.BaseType;
            }

            foreach (Type type in OsuAssembly.Types)
            {
                if (type.IsAbstract || !sliderStartCircleType.IsAssignableFrom(type))
                {
                    continue;
                }

                foreach (MethodInfo method in type.GetMethods(AllInstance | BindingFlags.DeclaredOnly))
                {
                    if (method.ReturnType == IncreaseScoreType &&
                        method.GetParameters().Length == 0 &&
                        method.GetBaseDefinition() == baseMethod &&
                        !overrides.Contains(method))
                    {
                        overrides.Add(method);
                    }
                }
            }

            if (overrides.Count == 0)
            {
                throw new InvalidOperationException("HitCircle.Hit() override not found.");
            }

            return overrides.ToArray();
        });

        private static readonly Lazy<MethodInfo> HitObjectFadeOutLazy = new Lazy<MethodInfo>(() =>
        {
            foreach (MethodInfo method in HitObjectHitOverrides)
            {
                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(method).ToList();
                bool hasMissConst = body.Any(i =>
                    i.Key == OpCodes.Ldc_I4 &&
                    i.Value is int v &&
                    v == OsuTypes.IncreaseScoreMiss);

                if (!hasMissConst)
                {
                    continue;
                }

                MethodInfo? fadeOut = body
                    .Where(i =>
                        i.Key == OpCodes.Callvirt &&
                        i.Value is MethodInfo m &&
                        m.DeclaringType == HitObjectClass &&
                        m.ReturnType == typeof(void) &&
                        m.GetParameters().Length == 1 &&
                        m.GetParameters()[0].ParameterType == typeof(bool))
                    .Select(i => (MethodInfo)i.Value)
                    .FirstOrDefault();

                if (fadeOut != null)
                {
                    return fadeOut;
                }
            }

            throw new InvalidOperationException("HitObject.FadeOut(bool) method not found.");
        });

        private static readonly Lazy<FieldInfo> PreEmptFieldLazy = new Lazy<FieldInfo>(() =>
        {
            foreach (MethodInfo method in HitObjectManagerClass.GetMethods(AllInstance | BindingFlags.DeclaredOnly))
            {
                byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
                if (il == null || il.Length < 40)
                {
                    continue;
                }

                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(method).ToList();
                for (int i = 0; i < body.Count - 5; i++)
                {
                    if (body[i].Key == OpCodes.Ldc_R8 && body[i].Value is double d1 && d1 == 1800.0 &&
                        body[i + 1].Key == OpCodes.Ldc_R8 && body[i + 1].Value is double d2 && d2 == 1200.0 &&
                        body[i + 2].Key == OpCodes.Ldc_R8 && body[i + 2].Value is double d3 && d3 == 450.0 &&
                        body[i + 5].Key == OpCodes.Stfld && body[i + 5].Value is FieldInfo field &&
                        field.FieldType == typeof(int))
                    {
                        return field;
                    }
                }
            }

            throw new InvalidOperationException("HitObjectManager.PreEmpt field not found.");
        });

        private static readonly Lazy<FieldInfo> AudioTimeFieldLazy = new Lazy<FieldInfo>(() =>
        {
            FieldInfo preEmptField = PreEmptFieldLazy.Value;
            foreach (MethodInfo method in HitObjectManagerClass.GetMethods(AllInstance | BindingFlags.DeclaredOnly))
            {
                byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
                if (il == null || il.Length < 30)
                {
                    continue;
                }

                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(method).ToList();
                for (int i = 0; i < body.Count - 6; i++)
                {
                    if (body[i].Key == OpCodes.Ldfld && Equals(body[i].Value, preEmptField))
                    {
                        int limit = Math.Min(body.Count, i + 10);
                        for (int j = i + 1; j < limit; j++)
                        {
                            if (body[j].Key == OpCodes.Ldsfld &&
                                body[j].Value is FieldInfo timeField &&
                                timeField.FieldType == typeof(int))
                            {
                                return timeField;
                            }
                        }
                    }
                }
            }

            throw new InvalidOperationException("AudioEngine.Time field not found.");
        });

        private static readonly Lazy<MethodInfo> PlayModeGetterLazy = new Lazy<MethodInfo>(() =>
            PatchProcessor.ReadMethodBody(PlayerOnClick)
                .Where(i =>
                    i.Key == OpCodes.Call &&
                    i.Value is MethodInfo m &&
                    m.IsStatic &&
                    m.DeclaringType == PlayerClass &&
                    m.GetParameters().Length == 0 &&
                    m.ReturnType.IsEnum &&
                    m.ReturnType.Name == "PlayModes")
                .Select(i => (MethodInfo)i.Value)
                .First());

        public static Type PlayerClass => PlayerOnClick.DeclaringType!;
        public static MethodInfo PlayerOnClick => PlayerOnClickLazy.Value;
        public static MethodInfo FindHitObject4 => FindHitObject4Lazy.Value;
        public static Type HitObjectManagerClass => FindHitObject4.DeclaringType!;
        public static Type HitObjectClass => FindHitObject4.ReturnType;
        public static MethodInfo HitObjectManagerHit => HitObjectManagerHitLazy.Value;
        public static Type IncreaseScoreType => HitObjectManagerHit.ReturnType;
        public static MethodInfo[] HitObjectHitOverrides => HitObjectHitOverridesLazy.Value;

        public static object? GetHitObjectManager(object player)
        {
            return HitObjectManagerFieldOnPlayerLazy.Value.GetValue(player);
        }

        public static object? GetActiveSlider(object player)
        {
            return ActiveSliderFieldOnPlayerLazy.Value.GetValue(player);
        }

        public static IList? GetActiveStreamObjects(object hitObjectManager)
        {
            return ActiveStreamObjectsFieldLazy.Value.GetValue(hitObjectManager) as IList;
        }

        public static bool IsHit(object hitObject)
        {
            return (bool)HitObjectIsHitFieldLazy.Value.GetValue(hitObject)!;
        }

        public static void SetIsHit(object hitObject, bool value)
        {
            HitObjectIsHitFieldLazy.Value.SetValue(hitObject, value);
        }

        public static bool IsVisible(object hitObject)
        {
            return (bool)HitObjectIsVisibleLazy.Value.Invoke(hitObject, Array.Empty<object>())!;
        }

        public static int GetStartTime(object hitObject)
        {
            return (int)HitObjectTimeFieldsLazy.Value.StartTime.GetValue(hitObject)!;
        }

        public static int GetEndTime(object hitObject)
        {
            return (int)HitObjectTimeFieldsLazy.Value.EndTime.GetValue(hitObject)!;
        }

        public static int GetHitObjectType(object hitObject)
        {
            return Convert.ToInt32(HitObjectTypeFieldLazy.Value.GetValue(hitObject)!);
        }

        public static object? TryGetSliderStartCircle(object hitObject)
        {
            if (SliderStartCircleLazy.Value.SliderType.IsInstanceOfType(hitObject))
            {
                return SliderStartCircleLazy.Value.StartCircleField.GetValue(hitObject);
            }

            return null;
        }

        public static object BoxMissScore()
        {
            return Enum.ToObject(IncreaseScoreType, OsuTypes.IncreaseScoreMiss);
        }

        public static object BoxMissHpOnlyScore()
        {
            return Enum.ToObject(IncreaseScoreType, OsuTypes.IncreaseScoreMissHpOnly);
        }

        public static void ApplyForcedMissState(object hitObject)
        {
            SetIsHit(hitObject, true);
            HitObjectHitValueFieldLazy.Value.SetValue(hitObject, BoxMissScore());
            HitObjectFadeOutLazy.Value.Invoke(hitObject, new object[] { false });
        }

        public static void IncreaseScoreSliderStartMissOnPlayer(object player, object slider)
        {
            object? ruleset = RulesetLazy.Value.RulesetField.GetValue(player);
            if (ruleset == null)
            {
                return;
            }

            RulesetLazy.Value.IncreaseScoreMethod.Invoke(ruleset, new[] { BoxMissHpOnlyScore(), slider });
        }

        public static int GetPreEmpt(object hitObjectManager)
        {
            return (int)PreEmptFieldLazy.Value.GetValue(hitObjectManager)!;
        }

        public static int GetAudioTime()
        {
            return (int)AudioTimeFieldLazy.Value.GetValue(null)!;
        }

        public static bool IsStandardMode()
        {
            object? mode = PlayModeGetterLazy.Value.Invoke(null, Array.Empty<object>());
            return mode != null && Convert.ToInt32(mode) == 0;
        }

        public static void TriggerHit(object hitObjectManager, object hitObject)
        {
            HitObjectManagerHit.Invoke(hitObjectManager, new[] { hitObject });
        }
    }
}
