using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using OsuModder.Osu.IL;

namespace OsuModder.Osu.Stubs
{
    public static class GameBaseStub
    {
        private const BindingFlags AllStatic =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private const BindingFlags AllInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Lazy<MethodInfo> GetModeCanReloadLazy = new Lazy<MethodInfo>(() =>
            OpCodeMatcher.FindMethod(new[]
            {
                OpCodes.Ldc_I4_7,
                OpCodes.Bgt_S,
                OpCodes.Ldloc_0,
                OpCodes.Ldc_I4_2,
                OpCodes.Beq_S,
                OpCodes.Ldloc_0,
                OpCodes.Ldc_I4_7,
                OpCodes.Beq_S,
                OpCodes.Br_S
            }));

        private static readonly Lazy<FieldInfo> WhitePixelFieldLazy = new Lazy<FieldInfo>(() =>
            Class.GetFields(AllStatic)
                .Single(f => f.FieldType == GraphicsStub.TextureClass));

        private static readonly Lazy<FieldInfo> ModeFieldLazy = new Lazy<FieldInfo>(() =>
            PatchProcessor.ReadMethodBody(GetModeCanReloadLazy.Value)
                .Where(i => i.Key == OpCodes.Ldsfld && i.Value is FieldInfo f && f.DeclaringType == Class && f.FieldType.IsEnum)
                .Select(i => (FieldInfo)i.Value)
                .First());

        private static readonly Lazy<FieldInfo> OptionsFieldLazy = new Lazy<FieldInfo>(() =>
        {
            foreach (MethodInfo method in Class.GetMethods(AllInstance | AllStatic | BindingFlags.DeclaredOnly))
            {
                if (method.ReturnType != typeof(void) || method.GetParameters().Length != 0)
                {
                    continue;
                }

                byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
                if (il == null || il.Length < 100)
                {
                    continue;
                }

                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(method).ToList();
                int smCount = body.Count(i =>
                    i.Key == OpCodes.Ldsfld &&
                    i.Value is FieldInfo f &&
                    f.DeclaringType == Class &&
                    f.FieldType == GraphicsStub.SpriteManagerClass);

                if (smCount < 6)
                {
                    continue;
                }

                for (int i = 0; i < body.Count - 2; i++)
                {
                    if (body[i].Key == OpCodes.Ldsfld &&
                        body[i].Value is FieldInfo smField &&
                        smField.FieldType == GraphicsStub.SpriteManagerClass &&
                        body[i + 1].Key == OpCodes.Callvirt &&
                        body[i + 1].Value is MethodInfo smDraw &&
                        smDraw == GraphicsStub.SpriteManagerDraw)
                    {
                        for (int j = i + 2; j < Math.Min(body.Count - 1, i + 6); j++)
                        {
                            if (body[j].Key == OpCodes.Ldsfld &&
                                body[j].Value is FieldInfo optField &&
                                optField.DeclaringType == Class &&
                                optField.FieldType != GraphicsStub.SpriteManagerClass &&
                                optField.FieldType.GetFields(AllInstance | BindingFlags.DeclaredOnly).Count(ff => ff.FieldType == typeof(bool)) >= 5)
                            {
                                return optField;
                            }
                        }
                    }
                }
            }

            throw new InvalidOperationException("GameBase.Options field not found.");
        });

        private static readonly Lazy<FieldInfo> OptionsExpandedFieldLazy = new Lazy<FieldInfo>(() =>
        {
            Type optionsType = OptionsFieldLazy.Value.FieldType;
            FieldInfo? initializedField = null;

            foreach (MethodInfo method in optionsType.GetMethods(AllInstance | BindingFlags.DeclaredOnly))
            {
                if (method.ReturnType != typeof(void) || method.GetParameters().Length != 0)
                {
                    continue;
                }

                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(method).ToList();
                if (body.Count >= 10 &&
                    body[0].Key == OpCodes.Ldarg_0 &&
                    body[1].Key == OpCodes.Ldfld &&
                    body[1].Value is FieldInfo flagField &&
                    flagField.FieldType == typeof(bool) &&
                    body[2].Key == OpCodes.Brtrue_S &&
                    body[3].Key == OpCodes.Ret &&
                    body.Any(i => i.Key == OpCodes.Callvirt && i.Value is MethodInfo m && m == GraphicsStub.SpriteManagerDraw))
                {
                    initializedField = flagField;
                    break;
                }
            }

            if (initializedField == null)
            {
                throw new InvalidOperationException("Options.Initialized field not found.");
            }

            foreach (MethodInfo method in optionsType.GetMethods(AllInstance | BindingFlags.DeclaredOnly))
            {
                ParameterInfo[] parameters = method.GetParameters();
                if (method.ReturnType != typeof(void) || parameters.Length != 1 || parameters[0].ParameterType != typeof(bool))
                {
                    continue;
                }

                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(method).ToList();
                if (body.Count >= 12 &&
                    body[0].Key == OpCodes.Ldarg_0 &&
                    body[1].Key == OpCodes.Ldfld &&
                    body[1].Value is FieldInfo expandedField &&
                    expandedField.FieldType == typeof(bool) &&
                    body[2].Key == OpCodes.Ldarg_1 &&
                    body[3].Key == OpCodes.Bne_Un_S &&
                    body[4].Key == OpCodes.Ret &&
                    body[5].Key == OpCodes.Ldarg_0 &&
                    body[6].Key == OpCodes.Ldfld &&
                    Equals(body[6].Value, initializedField))
                {
                    return expandedField;
                }
            }

            throw new InvalidOperationException("Options.Expanded field not found.");
        });

