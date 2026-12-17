using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;

namespace BurnWindow
{
    internal readonly struct StickReading
    {
        internal readonly Vector2 Raw;
        internal readonly Vector2 Tuned;

        internal StickReading(Vector2 raw, Vector2 tuned)
        {
            Raw = raw;
            Tuned = tuned;
        }
    }

    internal interface IRacePauseActions
    {
        bool CanRestart { get; }
        string ResultMessage { get; }
        void RestartRace();
        void ReturnToRacingHub();
    }

    internal static class TrialInput
    {
        internal static Gamepad Pad => Gamepad.current;
        internal static bool Back => Input.GetKeyDown(KeyCode.Escape);
        internal static bool HasMenu => Application.CanStreamedLevelBeLoaded(TrialCourses.Menu);

        internal static void OpenMenu()
        {
            if (HasMenu)
                SceneManager.LoadScene(TrialCourses.Menu);
        }

        internal static bool ControllerBoost(Gamepad pad) => pad?.buttonSouth.isPressed == true;
        internal static bool KeyboardBoost => Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);

        internal static float ReadHoverSteer(Gamepad pad, HoverHandling handling)
        {
            float raw = pad?.leftStick.x.ReadUnprocessedValue() ?? 0f;
            float magnitude = Mathf.InverseLerp(handling.Get(HoverChannel.Deadzone), 1f, Mathf.Abs(raw));
            return Mathf.Sign(raw) * magnitude * Mathf.Lerp(.67f, 1f, magnitude);
        }

        internal static RotorcraftControls ReadRotorcraft(Gamepad pad)
        {
            if (pad == null)
                return default;

            (StickReading left, StickReading right) = ReadFlightSticks(pad, orbital: false);
            return new RotorcraftControls
            {
                Bank = left.Tuned.x,
                Pitch = left.Tuned.y,
                Yaw = right.Tuned.x,
                Climb = right.Tuned.y,
                Power = ReadTriggerAxis(pad),
                Boost = ControllerBoost(pad)
            };
        }

        internal static float ReadTriggerAxis(Gamepad pad) => pad == null ? 0f :
            Mathf.Clamp01(pad.rightTrigger.ReadValue()) - Mathf.Clamp01(pad.leftTrigger.ReadValue());

        internal static (Vector2 Attitude, Vector2 Translation) ReadOrbitalSticks(Gamepad pad)
        {
            (StickReading left, StickReading right) = ReadFlightSticks(pad, orbital: true);
            return (right.Tuned, left.Tuned);
        }

        internal static (StickReading Left, StickReading Right) ReadFlightSticks(Gamepad pad, bool orbital)
        {
            if (pad == null)
                return default;

            StickTuning profile = orbital ? DevPanel.Settings.redMeridian : DevPanel.Settings.blackshore;
            return (
                ReadFlightStick(pad.leftStick, profile, rightStick: false, isPitchStick: !orbital),
                ReadFlightStick(pad.rightStick, profile, rightStick: true, isPitchStick: orbital)
            );
        }

        private static StickReading ReadFlightStick(StickControl stick, StickTuning tuning, bool rightStick, bool isPitchStick)
        {
            // Sample before Unity's built-in deadzone so only the course profile's deadzone is applied.
            Vector2 raw = stick.ReadUnprocessedValue();
            Vector2 filtered = tuning.ApplyDeadzone(raw, rightStick);
            StickAxis x = rightStick ? StickAxis.RightX : StickAxis.LeftX;
            StickAxis y = rightStick ? StickAxis.RightY : StickAxis.LeftY;
            Vector2 tuned = new(tuning.Apply(x, filtered.x),
                isPitchStick ? tuning.ApplyPitch(y, filtered.y) : tuning.Apply(y, filtered.y));
            return new StickReading(raw, tuned);
        }

        internal static float Blend(float keyboard, float controller) =>
            Mathf.Abs(keyboard) > Mathf.Abs(controller) ? keyboard : controller;
    }

    internal static class TrialCourses
    {
        internal const string Menu = "CourseSelection";
        internal const string Blackshore = "BlackshoreRun";
        internal const string RedMeridian = "RedMeridianSprint";
        internal const string Breakwater = "BreakwaterCircuit";
        internal const string Kestrel = "KestrelTransferLoop";
        internal const string VesperDome = "VesperDome";
        internal const string ProvingGround = "Proving Ground";
        internal const string CopperRidge = "CopperRidgeRun";
        internal const string CopperRidgeBikeRecord = "copper-ridge-mr12-v1";
        internal const string CopperRidgeRecord = "copper-ridge-stock-v1";
        internal const string Switchyard = "SwitchyardCut";
        internal const string SwitchyardRecord = "switchyard-stock-v1";
        internal const string KestrelRecord = "kestrel-stock-v1";
        internal const string BreakwaterRecord = "breakwater-stock-v1";
        internal const string BlackshoreRecord = "blackshore-run-v4";
        internal const string RedMeridianRecord = "red-meridian-sprint-v2";
    }
}
