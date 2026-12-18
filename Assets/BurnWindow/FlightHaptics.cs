using System;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.HID;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.Utilities;

namespace BurnWindow
{
    internal sealed class FlightHaptics
    {
        private readonly GamepadHaptics device = new();
        private (int Rumble, int Left, int Right) previous;
        private readonly bool orbital;
        private float lastSend = float.NegativeInfinity;

        internal FlightHaptics(bool orbital = false) => this.orbital = orbital;

        internal void Update(bool active, float thrust)
        {
            Gamepad current = active ? TrialInput.Pad : null;
            if (current != device.Pad)
            {
                if (!Stop())
                    return;
                device.Use(current);
            }
            if (device.Pad == null)
                return;

            ControllerTuning settings = DevPanel.Settings;
            FlightFeedbackTuning profile = orbital ? settings.OrbitalFeedback : settings.TitanFeedback;
            float intensity = Mathf.Clamp01(thrust);
            if (!orbital)
                intensity = Mathf.Round(intensity * 10f) / 10f;
            int rumble = settings.FlightRumble ? Mathf.RoundToInt(intensity * profile.Rumble * 100f) : 0;
            bool adaptive = settings.AdaptiveTriggers && device.Adaptive;
            var output = (Rumble: rumble,
                Left: adaptive ? GamepadHaptics.ResistanceLevel(profile.LeftTrigger) : 0,
                Right: adaptive ? GamepadHaptics.ResistanceLevel(profile.RightTrigger) : 0);
            if (output == previous)
                return;
            if (rumble > 0 && output.Left == previous.Left && output.Right == previous.Right &&
                Time.unscaledTime - lastSend < .04f)
                return;
            if (device.Send(output.Rumble * .0012f, output.Rumble * .0007f, output.Left, output.Right))
            {
                previous = output;
                lastSend = Time.unscaledTime;
            }
        }

        internal bool Stop()
        {
            if (!device.Stop())
                return false;
            previous = default;
            return true;
        }
    }

    // Shared controller output for flight and ground feedback.
    internal sealed class GamepadHaptics
    {
        private int reportSize;
        private byte sequence;
        private bool effectsActive;
        internal Gamepad Pad { get; private set; }
        internal bool Adaptive => reportSize >= 48 && reportSize <= 78;

        internal void Use(Gamepad pad)
        {
            Pad = pad?.added == true ? pad : null;
            reportSize = Pad is DualSenseGamepadHID && !string.IsNullOrEmpty(Pad.description.capabilities)
                ? JsonUtility.FromJson<HID.HIDDeviceDescriptor>(Pad.description.capabilities).outputReportSize : 0;
        }

        internal bool Stop()
        {
            if (Pad?.added == true && effectsActive && !Send(0f, 0f, 0, 0))
                return false;
            Pad = null;
            effectsActive = false;
            return true;
        }

        internal static int ResistanceLevel(float strength) =>
            strength > 0f ? Mathf.Clamp(Mathf.RoundToInt(strength * 8f), 1, 8) : 0;

        internal bool Send(float low, float high, int left, int right)
        {
            if (Pad?.added != true)
                return false;
            if (Adaptive)
            {
                bool bluetooth = reportSize == 78;
                var report = new DualSenseOutput
                {
                    Command = new InputDeviceCommand(DualSenseOutput.Type, InputDeviceCommand.BaseCommandSize + reportSize),
                    ReportId = bluetooth ? (byte)0x31 : (byte)0x02
                };
                var effects = new Effects
                {
                    Flags = 0x0f,
                    HighMotor = (byte)Mathf.RoundToInt(high * 255f),
                    LowMotor = (byte)Mathf.RoundToInt(low * 255f),
                    RightTrigger = TriggerEffect.Create(3, right),
                    LeftTrigger = TriggerEffect.Create(2, left)
                };
                if (bluetooth)
                {
                    report.Sequence = (byte)((sequence++ & 15) << 4);
                    report.Tag = 0x10;
                    report.BluetoothEffects = effects;
                    var bytes = MemoryMarshal.AsBytes(MemoryMarshal.CreateSpan(ref report, 1));
                    report.Crc = BluetoothCrc(bytes.Slice(InputDeviceCommand.BaseCommandSize, 74));
                }
                else
                    report.UsbEffects = effects;

                if (Pad.ExecuteCommand(ref report) < 0)
                    return false;
            }
            else
                Pad.SetMotorSpeeds(low, high);

            effectsActive = low > 0f || high > 0f || left > 0 || right > 0;
            return true;
        }

        private static uint BluetoothCrc(ReadOnlySpan<byte> report)
        {
            uint crc = AppendCrc(uint.MaxValue, 0xa2);
            foreach (byte value in report)
                crc = AppendCrc(crc, value);
            return ~crc;
        }

        private static uint AppendCrc(uint crc, byte value)
        {
            crc ^= value;
            for (int bit = 0; bit < 8; bit++)
                crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0u : 0xedb88320u);
            return crc;
        }

        // DualSense uses a shared effects payload with distinct USB and Bluetooth headers.
        [StructLayout(LayoutKind.Explicit, Size = InputDeviceCommand.BaseCommandSize + 78)]
        private struct DualSenseOutput : IInputDeviceCommandInfo
        {
            internal static FourCC Type => new('H', 'I', 'D', 'O');
            public FourCC typeStatic => Type;

            [FieldOffset(0)] internal InputDeviceCommand Command;
            [FieldOffset(InputDeviceCommand.BaseCommandSize)] internal byte ReportId;
            [FieldOffset(InputDeviceCommand.BaseCommandSize + 1)] internal byte Sequence;
            [FieldOffset(InputDeviceCommand.BaseCommandSize + 2)] internal byte Tag;
            [FieldOffset(InputDeviceCommand.BaseCommandSize + 1)] internal Effects UsbEffects;
            [FieldOffset(InputDeviceCommand.BaseCommandSize + 3)] internal Effects BluetoothEffects;
            [FieldOffset(InputDeviceCommand.BaseCommandSize + 74)] internal uint Crc;
        }

        [StructLayout(LayoutKind.Explicit, Size = 47)]
        private struct Effects
        {
            [FieldOffset(0)] internal byte Flags;
            [FieldOffset(2)] internal byte HighMotor;
            [FieldOffset(3)] internal byte LowMotor;
            [FieldOffset(10)] internal TriggerEffect RightTrigger;
            [FieldOffset(21)] internal TriggerEffect LeftTrigger;
        }

        [StructLayout(LayoutKind.Explicit, Size = 11)]
        private struct TriggerEffect
        {
            [FieldOffset(0)] private byte mode;
            [FieldOffset(1)] private ushort zones;
            [FieldOffset(3)] private uint forces;

            internal static TriggerEffect Create(int startZone, int strength)
            {
                if (strength == 0)
                    return new TriggerEffect { mode = 0x05 };

                var effect = new TriggerEffect { mode = 0x21 };
                for (int zone = startZone; zone < 10; zone++)
                {
                    effect.zones |= (ushort)(1 << zone);
                    effect.forces |= (uint)(strength - 1) << (zone * 3);
                }
                return effect;
            }
        }
    }
}
