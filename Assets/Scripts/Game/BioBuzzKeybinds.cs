using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using BioBuzzSim.Robot;

namespace BioBuzzSim.Game
{
    /// <summary>
    /// Stores customizable Keyboard and per-robot PS5 DualSense / Gamepad bindings in PlayerPrefs.
    /// - Keyboard bindings default strictly to Key.None (all empty).
    /// - PS5 DualSense bindings are stored per robot variant and default directly to each robot's
    ///   real Team 19705 TeleOp Java program:
    ///     * VESPA Gen-1 (VespaGoBildaTeleOp.java): L2 Intake, R2 Fire, L1 Outtake, D-Pad Down/Up Scoop,
    ///       Create Drive Mode, Cross Auto-Aim, L3 Reset Heading+Aim, D-Pad Left/Right -50/+50 RPM.
    ///     * VESPA Gen-2 TORNADO (VespaIIMatchTeleOp.java V3.00): L2 Intake, R2 Fire, L1 Outtake (!R2),
    ///       D-Pad Down/Up Scoop, Square Auto-Face, R1 Reset Heading+Aim (idle & !R2 guard);
    ///       Auto-Aim, Field-Centric, and Distance-LUT RPM are always active in match V3.00.
    ///     * Ri3D (72h Wood Bot): L2 Intake, R2 Fire, L1 Outtake, D-Pad Down/Up Scoop,
    ///       Create Drive Mode, L3 Reset Heading, D-Pad Left/Right -50/+50 RPM (fixed forward shooter).
    /// </summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class BioBuzzKeybinds
    {
        public enum ActionId
        {
            MoveForward = 0,
            MoveBackward = 1,
            MoveLeft = 2,
            MoveRight = 3,
            TurnLeft = 4,
            TurnRight = 5,
            Intake = 6,
            Fire = 7,
            ScoopDown = 8,
            Outtake = 9,
            SlowMode = 10,
            ToggleDriveMode = 11,
            ToggleAutoAim = 12,
            ResetField = 13,
            ScoopUp = 14,
            ZeroHeading = 15,
            ResetDefaultHeading = 16,
            RpmDown = 17,
            RpmUp = 18,
            AutoFace = 19
        }

        public enum GamepadBind
        {
            None = 0,
            Cross = 1,      // buttonSouth
            Circle = 2,     // buttonEast
            Square = 3,     // buttonWest
            Triangle = 4,   // buttonNorth
            L1 = 5,         // leftShoulder
            R1 = 6,         // rightShoulder
            L2 = 7,         // leftTrigger
            R2 = 8,         // rightTrigger
            DpadUp = 9,
            DpadDown = 10,
            DpadLeft = 11,
            DpadRight = 12,
            L3 = 13,        // leftStickButton
            R3 = 14,        // rightStickButton
            Create = 15     // selectButton (Options/startButton stays reserved for Pause UI)
        }

        private const int VariantCount = 3;
        private const string KbPrefsPrefix = "BioBuzzSim_KB_v1_";
        private const string GpPrefsPrefix = "BioBuzzSim_GP_v3_";

        private static readonly Dictionary<ActionId, Key> kbBindings = new Dictionary<ActionId, Key>();
        private static readonly Dictionary<ActionId, GamepadBind> gpBindingsGen1 = new Dictionary<ActionId, GamepadBind>();
        private static readonly Dictionary<ActionId, GamepadBind> gpBindingsGen2 = new Dictionary<ActionId, GamepadBind>();
        private static readonly Dictionary<ActionId, GamepadBind> gpBindingsRi3D = new Dictionary<ActionId, GamepadBind>();
        private static bool initialized;

        public static VespaRobotVariant ActiveRobotVariant { get; set; } = VespaRobotVariant.VespaGen1;
        public static bool IsListeningForRebind { get; set; }

        public static GamepadBind GetDefaultGamepadBind(ActionId action)
        {
            return GetDefaultGamepadBind(ActiveRobotVariant, action);
        }

        public static GamepadBind GetDefaultGamepadBind(VespaRobotVariant variant, ActionId action)
        {
            switch (variant)
            {
                case VespaRobotVariant.VespaGen2Tornado:
                    // Exact VespaIIMatchTeleOp.java / VespaIIMatchTeleOpBase.java V3.00 match layout
                    switch (action)
                    {
                        case ActionId.Intake: return GamepadBind.L2;
                        case ActionId.Fire: return GamepadBind.R2;
                        case ActionId.ScoopDown: return GamepadBind.DpadDown;
                        case ActionId.ScoopUp: return GamepadBind.DpadUp;
                        case ActionId.Outtake: return GamepadBind.L1;
                        case ActionId.AutoFace: return GamepadBind.Square;
                        case ActionId.ResetDefaultHeading: return GamepadBind.R1;
                        case ActionId.SlowMode: return GamepadBind.None;
                        case ActionId.ToggleDriveMode: return GamepadBind.None;
                        case ActionId.ToggleAutoAim: return GamepadBind.None;
                        case ActionId.RpmDown: return GamepadBind.None;
                        case ActionId.RpmUp: return GamepadBind.None;
                        case ActionId.ZeroHeading: return GamepadBind.None;
                        case ActionId.ResetField: return GamepadBind.None;
                        default: return GamepadBind.None;
                    }

                case VespaRobotVariant.VespaRi3D:
                    // 72h Ri3D fixed forward shooter (no turret auto-aim, no Auto-Face)
                    switch (action)
                    {
                        case ActionId.Intake: return GamepadBind.L2;
                        case ActionId.Fire: return GamepadBind.R2;
                        case ActionId.ScoopDown: return GamepadBind.DpadDown;
                        case ActionId.ScoopUp: return GamepadBind.DpadUp;
                        case ActionId.Outtake: return GamepadBind.L1;
                        case ActionId.ToggleDriveMode: return GamepadBind.Create;
                        case ActionId.ResetDefaultHeading: return GamepadBind.L3;
                        case ActionId.RpmDown: return GamepadBind.DpadLeft;
                        case ActionId.RpmUp: return GamepadBind.DpadRight;
                        case ActionId.ToggleAutoAim: return GamepadBind.None;
                        case ActionId.AutoFace: return GamepadBind.None;
                        case ActionId.SlowMode: return GamepadBind.None;
                        case ActionId.ZeroHeading: return GamepadBind.None;
                        case ActionId.ResetField: return GamepadBind.None;
                        default: return GamepadBind.None;
                    }

                case VespaRobotVariant.VespaGen1:
                default:
                    // Exact VespaGoBildaTeleOp.java match layout
                    switch (action)
                    {
                        case ActionId.Intake: return GamepadBind.L2;
                        case ActionId.Fire: return GamepadBind.R2;
                        case ActionId.ScoopDown: return GamepadBind.DpadDown;
                        case ActionId.ScoopUp: return GamepadBind.DpadUp;
                        case ActionId.Outtake: return GamepadBind.L1;
                        case ActionId.ToggleDriveMode: return GamepadBind.Create;
                        case ActionId.ToggleAutoAim: return GamepadBind.Cross;
                        case ActionId.ResetDefaultHeading: return GamepadBind.L3;
                        case ActionId.RpmDown: return GamepadBind.DpadLeft;
                        case ActionId.RpmUp: return GamepadBind.DpadRight;
                        case ActionId.AutoFace: return GamepadBind.None;
                        case ActionId.SlowMode: return GamepadBind.None;
                        case ActionId.ZeroHeading: return GamepadBind.None;
                        case ActionId.ResetField: return GamepadBind.None;
                        default: return GamepadBind.None;
                    }
            }
        }

        public static bool IsGamepadRebindableAction(ActionId action)
        {
            switch (action)
            {
                case ActionId.MoveForward:
                case ActionId.MoveBackward:
                case ActionId.MoveLeft:
                case ActionId.MoveRight:
                case ActionId.TurnLeft:
                case ActionId.TurnRight:
                    return false; // Analog Left/Right sticks
                default:
                    return true;
            }
        }

        private static Dictionary<ActionId, GamepadBind> GetVariantMap(VespaRobotVariant variant)
        {
            switch (variant)
            {
                case VespaRobotVariant.VespaGen2Tornado: return gpBindingsGen2;
                case VespaRobotVariant.VespaRi3D: return gpBindingsRi3D;
                default: return gpBindingsGen1;
            }
        }

        private static string GetVariantPrefsTag(VespaRobotVariant variant)
        {
            switch (variant)
            {
                case VespaRobotVariant.VespaGen2Tornado: return "Gen2_";
                case VespaRobotVariant.VespaRi3D: return "Ri3D_";
                default: return "Gen1_";
            }
        }

        private static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            foreach (ActionId action in Enum.GetValues(typeof(ActionId)))
            {
                int savedKb = PlayerPrefs.GetInt(KbPrefsPrefix + action, (int)Key.None);
                kbBindings[action] = Enum.IsDefined(typeof(Key), savedKb) ? (Key)savedKb : Key.None;

                for (int v = 0; v < VariantCount; v++)
                {
                    VespaRobotVariant variant = (VespaRobotVariant)v;
                    int defGp = (int)GetDefaultGamepadBind(variant, action);
                    int savedGp = PlayerPrefs.GetInt(GpPrefsPrefix + GetVariantPrefsTag(variant) + action, defGp);
                    GetVariantMap(variant)[action] = Enum.IsDefined(typeof(GamepadBind), savedGp)
                        ? (GamepadBind)savedGp
                        : (GamepadBind)defGp;
                }
            }
        }

