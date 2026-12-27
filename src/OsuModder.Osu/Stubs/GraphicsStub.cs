using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using OsuModder.Osu.IL;

namespace OsuModder.Osu.Stubs
{
    public static class GraphicsStub
    {
        private const BindingFlags AllInstance =
            BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Lazy<MethodInfo> SpriteManagerAddLazy = new Lazy<MethodInfo>(() =>
            OpCodeMatcher.FindMethod(new[]
            {
                OpCodes.Not,
                OpCodes.Ldarg_1,
                OpCodes.Callvirt,
                OpCodes.Leave_S,
                OpCodes.Ldloc_2,
                OpCodes.Brfalse_S,
                OpCodes.Ldloc_1,
                OpCodes.Call,
                OpCodes.Endfinally
            }));

        private static readonly Lazy<ConstructorInfo> SpriteManagerCtorBoolLazy = new Lazy<ConstructorInfo>(() =>
            SpriteManagerClass.GetConstructor(AllInstance, null, new[] { typeof(bool) }, null)
            ?? throw new InvalidOperationException("SpriteManager(bool) constructor not found."));

        private static readonly Lazy<MethodInfo> SpriteManagerDrawLazy = new Lazy<MethodInfo>(() =>
            SpriteManagerClass.GetMethods(AllInstance)
                .Single(m =>
                    m.ReturnType == typeof(bool) &&
                    m.GetParameters().Length == 0 &&
                    (m.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0) > 200));

        private static readonly Lazy<MethodInfo> SpriteManagerHandleClickLazy = new Lazy<MethodInfo>(() =>
            SpriteManagerClass.GetMethods(AllInstance | BindingFlags.DeclaredOnly)
                .First(m =>
                    m.ReturnType == typeof(void) &&
                    m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType == typeof(bool) &&
                    PatchProcessor.ReadMethodBody(m).Any(i => i.Value is MethodInfo target && target == DrawableClick)));

        private static readonly Lazy<MethodInfo> SpriteManagerClickAllLazy = new Lazy<MethodInfo>(() =>
            SpriteManagerClass.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .First(m =>
                    m.ReturnType == typeof(void) &&
                    m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType == typeof(bool) &&
                    PatchProcessor.ReadMethodBody(m).Any(i => i.Value is MethodInfo target && target == SpriteManagerHandleClick)));

        private static readonly Lazy<MethodInfo> DrawableClickLazy = new Lazy<MethodInfo>(() =>
            OpCodeMatcher.FindMethod(new[]
            {
                OpCodes.Ret,
                OpCodes.Ldarg_0,
                OpCodes.Ldfld,
                OpCodes.Ldnull,
                OpCodes.Cgt_Un,
                OpCodes.Dup,
                OpCodes.Brfalse_S,
                OpCodes.Ldarg_0,
                OpCodes.Ldfld
            }));

        private static readonly Lazy<MethodInfo> DrawableScaleToLazy = new Lazy<MethodInfo>(() =>
            OpCodeMatcher.FindMethod(new[]
            {
                OpCodes.Ldc_I4_4,
                OpCodes.Ldarg_0,
                OpCodes.Ldfld,
                OpCodes.Conv_R4,
                OpCodes.Ldarg_1,
                OpCodes.Ldarg_0,
                OpCodes.Ldfld,
                OpCodes.Call,
                OpCodes.Ldsfld,
                OpCodes.Conv_I4,
                OpCodes.Sub
            }));

        private static readonly Lazy<ConstructorInfo> DrawableCtorBoolLazy = new Lazy<ConstructorInfo>(() =>
            DrawableClass.GetConstructors(AllInstance)
                .Single(c => c.GetParameters().Length == 1 && c.GetParameters()[0].ParameterType == typeof(bool)));

        private static readonly Lazy<FieldInfo> DrawableInitialColourLazy = new Lazy<FieldInfo>(() =>
            DrawableClass.GetFields(AllInstance | BindingFlags.DeclaredOnly)
                .Single(f => f.FieldType == OsuTypes.ColorType));

        private static readonly Lazy<FieldInfo> DrawableVectorScaleLazy = new Lazy<FieldInfo>(() =>
            PatchProcessor.ReadMethodBody(DrawableCtorBoolLazy.Value)
                .Where(i => i.Key == OpCodes.Stfld && i.Value is FieldInfo f && f.FieldType == OsuTypes.Vector2Type)
                .Select(i => (FieldInfo)i.Value)
                .First());

        private static readonly Lazy<FieldInfo> DrawableAlphaLazy = new Lazy<FieldInfo>(() =>
            PatchProcessor.ReadMethodBody(DrawableCtorBoolLazy.Value)
                .Where(i => i.Key == OpCodes.Stfld && i.Value is FieldInfo f && f.FieldType == typeof(float))
                .Select(i => (FieldInfo)i.Value)
                .First());

        private static readonly Lazy<MethodInfo> TextSetTextLazy = new Lazy<MethodInfo>(() =>
            OpCodeMatcher.FindMethod(
                new[]
                {
                    OpCodes.Ldarg_0,
                    OpCodes.Ldfld,
                    OpCodes.Ldarg_1,
                    OpCodes.Call,
                    OpCodes.Brfalse_S,
                    OpCodes.Ret,
                    OpCodes.Ldarg_0,
                    OpCodes.Ldc_I4_1,
                    OpCodes.Stfld,
                    OpCodes.Ldarg_0,
                    OpCodes.Ldarg_1,
                    OpCodes.Stfld,
                    OpCodes.Ret
                },
                exact: true));

