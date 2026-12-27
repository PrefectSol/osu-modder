using System;
using System.Reflection;

namespace OsuModder.Osu.Stubs
{
    public static class OsuTypes
    {
        public const int FieldsTopLeft = 6;
        public const int OriginsTopLeft = 0;
        public const int ClocksGame = 0;

        public const int HitObjectNormal = 1;
        public const int HitObjectSlider = 2;
        public const int HitObjectSpinner = 8;

        public const int IncreaseScoreMiss = -131072;
        public const int IncreaseScoreMissHpOnly = -262144;

        private static readonly Lazy<Type> Vector2TypeLazy = new Lazy<Type>(() =>
            OsuAssembly.GetType("Microsoft.Xna.Framework.Vector2"));

        private static readonly Lazy<ConstructorInfo> Vector2CtorLazy = new Lazy<ConstructorInfo>(() =>
            Vector2Type.GetConstructor(new[] { typeof(float), typeof(float) })
            ?? throw new InvalidOperationException("Vector2(float, float) constructor not found."));

        private static readonly Lazy<FieldInfo> Vector2XFieldLazy = new Lazy<FieldInfo>(() =>
            Vector2Type.GetField("X")
            ?? throw new InvalidOperationException("Vector2.X field not found."));

        private static readonly Lazy<FieldInfo> Vector2YFieldLazy = new Lazy<FieldInfo>(() =>
            Vector2Type.GetField("Y")
            ?? throw new InvalidOperationException("Vector2.Y field not found."));

        private static readonly Lazy<Type> ColorTypeLazy = new Lazy<Type>(() =>
            OsuAssembly.GetType("Microsoft.Xna.Framework.Graphics.Color"));

        private static readonly Lazy<ConstructorInfo> ColorCtorLazy = new Lazy<ConstructorInfo>(() =>
            ColorType.GetConstructor(new[] { typeof(byte), typeof(byte), typeof(byte), typeof(byte) })
            ?? throw new InvalidOperationException("Color(byte, byte, byte, byte) constructor not found."));

        public static Type Vector2Type => Vector2TypeLazy.Value;
        public static Type ColorType => ColorTypeLazy.Value;

        public static object CreateVector2(float x, float y)
        {
            return Vector2CtorLazy.Value.Invoke(new object[] { x, y });
        }

        public static void ReadVector2(object vector2, out float x, out float y)
        {
            x = (float)Vector2XFieldLazy.Value.GetValue(vector2)!;
            y = (float)Vector2YFieldLazy.Value.GetValue(vector2)!;
        }

        public static object CreateColor(byte r, byte g, byte b, byte a)
        {
            return ColorCtorLazy.Value.Invoke(new object[] { r, g, b, a });
        }
    }
}