        // =====================================================================
        // KEYBOARD BINDINGS (Default strictly empty: Key.None)
        // =====================================================================

        public static Key GetKey(ActionId action)
        {
            EnsureLoaded();
            return kbBindings.TryGetValue(action, out Key k) ? k : Key.None;
        }

        public static void SetKey(ActionId action, Key key)
        {
            EnsureLoaded();
            if (key != Key.None)
            {
                foreach (ActionId other in Enum.GetValues(typeof(ActionId)))
                {
                    if (other != action && kbBindings.TryGetValue(other, out Key existing) && existing == key)
                    {
                        kbBindings[other] = Key.None;
                        PlayerPrefs.SetInt(KbPrefsPrefix + other, (int)Key.None);
                    }
                }
            }

            kbBindings[action] = key;
            PlayerPrefs.SetInt(KbPrefsPrefix + action, (int)key);
            PlayerPrefs.Save();
        }

        public static void ClearAllKeyboard()
        {
            EnsureLoaded();
            foreach (ActionId action in Enum.GetValues(typeof(ActionId)))
            {
                kbBindings[action] = Key.None;
                PlayerPrefs.SetInt(KbPrefsPrefix + action, (int)Key.None);
            }
            PlayerPrefs.Save();
        }

        // =====================================================================
        // PS5 / GAMEPAD BINDINGS (Per-robot real Team 19705 TeleOp defaults)
        // =====================================================================

