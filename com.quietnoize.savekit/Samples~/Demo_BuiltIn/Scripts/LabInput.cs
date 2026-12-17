namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using System;
    using System.Reflection;
    using UnityEngine;

    /// <summary>
    /// Zero-dependency input helper supporting both the New Input System (via cached reflection)
    /// and the Legacy Input Manager without requiring a Unity.InputSystem assembly reference.
    /// </summary>
    internal static class LabInput
    {
#if ENABLE_INPUT_SYSTEM
        private static bool s_init;
        private static PropertyInfo s_currentProp;
        private static PropertyInfo s_isPressedProp;
        private static PropertyInfo s_wasPressedProp;
        private static PropertyInfo s_w, s_s, s_a, s_d, s_up, s_down, s_left, s_right;
        private static PropertyInfo s_e, s_tab, s_esc, s_f5, s_f9;

        private static void EnsureInit()
        {
            if (s_init)
                return;

            s_init = true;
            Type kbType = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
            if (kbType == null)
                return;

            s_currentProp = kbType.GetProperty("current", BindingFlags.Public | BindingFlags.Static);
            s_w = kbType.GetProperty("wKey");
            s_s = kbType.GetProperty("sKey");
            s_a = kbType.GetProperty("aKey");
            s_d = kbType.GetProperty("dKey");
            s_up = kbType.GetProperty("upArrowKey");
            s_down = kbType.GetProperty("downArrowKey");
            s_left = kbType.GetProperty("leftArrowKey");
            s_right = kbType.GetProperty("rightArrowKey");
            s_e = kbType.GetProperty("eKey");
            s_tab = kbType.GetProperty("tabKey");
            s_esc = kbType.GetProperty("escapeKey");
            s_f5 = kbType.GetProperty("f5Key");
            s_f9 = kbType.GetProperty("f9Key");

            Type keyType = s_w?.PropertyType;
            s_isPressedProp = keyType?.GetProperty("isPressed");
            s_wasPressedProp = keyType?.GetProperty("wasPressedThisFrame");
        }

        private static bool KeyHeld(object kb, PropertyInfo prop)
        {
            object key = prop?.GetValue(kb);
            return key != null && s_isPressedProp != null && (bool)s_isPressedProp.GetValue(key);
        }

        private static bool KeyDown(object kb, PropertyInfo prop)
        {
            object key = prop?.GetValue(kb);
            return key != null && s_wasPressedProp != null && (bool)s_wasPressedProp.GetValue(key);
        }
#endif

        public static Vector2 ReadMove()
        {
#if ENABLE_INPUT_SYSTEM
            EnsureInit();
            object kb = s_currentProp?.GetValue(null);
            if (kb != null)
            {
                Vector2 v = Vector2.zero;
                if (KeyHeld(kb, s_w) || KeyHeld(kb, s_up)) v.y += 1f;
                if (KeyHeld(kb, s_s) || KeyHeld(kb, s_down)) v.y -= 1f;
                if (KeyHeld(kb, s_d) || KeyHeld(kb, s_right)) v.x += 1f;
                if (KeyHeld(kb, s_a) || KeyHeld(kb, s_left)) v.x -= 1f;
                return v;
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
            return Vector2.zero;
        }

        public static bool InteractPressed()
        {
#if ENABLE_INPUT_SYSTEM
            EnsureInit();
            object kb = s_currentProp?.GetValue(null);
            return kb != null && KeyDown(kb, s_e);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.E);
#else
            return false;
#endif
        }

        public static bool MenuTogglePressed()
        {
#if ENABLE_INPUT_SYSTEM
            EnsureInit();
            object kb = s_currentProp?.GetValue(null);
            return kb != null && (KeyDown(kb, s_tab) || KeyDown(kb, s_esc));
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.Tab) || Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }

        public static bool QuickSavePressed()
        {
#if ENABLE_INPUT_SYSTEM
            EnsureInit();
            object kb = s_currentProp?.GetValue(null);
            return kb != null && KeyDown(kb, s_f5);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F5);
#else
            return false;
#endif
        }

        public static bool QuickLoadPressed()
        {
#if ENABLE_INPUT_SYSTEM
            EnsureInit();
            object kb = s_currentProp?.GetValue(null);
            return kb != null && KeyDown(kb, s_f9);
#elif ENABLE_LEGACY_INPUT_MANAGER
            return Input.GetKeyDown(KeyCode.F9);
#else
            return false;
#endif
        }
    }
}
