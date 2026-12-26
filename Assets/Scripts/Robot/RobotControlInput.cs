using UnityEngine;
using UnityEngine.InputSystem;
using BioBuzzSim.Game;

namespace BioBuzzSim.Robot
{
    public enum RobotControlSource
    {
        LocalHardware = 0,
        RemoteInjected = 1,
        NetworkReplica = 2
    }

    /// <summary>
    /// Compact, allocation-free control state used to drive the Blue Alliance robot on Host
    /// from Client's local PS5 DualSense / custom keyboard inputs over LAN.
    /// Edge actions use monotonic sequence counters so a single dropped UDP packet never loses
    /// or double-triggers a toggle.
    /// </summary>
    public struct RobotRemoteInputState
    {
        public Vector2 Move;
        public float Turn;
        public float ManualTurretDir;
        public bool SlowHeld;
        public bool IntakeHeld;
        public bool FireHeld;
        public bool OuttakeHeld;
        public bool ScoopDownHeld;
        public bool ScoopUpHeld;
        public bool HasSeparateScoopUp;
        public bool AutoFaceHeld;

        public byte ToggleDriveSeq;
        public byte ToggleAutoAimSeq;
        public byte ResetDefaultHeadingSeq;
        public byte ZeroHeadingSeq;
        public byte ScoopToggleSeq;
        public byte OuttakeTapSeq;
        public byte RpmDownSeq;
        public byte RpmUpSeq;

        /// <summary>
        /// Samples local hardware (PS5 DualSense / Gamepad.all + user-configured BioBuzzKeybinds)
        /// into a network-ready input snapshot with packet-loss-immune monotonic edge counters.
        /// </summary>
        public static void SampleLocalHardware(ref RobotRemoteInputState state, float stickDeadzone, bool inputLocked)
        {
            if (inputLocked)
            {
                state.Move = Vector2.zero;
                state.Turn = 0f;
                state.ManualTurretDir = 0f;
                state.SlowHeld = false;
                state.IntakeHeld = false;
                state.FireHeld = false;
                state.OuttakeHeld = false;
                state.ScoopDownHeld = false;
                state.ScoopUpHeld = false;
                state.AutoFaceHeld = false;
                return;
            }

            Vector2 move = Vector2.zero;
            float turn = 0f;
            float manualTurret = 0f;
            bool r3Held = false;

            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
            {
                Gamepad gp = pads[i];
                if (gp == null) continue;

                Vector2 ls = gp.leftStick.ReadValue();
                if (ls.magnitude > stickDeadzone)
                {
                    float scaled = Mathf.Clamp01((ls.magnitude - stickDeadzone) / (1f - stickDeadzone));
                    Vector2 curved = ls.normalized * scaled;
                    if (curved.sqrMagnitude > move.sqrMagnitude) move = curved;
                }

                Vector2 rs = gp.rightStick.ReadValue();
                float rx = Mathf.Abs(rs.x) >= Mathf.Abs(gp.rightStick.x.ReadValue()) ? rs.x : gp.rightStick.x.ReadValue();
                if (Mathf.Abs(rx) > stickDeadzone)
                {
                    float curvedTurn = Mathf.Sign(rx) * Mathf.Clamp01((Mathf.Abs(rx) - stickDeadzone) / (1f - stickDeadzone));
                    if (Mathf.Abs(curvedTurn) > Mathf.Abs(turn)) turn = curvedTurn;
                }

                if (gp.rightStickButton.isPressed) r3Held = true;
            }

            if (BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.RpmUp)) manualTurret += 1f;
            if (BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.RpmDown)) manualTurret -= 1f;

            Vector2 km = Vector2.zero;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveForward)) km.y += 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveBackward)) km.y -= 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveRight)) km.x += 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.MoveLeft)) km.x -= 1f;
            if (km.sqrMagnitude > 0.01f) move = km.normalized;

            float kt = 0f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.TurnRight)) kt += 1f;
            if (BioBuzzKeybinds.IsPressed(BioBuzzKeybinds.ActionId.TurnLeft)) kt -= 1f;
            if (Mathf.Abs(kt) > 0.01f) turn = kt;

            state.Move = move;
            state.Turn = turn;
            state.ManualTurretDir = Mathf.Clamp(manualTurret, -1f, 1f);
            state.SlowHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.SlowMode);
            state.IntakeHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.Intake, 0.10f);
            state.FireHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.Fire, 0.10f);
            state.OuttakeHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.Outtake);
            state.ScoopDownHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.ScoopDown);
            state.ScoopUpHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.ScoopUp);
            state.HasSeparateScoopUp =
                BioBuzzKeybinds.GetGamepadBind(BioBuzzKeybinds.ActionId.ScoopUp) != BioBuzzKeybinds.GamepadBind.None ||
                BioBuzzKeybinds.GetKey(BioBuzzKeybinds.ActionId.ScoopUp) != Key.None;
            state.AutoFaceHeld = BioBuzzKeybinds.IsActionPressed(BioBuzzKeybinds.ActionId.AutoFace);

            bool allowResetDefaultHeading = BioBuzzKeybinds.ActiveRobotVariant == VespaRobotVariant.VespaGen2Tornado
                ? (!state.FireHeld && state.Move.magnitude < 0.08f && Mathf.Abs(state.Turn) < 0.08f)
                : !r3Held;

            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ToggleDriveMode))
                unchecked { state.ToggleDriveSeq++; }
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ToggleAutoAim))
                unchecked { state.ToggleAutoAimSeq++; }
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ResetDefaultHeading) && allowResetDefaultHeading)
                unchecked { state.ResetDefaultHeadingSeq++; }
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ZeroHeading))
                unchecked { state.ZeroHeadingSeq++; }
            if (!state.HasSeparateScoopUp && BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.ScoopDown))
                unchecked { state.ScoopToggleSeq++; }
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.Outtake))
                unchecked { state.OuttakeTapSeq++; }
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.RpmDown))
                unchecked { state.RpmDownSeq++; }
            if (BioBuzzKeybinds.WasActionPressedThisFrame(BioBuzzKeybinds.ActionId.RpmUp))
                unchecked { state.RpmUpSeq++; }
        }
    }
}