        private static readonly Lazy<FieldInfo> CursorSpriteManagerFieldLazy = new Lazy<FieldInfo>(() =>
        {
            foreach (MethodInfo method in Class.GetMethods(AllInstance | AllStatic | BindingFlags.DeclaredOnly))
            {
                if (method.ReturnType != typeof(void) || method.GetParameters().Length != 0)
                {
                    continue;
                }

                byte[]? il = method.GetMethodBody()?.GetILAsByteArray();
                if (il == null || il.Length < 100)
                {
                    continue;
                }

                List<FieldInfo> smLoads = PatchProcessor.ReadMethodBody(method)
                    .Where(i =>
                        i.Key == OpCodes.Ldsfld &&
                        i.Value is FieldInfo f &&
                        f.DeclaringType == Class &&
                        f.FieldType == GraphicsStub.SpriteManagerClass)
                    .Select(i => (FieldInfo)i.Value)
                    .ToList();

                if (smLoads.Count >= 6)
                {
                    List<FieldInfo> distinct = smLoads.Distinct().ToList();
                    if (distinct.Count >= 5)
                    {
                        return smLoads[smLoads.Count - 4];
                    }
                }
            }

            throw new InvalidOperationException("Cursor SpriteManager field not found on GameBase.");
        });

        private static readonly Lazy<(FieldInfo GameFieldField, FieldInfo WindowManagerField, MethodInfo RatioGetter)> WindowManagerLazy =
            new Lazy<(FieldInfo, FieldInfo, MethodInfo)>(() =>
            {
                List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(GameplayStub.PlayerOnClick).ToList();
                for (int i = 0; i < body.Count - 2; i++)
                {
                    if (body[i].Key == OpCodes.Ldsfld &&
                        body[i].Value is FieldInfo gfField &&
                        gfField.DeclaringType == Class &&
                        body[i + 2].Key == OpCodes.Callvirt &&
                        body[i + 2].Value is MethodInfo convertMethod &&
                        convertMethod.ReturnType == OsuTypes.Vector2Type &&
                        convertMethod.GetParameters().Length == 1 &&
                        convertMethod.GetParameters()[0].ParameterType == OsuTypes.Vector2Type)
                    {
                        foreach (MethodInfo gfMethod in gfField.FieldType.GetMethods(AllInstance | BindingFlags.DeclaredOnly))
                        {
                            if (gfMethod.ReturnType != typeof(float) || gfMethod.GetParameters().Length != 0)
                            {
                                continue;
                            }

                            List<KeyValuePair<OpCode, object>> gfBody = PatchProcessor.ReadMethodBody(gfMethod).ToList();
                            for (int j = 0; j < gfBody.Count - 1; j++)
                            {
                                if (gfBody[j].Key == OpCodes.Ldfld &&
                                    gfBody[j].Value is FieldInfo wmField &&
                                    gfBody[j + 1].Key == OpCodes.Callvirt &&
                                    gfBody[j + 1].Value is MethodInfo ratioMethod &&
                                    ratioMethod.ReturnType == typeof(float) &&
                                    ratioMethod.GetParameters().Length == 0)
                                {
                                    return (gfField, wmField, ratioMethod);
                                }
                            }
                        }
                    }
                }

                throw new InvalidOperationException("WindowManager ratio getter not found.");
            });

        public static Type Class => GetModeCanReloadLazy.Value.DeclaringType!;

        public static object GetWhitePixel()
        {
            return WhitePixelFieldLazy.Value.GetValue(null)
                ?? throw new InvalidOperationException("GameBase.WhitePixel is null.");
        }

        public static object? GetCursorSpriteManager()
        {
            return CursorSpriteManagerFieldLazy.Value.GetValue(null);
        }

        public static bool IsMainMenu()
        {
            object? mode = ModeFieldLazy.Value.GetValue(null);
            return mode != null && Convert.ToInt32(mode) == 0;
        }

        public static bool IsOptionsOpen()
        {
            object? options = OptionsFieldLazy.Value.GetValue(null);
            if (options == null)
            {
                return false;
            }

            return (bool)OptionsExpandedFieldLazy.Value.GetValue(options)!;
        }

        public static float GetWindowRatio()
        {
            object? gf = WindowManagerLazy.Value.GameFieldField.GetValue(null);
            if (gf == null)
            {
                return 1f;
            }

            object? wm = WindowManagerLazy.Value.WindowManagerField.GetValue(gf);
            if (wm == null)
            {
                return 1f;
            }

            float ratio = (float)WindowManagerLazy.Value.RatioGetter.Invoke(wm, Array.Empty<object>())!;
            return ratio > 0.01f ? ratio : 1f;
        }
    }
}