        public static GamepadBind GetGamepadBind(ActionId action)
        {
            return GetGamepadBind(ActiveRobotVariant, action);
        }

        public static GamepadBind GetGamepadBind(VespaRobotVariant variant, ActionId action)
        {
            EnsureLoaded();
            var map = GetVariantMap(variant);
            return map.TryGetValue(action, out GamepadBind b) ? b : GetDefaultGamepadBind(variant, action);
        }

        public static void SetGamepadBind(ActionId action, GamepadBind bind)
        {
            SetGamepadBind(ActiveRobotVariant, action, bind);
        }

        public static void SetGamepadBind(VespaRobotVariant variant, ActionId action, GamepadBind bind)
        {
            EnsureLoaded();
            if (!IsGamepadRebindableAction(action)) return;

            var map = GetVariantMap(variant);
            string prefix = GpPrefsPrefix + GetVariantPrefsTag(variant);

            if (bind != GamepadBind.None)
            {
                foreach (ActionId other in Enum.GetValues(typeof(ActionId)))
                {
                    if (other != action && IsGamepadRebindableAction(other) &&
                        map.TryGetValue(other, out GamepadBind existing) && existing == bind)
                    {
                        map[other] = GamepadBind.None;
                        PlayerPrefs.SetInt(prefix + other, (int)GamepadBind.None);
                    }
                }
            }

            map[action] = bind;
            PlayerPrefs.SetInt(prefix + action, (int)bind);
            PlayerPrefs.Save();
        }

        public static void ResetGamepadToDefaults()
        {
            ResetGamepadToDefaults(ActiveRobotVariant);
        }

        public static void ResetGamepadToDefaults(VespaRobotVariant variant)
        {
            EnsureLoaded();
            var map = GetVariantMap(variant);
            string prefix = GpPrefsPrefix + GetVariantPrefsTag(variant);

            foreach (ActionId action in Enum.GetValues(typeof(ActionId)))
            {
                GamepadBind def = GetDefaultGamepadBind(variant, action);
                map[action] = def;
                PlayerPrefs.SetInt(prefix + action, (int)def);
            }
            PlayerPrefs.Save();
        }

