using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace OsuModder.Osu.Stubs
{
    public static class InputStub
    {
        private const BindingFlags AllStatic =
            BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        private static readonly Lazy<FieldInfo> MousePositionFieldLazy = new Lazy<FieldInfo>(() =>
        {
            List<KeyValuePair<OpCode, object>> body = PatchProcessor.ReadMethodBody(GameplayStub.PlayerOnClick).ToList();
            for (int i = 0; i < body.Count - 1; i++)
            {
                if (body[i].Key == OpCodes.Ldsfld &&
                    body[i].Value is FieldInfo mouseField &&
                    mouseField.FieldType == OsuTypes.Vector2Type &&
                    body[i + 1].Key == OpCodes.Callvirt &&
                    body[i + 1].Value is MethodInfo convertMethod &&
                    convertMethod.ReturnType == OsuTypes.Vector2Type &&
                    convertMethod.GetParameters().Length == 1 &&
                    convertMethod.GetParameters()[0].ParameterType == OsuTypes.Vector2Type)
                {
                    return mouseField;
                }
            }

            throw new InvalidOperationException("MousePosition field not found via Player.OnClick.");
        });

        private static readonly Lazy<MethodInfo> InputTriggerEventLazy = new Lazy<MethodInfo>(() =>
        {
            Type inputManagerType = MousePositionFieldLazy.Value.DeclaringType!;
            return inputManagerType
                .GetMethods(AllStatic | BindingFlags.DeclaredOnly)
                .Single(m =>
                    m.ReturnType == typeof(void) &&
                    m.GetParameters().Length == 1 &&
                    m.GetParameters()[0].ParameterType.IsEnum &&
                    (m.GetMethodBody()?.GetILAsByteArray()?.Length ?? 0) is >= 30 and <= 80);
        });

        public static MethodInfo InputTriggerEvent => InputTriggerEventLazy.Value;

        public static void GetMousePositionTopLeft(out float x, out float y)
        {
            object? raw = MousePositionFieldLazy.Value.GetValue(null);
            if (raw == null)
            {
                x = -1f;
                y = -1f;
                return;
            }

            OsuTypes.ReadVector2(raw, out float rawX, out float rawY);
            float ratio = GameBaseStub.GetWindowRatio();
            x = rawX / ratio;
            y = rawY / ratio;
        }
    }
}
