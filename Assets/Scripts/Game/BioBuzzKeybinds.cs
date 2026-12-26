using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

namespace BioBuzzSim.Game
{
    /// <summary>
    /// Stores customizable Keyboard and PS5 DualSense / Gamepad bindings in PlayerPrefs.
    /// - Keyboard bindings default strictly to Key.None (all empty).
    /// - PS5 DualSense bindings default directly to Team 19705's VespaGoBildaTeleOp.java layout,
    ///   and every digital/trigger action can be rebound interactively in Settings -> Keybinds.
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
            RpmUp = 18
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

        private const string KbPrefsPrefix = "BioBuzzSim_KB_v1_";
        private const string GpPrefsPrefix = "BioBuzzSim_GP_v2_";

        private static readonly Dictionary<ActionId, Key> kbBindings = new Dictionary<ActionId, Key>();
        private static readonly Dictionary<ActionId, GamepadBind> gpBindings = new Dictionary<ActionId, GamepadBind>();
        private static bool initialized;

        public static bool IsListeningForRebind { get; set; }

        public static GamepadBind GetDefaultGamepadBind(ActionId action)
        {
            switch (action)
            {
                case ActionId.Intake: return GamepadBind.L2;
                case ActionId.Fire: return GamepadBind.R2;
                case ActionId.ScoopDown: return GamepadBind.DpadDown;
                case ActionId.ScoopUp: return GamepadBind.DpadUp;
                case ActionId.Outtake: return GamepadBind.L1;
                case ActionId.SlowMode: return GamepadBind.R1;
                case ActionId.ToggleDriveMode: return GamepadBind.Create;
                case ActionId.ToggleAutoAim: return GamepadBind.Cross;
                case ActionId.ResetDefaultHeading: return GamepadBind.L3;
                case ActionId.RpmDown: return GamepadBind.DpadLeft;
                case ActionId.RpmUp: return GamepadBind.DpadRight;
                case ActionId.ZeroHeading: return GamepadBind.None;
                case ActionId.ResetField: return GamepadBind.None;
                default: return GamepadBind.None;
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

        private static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            foreach (ActionId action in Enum.GetValues(typeof(ActionId)))
            {
                int savedKb = PlayerPrefs.GetInt(KbPrefsPrefix + action, (int)Key.None);
                kbBindings[action] = Enum.IsDefined(typeof(Key), savedKb) ? (Key)savedKb : Key.None;

                int defGp = (int)GetDefaultGamepadBind(action);
                int savedGp = PlayerPrefs.GetInt(GpPrefsPrefix + action, defGp);
                gpBindings[action] = Enum.IsDefined(typeof(GamepadBind), savedGp) ? (GamepadBind)savedGp : (GamepadBind)defGp;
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
        // PS5 / GAMEPAD BINDINGS (Default: Team 19705 VespaGoBildaTeleOp.java)
        // =====================================================================

        public static GamepadBind GetGamepadBind(ActionId action)
        {
            EnsureLoaded();
            return gpBindings.TryGetValue(action, out GamepadBind b) ? b : GetDefaultGamepadBind(action);
        }

        public static void SetGamepadBind(ActionId action, GamepadBind bind)
        {
            EnsureLoaded();
            if (!IsGamepadRebindableAction(action)) return;

            if (bind != GamepadBind.None)
            {
                foreach (ActionId other in Enum.GetValues(typeof(ActionId)))
                {
                    if (other != action && IsGamepadRebindableAction(other) &&
                        gpBindings.TryGetValue(other, out GamepadBind existing) && existing == bind)
                    {
                        gpBindings[other] = GamepadBind.None;
                        PlayerPrefs.SetInt(GpPrefsPrefix + other, (int)GamepadBind.None);
                    }
                }
            }

            gpBindings[action] = bind;
            PlayerPrefs.SetInt(GpPrefsPrefix + action, (int)bind);
            PlayerPrefs.Save();
        }

        public static void ResetGamepadToDefaults()
        {
            EnsureLoaded();
            foreach (ActionId action in Enum.GetValues(typeof(ActionId)))
            {
                GamepadBind def = GetDefaultGamepadBind(action);
                gpBindings[action] = def;
                PlayerPrefs.SetInt(GpPrefsPrefix + action, (int)def);
            }
            PlayerPrefs.Save();
        }

        /// <summary>Resets PS5 bindings to Team 19705 defaults and clears all Keyboard bindings to empty.</summary>
        public static void ClearAll()
        {
            ClearAllKeyboard();
            ResetGamepadToDefaults();
        }

        // =====================================================================
        // RUNTIME POLLING (Keyboard + Gamepad)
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
            GamepadBind bind = GetGamepadBind(action);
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
            GamepadBind bind = GetGamepadBind(action);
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