        private static readonly Lazy<ConstructorInfo> TextCtor6Lazy = new Lazy<ConstructorInfo>(() =>
            TextClass.GetConstructors(AllInstance)
                .Single(c => c.GetParameters().Length == 6));

        private static readonly Lazy<ConstructorInfo> SpriteCtor9Lazy = new Lazy<ConstructorInfo>(() =>
            SpriteClass.GetConstructors(AllInstance)
                .Single(c => c.GetParameters().Length == 9));

        private static readonly Lazy<FieldInfo[]> SpritePositionFieldsLazy = new Lazy<FieldInfo[]>(() =>
            PatchProcessor.ReadMethodBody(SpriteCtor9Lazy.Value)
                .Where(i => i.Key == OpCodes.Stfld && i.Value is FieldInfo f && f.FieldType == OsuTypes.Vector2Type)
                .Select(i => (FieldInfo)i.Value)
                .Distinct()
                .ToArray());

        private static readonly Lazy<MethodInfo> NotificationShowMessageLazy = new Lazy<MethodInfo>(() =>
            OpCodeMatcher.FindMethod(new[]
            {
                OpCodes.Ldarg_1,
                OpCodes.Stfld,
                OpCodes.Ldloc_0,
                OpCodes.Ldarg_3,
                OpCodes.Stfld,
                OpCodes.Ldsfld,
                OpCodes.Ldloc_0,
                OpCodes.Ldftn,
                OpCodes.Newobj
            }));

        public static Type SpriteManagerClass => SpriteManagerAddLazy.Value.DeclaringType!;
        public static MethodInfo SpriteManagerAdd => SpriteManagerAddLazy.Value;
        public static MethodInfo SpriteManagerDraw => SpriteManagerDrawLazy.Value;
        public static MethodInfo SpriteManagerHandleClick => SpriteManagerHandleClickLazy.Value;
        public static MethodInfo SpriteManagerClickAll => SpriteManagerClickAllLazy.Value;

        public static Type DrawableClass => DrawableScaleToLazy.Value.DeclaringType!;
        public static MethodInfo DrawableClick => DrawableClickLazy.Value;
        public static Type TextClass => TextSetTextLazy.Value.DeclaringType!;
        public static Type SpriteClass => TextClass.BaseType!.BaseType!;
        public static Type TextureClass => SpriteCtor9Lazy.Value.GetParameters()[0].ParameterType;

        public static object CreateSpriteManager()
        {
            return SpriteManagerCtorBoolLazy.Value.Invoke(new object[] { true });
        }

        public static void AddSprite(object spriteManager, object drawable)
        {
            SpriteManagerAdd.Invoke(spriteManager, new[] { drawable });
        }

        public static void DrawSpriteManager(object spriteManager)
        {
            SpriteManagerDraw.Invoke(spriteManager, Array.Empty<object>());
        }

        public static object CreateRect(
            float x,
            float y,
            float width,
            float height,
            float depth,
            byte r,
            byte g,
            byte b,
            byte a)
        {
            ParameterInfo[] ctorParams = SpriteCtor9Lazy.Value.GetParameters();
            object fields = Enum.ToObject(ctorParams[1].ParameterType, OsuTypes.FieldsTopLeft);
            object origins = Enum.ToObject(ctorParams[2].ParameterType, OsuTypes.OriginsTopLeft);
            object clocks = Enum.ToObject(ctorParams[3].ParameterType, OsuTypes.ClocksGame);
            object pos = OsuTypes.CreateVector2(x, y);
            object color = OsuTypes.CreateColor(r, g, b, a);
            object whitePixel = GameBaseStub.GetWhitePixel();

            object sprite = SpriteCtor9Lazy.Value.Invoke(new[]
            {
                whitePixel,
                fields,
                origins,
                clocks,
                pos,
                depth,
                true,
                color,
                null!
            });

            DrawableVectorScaleLazy.Value.SetValue(sprite, OsuTypes.CreateVector2(width * 1.6f, height * 1.6f));
            return sprite;
        }

        public static object CreateText(
            string text,
            float textSize,
            float x,
            float y,
            float depth,
            byte r,
            byte g,
            byte b,
            byte a)
        {
            object pos = OsuTypes.CreateVector2(x, y);
            object color = OsuTypes.CreateColor(r, g, b, a);
            return TextCtor6Lazy.Value.Invoke(new[]
            {
                text,
                textSize,
                pos,
                depth,
                true,
                color
            });
        }

        public static void SetText(object pText, string value)
        {
            TextSetTextLazy.Value.Invoke(pText, new object[] { value });
        }

        public static void SetColor(object drawable, byte r, byte g, byte b, byte a)
        {
            DrawableInitialColourLazy.Value.SetValue(drawable, OsuTypes.CreateColor(r, g, b, a));
            DrawableAlphaLazy.Value.SetValue(drawable, a / 255f);
        }

        public static void SetRect(object drawable, float x, float y, float width, float height)
        {
            object pos = OsuTypes.CreateVector2(x, y);
            foreach (FieldInfo posField in SpritePositionFieldsLazy.Value)
            {
                posField.SetValue(drawable, pos);
            }

            DrawableVectorScaleLazy.Value.SetValue(drawable, OsuTypes.CreateVector2(width * 1.6f, height * 1.6f));
        }

        public static void ShowNotification(string message, byte r, byte g, byte b, int durationMs)
        {
            object color = OsuTypes.CreateColor(r, g, b, 255);
            NotificationShowMessageLazy.Value.Invoke(null, new object?[] { message, color, durationMs, null });
        }
    }
}