        public static void ResetAllGamepadVariantsToDefaults()
        {
            EnsureLoaded();
            for (int v = 0; v < VariantCount; v++)
            {
                ResetGamepadToDefaults((VespaRobotVariant)v);
            }
        }

        /// <summary>Resets active robot's PS5 bindings to real-code defaults and clears all Keyboard bindings.</summary>
        public static void ClearAllForVariant(VespaRobotVariant variant)
        {
            ClearAllKeyboard();
            ResetGamepadToDefaults(variant);
        }

        /// <summary>Resets all robots' PS5 bindings to Team 19705 defaults and clears all Keyboard bindings to empty.</summary>
        public static void ClearAll()
        {
            ClearAllKeyboard();
            ResetAllGamepadVariantsToDefaults();
        }

        // =====================================================================
        // RUNTIME POLLING (Keyboard + Active Robot Gamepad Profile)
        // =====================================================================

        public static bool IsPressed(ActionId action)
        {
            if (IsListeningForRebind) return false;
            Key k = GetKey(action);
            if (k == Key.None) return false;
            Keyboard kb = Keyboard.current;
            if (kb == null) return false;
            var ctrl = kb[k];
            return ctrl != null && ctrl.isPressed;
        }

        public static bool WasPressedThisFrame(ActionId action)
        {
            if (IsListeningForRebind) return false;
            Key k = GetKey(action);
            if (k == Key.None) return false;
            Keyboard kb = Keyboard.current;
            if (kb == null) return false;
            var ctrl = kb[k];
            return ctrl != null && ctrl.wasPressedThisFrame;
        }

