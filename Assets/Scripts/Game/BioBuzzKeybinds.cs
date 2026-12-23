using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BioBuzzSim.Game
{
    /// <summary>
    /// Stores customizable keyboard bindings for BioBuzzSim in PlayerPrefs.
    /// All keyboard bindings default strictly to Key.None (unbound / empty) so users
    /// only bind the keyboard keys they want while PS5 DualSense controls work out of the box.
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
            Scoop = 8,
            Outtake = 9,
            SlowMode = 10,
            ToggleDriveMode = 11,
            ToggleAutoAim = 12,
            ResetField = 13
        }

        private const string PrefsPrefix = "BioBuzzSim_KB_v1_";
        private static readonly Dictionary<ActionId, Key> bindings = new Dictionary<ActionId, Key>();
        private static bool initialized;

        public static bool IsListeningForRebind { get; set; }

        private static void EnsureLoaded()
        {
            if (initialized) return;
            initialized = true;
            foreach (ActionId action in Enum.GetValues(typeof(ActionId)))
            {
                int saved = PlayerPrefs.GetInt(PrefsPrefix + action, (int)Key.None);
                bindings[action] = Enum.IsDefined(typeof(Key), saved) ? (Key)saved : Key.None;
            }
        }

        public static Key GetKey(ActionId action)
        {
            EnsureLoaded();
            return bindings.TryGetValue(action, out Key k) ? k : Key.None;
        }

        public static void SetKey(ActionId action, Key key)
        {
            EnsureLoaded();
            // Clear any duplicate assignment of the same non-None key
            if (key != Key.None)
            {
                foreach (ActionId other in Enum.GetValues(typeof(ActionId)))
                {
                    if (other != action && bindings.TryGetValue(other, out Key existing) && existing == key)
                    {
                        bindings[other] = Key.None;
                        PlayerPrefs.SetInt(PrefsPrefix + other, (int)Key.None);
                    }
                }
            }

            bindings[action] = key;
            PlayerPrefs.SetInt(PrefsPrefix + action, (int)key);
            PlayerPrefs.Save();
        }

        public static void ClearAll()
        {
            EnsureLoaded();
            foreach (ActionId action in Enum.GetValues(typeof(ActionId)))
            {
                bindings[action] = Key.None;
                PlayerPrefs.SetInt(PrefsPrefix + action, (int)Key.None);
            }
            PlayerPrefs.Save();
        }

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

        public static string FormatKeyLabel(Key key)
        {
            if (key == Key.None) return "未设置";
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
    }
}