        public static bool IsGamepadPressed(ActionId action, float triggerThreshold = 0.10f)
        {
            if (IsListeningForRebind) return false;
            GamepadBind bind = GetGamepadBind(ActiveRobotVariant, action);
            if (bind == GamepadBind.None) return false;

            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (IsBindPressedOnPad(pads[i], bind, triggerThreshold)) return true;
            }
            return false;
        }

        public static bool WasGamepadPressedThisFrame(ActionId action)
        {
            if (IsListeningForRebind) return false;
            GamepadBind bind = GetGamepadBind(ActiveRobotVariant, action);
            if (bind == GamepadBind.None) return false;

            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                if (WasBindPressedThisFrameOnPad(pads[i], bind)) return true;
            }
            return false;
        }

        public static bool IsActionPressed(ActionId action, float triggerThreshold = 0.10f)
        {
            return IsGamepadPressed(action, triggerThreshold) || IsPressed(action);
        }

        public static bool WasActionPressedThisFrame(ActionId action)
        {
            return WasGamepadPressedThisFrame(action) || WasPressedThisFrame(action);
        }

        public static bool TryCapturePressedGamepadBind(out GamepadBind captured)
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad gp = pads[i];
                if (gp == null) continue;

                if (gp.buttonSouth.wasPressedThisFrame) { captured = GamepadBind.Cross; return true; }
                if (gp.buttonEast.wasPressedThisFrame) { captured = GamepadBind.Circle; return true; }
                if (gp.buttonWest.wasPressedThisFrame) { captured = GamepadBind.Square; return true; }
                if (gp.buttonNorth.wasPressedThisFrame) { captured = GamepadBind.Triangle; return true; }
                if (gp.leftShoulder.wasPressedThisFrame) { captured = GamepadBind.L1; return true; }
                if (gp.rightShoulder.wasPressedThisFrame) { captured = GamepadBind.R1; return true; }
                if (gp.leftTrigger.wasPressedThisFrame) { captured = GamepadBind.L2; return true; }
                if (gp.rightTrigger.wasPressedThisFrame) { captured = GamepadBind.R2; return true; }
                if (gp.dpad.up.wasPressedThisFrame) { captured = GamepadBind.DpadUp; return true; }
                if (gp.dpad.down.wasPressedThisFrame) { captured = GamepadBind.DpadDown; return true; }
                if (gp.dpad.left.wasPressedThisFrame) { captured = GamepadBind.DpadLeft; return true; }
                if (gp.dpad.right.wasPressedThisFrame) { captured = GamepadBind.DpadRight; return true; }
                if (gp.leftStickButton.wasPressedThisFrame) { captured = GamepadBind.L3; return true; }
                if (gp.rightStickButton.wasPressedThisFrame) { captured = GamepadBind.R3; return true; }
                if (gp.selectButton.wasPressedThisFrame) { captured = GamepadBind.Create; return true; }
            }

            captured = GamepadBind.None;
            return false;
        }

        private static bool IsBindPressedOnPad(Gamepad gp, GamepadBind bind, float triggerThreshold)
        {
            if (gp == null) return false;
            switch (bind)
            {
                case GamepadBind.L2: return gp.leftTrigger.ReadValue() > triggerThreshold;
                case GamepadBind.R2: return gp.rightTrigger.ReadValue() > triggerThreshold;
                default:
                    ButtonControl ctrl = GetButtonControl(gp, bind);
                    return ctrl != null && ctrl.isPressed;
            }
        }

        private static bool WasBindPressedThisFrameOnPad(Gamepad gp, GamepadBind bind)
        {
            ButtonControl ctrl = GetButtonControl(gp, bind);
            return ctrl != null && ctrl.wasPressedThisFrame;
        }

        private static ButtonControl GetButtonControl(Gamepad gp, GamepadBind bind)
        {
            if (gp == null) return null;
            switch (bind)
            {
                case GamepadBind.Cross: return gp.buttonSouth;
                case GamepadBind.Circle: return gp.buttonEast;
                case GamepadBind.Square: return gp.buttonWest;
                case GamepadBind.Triangle: return gp.buttonNorth;
                case GamepadBind.L1: return gp.leftShoulder;
                case GamepadBind.R1: return gp.rightShoulder;
                case GamepadBind.L2: return gp.leftTrigger;
                case GamepadBind.R2: return gp.rightTrigger;
                case GamepadBind.DpadUp: return gp.dpad.up;
                case GamepadBind.DpadDown: return gp.dpad.down;
                case GamepadBind.DpadLeft: return gp.dpad.left;
                case GamepadBind.DpadRight: return gp.dpad.right;
                case GamepadBind.L3: return gp.leftStickButton;
                case GamepadBind.R3: return gp.rightStickButton;
                case GamepadBind.Create: return gp.selectButton;
                default: return null;
            }
        }

        // =====================================================================
        // DISPLAY LABELS
        // =====================================================================

        public static string FormatKeyLabel(Key key)
        {
            if (key == Key.None) return BioBuzzLocalization.T("unset");
            switch (key)
            {
                case Key.Space: return "Space";
                case Key.Enter: return "Enter";
                case Key.LeftShift: return "L-Shift";
                case Key.RightShift: return "R-Shift";
                case Key.LeftCtrl: return "L-Ctrl";
                case Key.RightCtrl: return "R-Ctrl";
                case Key.UpArrow: return "↑";
                case Key.DownArrow: return "↓";
                case Key.LeftArrow: return "←";
                case Key.RightArrow: return "→";
                default: return key.ToString();
            }
        }

        public static string FormatGamepadLabel(GamepadBind bind)
        {
            switch (bind)
            {
                case GamepadBind.Cross: return "PS5 ×";
                case GamepadBind.Circle: return "PS5 ○";
                case GamepadBind.Square: return "PS5 □";
                case GamepadBind.Triangle: return "PS5 △";
                case GamepadBind.L1: return "PS5 L1";
                case GamepadBind.R1: return "PS5 R1";
                case GamepadBind.L2: return "PS5 L2";
                case GamepadBind.R2: return "PS5 R2";
                case GamepadBind.DpadUp: return BioBuzzLocalization.T("ps5_dpad_up");
                case GamepadBind.DpadDown: return BioBuzzLocalization.T("ps5_dpad_down");
                case GamepadBind.DpadLeft: return BioBuzzLocalization.T("ps5_dpad_left");
                case GamepadBind.DpadRight: return BioBuzzLocalization.T("ps5_dpad_right");
                case GamepadBind.L3: return "PS5 L3";
                case GamepadBind.R3: return "PS5 R3";
                case GamepadBind.Create: return "PS5 Create";
                default: return BioBuzzLocalization.T("unset");
            }
        }
    }
}
