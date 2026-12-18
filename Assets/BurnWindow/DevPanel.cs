using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    [DefaultExecutionOrder(-1000)]
    internal sealed class DevPanel : MonoBehaviour
    {
        private static readonly Color Ink = new(.15f, .105f, .065f);
        private static readonly Color Selected = new(.27f, .18f, .095f);
        private static readonly Color Light = RetroConsole.Ivory;
        private static readonly Color Muted = RetroConsole.Muted;
        private static readonly Color Accent = RetroConsole.Amber;

        private const int RedMeridianTab = 1;
        private const int BlackshoreAudioTab = 2;
        private const int OrbitalAudioTab = 3;
        private const int FuelTab = 4;
        private const int HoverTab = 5;
        private const int CarTab = 6;
        private const int MotorcycleTab = 7;
        private const int OptionsTab = 8;
        private const int VideoTab = 9;
        private const int TabCount = 10;
        private const int VideoCloseRow = 7;
        private const int HoverResetRow = 6;
        private const int FuelResetRow = 5;
        private const int FuelExportRow = 6;
        private const int FeedbackRow = 5;
        private const int DeleteRow = 6;
        private const int CloseRow = 7;
        internal const int RestartRaceRow = 8;
        internal const int ReturnToHubRow = 9;
        private const int FeedbackBackRow = 6;
        private static readonly string[] FuelLabels =
        {
            "Boost capacity", "Heat buildup", "Propellant capacity", "Thrust fuel use", "Correction fuel use"
        };
        private static readonly string[] HoverLabels =
        {
            "Turn rate", "Steering response", "Cornering grip", "Airbrake rotation", "Airbrake grip", "Stick deadzone"
        };
        private static readonly (GroundChannel Channel, string Label)[] CarRows =
        {
            (GroundChannel.Steering, "Steering angle"),
            (GroundChannel.Response, "Steering response"),
            (GroundChannel.Grip, "Tire grip"),
            (GroundChannel.Brakes, "Brake force"),
            (GroundChannel.Power, "Engine power"),
            (GroundChannel.SteeringDeadzone, "Steering deadzone"),
            (GroundChannel.RearBrake, "Handbrake force")
        };
        private static readonly (GroundChannel Channel, string Label)[] MotorcycleRows =
        {
            (GroundChannel.LowSpeedTurning, "Low-speed turning strength"),
            (GroundChannel.HighSpeedTurning, "High-speed turning strength"),
            (GroundChannel.Response, "Lean and steering response"),
            (GroundChannel.Grip, "Tire grip"),
            (GroundChannel.Brakes, "Linked brake force"),
            (GroundChannel.Power, "Engine power"),
            (GroundChannel.SteeringDeadzone, "Steering deadzone"),
            (GroundChannel.RearBrake, "Rear brake force"),
            (GroundChannel.WeightDeadzone, "Rider-weight deadzone")
        };
        private static readonly (int Tab, string Label)[] Tabs =
        {
            (OptionsTab, "Display"), (VideoTab, "Video"), (0, "Titan Flight"), (RedMeridianTab, "Orbit Flight"),
            (BlackshoreAudioTab, "Titan Audio"), (OrbitalAudioTab, "Orbit Audio"), (FuelTab, "Fuel"),
            (HoverTab, "Antigravity"), (CarTab, "Car"), (MotorcycleTab, "Motorcycle")
        };
        private static readonly string[] FeedbackLabels = { "L2 resistance", "R2 resistance", "Rumble strength" };
        private static readonly string[] OrbitalAudioRows = { "Engine", "Gate chime" };
        private static readonly (string Label, BlackshoreAudioChannel Channel)[] AudioRows =
        {
            ("Rotor", BlackshoreAudioChannel.Rotor),
            ("Wind", BlackshoreAudioChannel.Wind),
            ("Boost", BlackshoreAudioChannel.Boost),
            ("Gate chime", BlackshoreAudioChannel.GateChime)
        };

        private static readonly (string Label, StickAxis Axis)[][] AxisRows =
        {
            new[] { ("Bank", StickAxis.LeftX), ("Pitch", StickAxis.LeftY), ("Yaw", StickAxis.RightX), ("Climb", StickAxis.RightY) },
            new[] { ("Yaw", StickAxis.RightX), ("Pitch", StickAxis.RightY), ("Strafe", StickAxis.LeftX), ("Vertical translation", StickAxis.LeftY) }
        };

        private static DevPanel instance;
        internal static ControllerTuning Settings { get; private set; } = new();

        internal static bool BlocksControls =>
            instance != null && (instance.open || instance.toggleFrame == Time.frameCount);
        internal static bool GroundEditorCapturesKeyboard => instance != null && !instance.open &&
            instance.editorSession == GroundSession.Active && instance.groundEditor?.CapturesKeyboard == true;

        private IRacePauseActions raceActions;
        private bool open;
        private bool dirty;
        private bool saveFailed;
        private bool confirmingReset;
        private bool feedbackSelected;
        private bool deleteSelected;
        private bool resetFailed;
        private string tuningExportStatus;
        private string tuningExportPath;
        private int toggleFrame = -1;
        private int tab;
        private int row;
        private float resumeScale;
        private bool resumeAudioPause;
        private bool groundTelemetry;
        private GroundSession editorSession;
        private GroundProfileEditor groundEditor;

        private bool OptionsSelected => tab == OptionsTab;
        private bool FuelSelected => tab == FuelTab;
        private bool VideoSelected => tab == VideoTab;
        private bool HoverSelected => tab == HoverTab;
        private bool GroundSelected => tab is CarTab or MotorcycleTab;
        private bool MotorcycleSelected => tab == MotorcycleTab;
        private static bool CanOpenProvingGround => !TitanHub.GroundMotorcycle &&
            SceneManager.GetActiveScene().name != TrialCourses.ProvingGround &&
            Application.CanStreamedLevelBeLoaded(TrialCourses.ProvingGround);
        private (GroundChannel Channel, string Label)[] GroundRows => MotorcycleSelected ? MotorcycleRows : CarRows;
        private GroundTuning GroundProfile => MotorcycleSelected ? Settings.MotorcycleHandling : Settings.CarHandling;
        private int GroundOptionsRow => GroundRows.Length + (CanOpenProvingGround ? 2 : 1);
        private int GroundLastRow => MotorcycleSelected ? GroundRows.Length :
            GroundOptionsRow + (GroundSession.Active?.Player != null ? 4 : 3);
        private bool AudioSelected => tab is BlackshoreAudioTab or OrbitalAudioTab;
        private bool OrbitalAudioSelected => tab == OrbitalAudioTab;
        private bool OrbitalHandlingSelected => tab == RedMeridianTab;
        private int AudioRowCount => OrbitalAudioSelected ? OrbitalAudioRows.Length : AudioRows.Length;
        private StickTuning Profile => tab == 0 ? Settings.blackshore : Settings.redMeridian;
        private int FirstDeadzoneRow => AxisRows[tab].Length + 1;
        private int FirstHandlingRow => FirstDeadzoneRow + 2;
        private int VolumeRow => AudioSelected ? AudioRowCount : FirstHandlingRow + 2;
        private int ResetRow => VolumeRow + 1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Install()
        {
            Settings = ControllerTuning.Load();
            AudioListener.volume = Settings.MasterVolume;
            ApplyDisplay();
            var host = new GameObject("Developer Panel", typeof(DevPanel));
            DontDestroyOnLoad(host);
            instance = host.GetComponent<DevPanel>();
        }

        private void Toggle()
        {
            toggleFrame = Time.frameCount;
            resetFailed = false;
            feedbackSelected = false;
            if (open)
            {
                open = false;
                Time.timeScale = resumeScale;
                AudioListener.pause = resumeAudioPause;
                SaveIfChanged();
                return;
            }

            tab = OptionsTab;
            raceActions = SceneManager.GetActiveScene().name switch
            {
                TrialCourses.Blackshore => FindAnyObjectByType<BlackshoreTimeTrial>(),
                TrialCourses.RedMeridian => FindAnyObjectByType<RedMeridianTimeTrial>(),
                TrialCourses.VesperDome => FindAnyObjectByType<VesperFreeRoam>(),
                TrialCourses.ProvingGround => FindAnyObjectByType<ProvingGround>(),
                TrialCourses.CopperRidge => FindAnyObjectByType<GroundTimeTrial>(),
                TrialCourses.Breakwater or TrialCourses.Kestrel or TrialCourses.Switchyard => FindAnyObjectByType<BreakwaterRace>(),
                _ => null
            };

            row = 0;
            resumeScale = Time.timeScale;
            resumeAudioPause = AudioListener.pause;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            open = true;
        }

        private void Update()
        {
            VideoFilters.Attach();
            if (editorSession != GroundSession.Active)
            {
                groundEditor = null;
                editorSession = null;
            }
            if (GroundSession.Active?.Player != null && Input.GetKeyDown(KeyCode.F4))
                groundTelemetry = !groundTelemetry;

            Gamepad pad = TrialInput.Pad;
            if (confirmingReset)
            {
                ReadResetConfirmation(pad);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F1) || pad?.startButton.wasPressedThisFrame == true ||
                (open && !feedbackSelected && TrialInput.Back))
            {
                Toggle();
                return;
            }
            if (!open)
                return;
            if (feedbackSelected && TrialInput.Back)
            {
                CloseFeedback();
                return;
            }

            if (!feedbackSelected && (Input.GetKeyDown(KeyCode.PageUp) || pad?.leftShoulder.wasPressedThisFrame == true))
                SelectTab((tab + TabCount - 1) % TabCount);
            if (!feedbackSelected && (Input.GetKeyDown(KeyCode.PageDown) || pad?.rightShoulder.wasPressedThisFrame == true))
                SelectTab((tab + 1) % TabCount);

            int up = Input.GetKeyDown(KeyCode.UpArrow) || pad?.dpad.up.wasPressedThisFrame == true ? 1 : 0;
            int down = Input.GetKeyDown(KeyCode.DownArrow) || pad?.dpad.down.wasPressedThisFrame == true ? 1 : 0;
            int lastRow = OptionsSelected ? (raceActions == null ? CloseRow : ReturnToHubRow) :
                VideoSelected ? VideoCloseRow : FuelSelected ? FuelExportRow : HoverSelected ? HoverResetRow :
                GroundSelected ? GroundLastRow : ResetRow;
            row = Mathf.Clamp(row + down - up, 0, feedbackSelected ? FeedbackBackRow : lastRow);

            bool left = Input.GetKeyDown(KeyCode.LeftArrow) || pad?.dpad.left.wasPressedThisFrame == true;
            bool right = Input.GetKeyDown(KeyCode.RightArrow) || pad?.dpad.right.wasPressedThisFrame == true;
            bool activate = Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true;
            if (feedbackSelected)
            {
                if (row == FeedbackBackRow && activate)
                    CloseFeedback();
                else if (row < FeedbackBackRow && left != right)
                    ChangeFeedback(row, FeedbackValue(row) + (right ? .05f : -.05f));
                return;
            }
            if (OptionsSelected)
            {
                if (row == 2 && left != right)
                    ChangeVolume(Settings.MasterVolume + (right ? .05f : -.05f));
                else if ((activate || left != right) && row < FeedbackRow && row != 2)
                    ToggleOption(row);
                else if (activate && row == FeedbackRow)
                    OpenFeedback();
                else if (activate && row == DeleteRow)
                    ConfirmReset();
                else if (activate && row == CloseRow)
                    Toggle();
                else if (activate && row >= RestartRaceRow)
                    ChooseRaceAction(row);
                return;
            }

            if (VideoSelected)
            {
                if (activate && row == VideoCloseRow)
                    Toggle();
                else if (row is 0 or 3 or 5 && (activate || left != right))
                    ToggleVideo(row);
                else if (row < VideoCloseRow && left != right)
                    ChangeVideo(row, VideoValue(row) + (right ? 1f : -1f) * (row < 3 ? .25f : .05f));
                return;
            }

            if (FuelSelected)
            {
                if (activate && row == FuelExportRow)
                    ExportTunings();
                else if (activate && row == FuelResetRow)
                    ResetFuel();
                else if (row < FuelLabels.Length && left != right)
                    ChangeFuel(row, Settings.Fuel.Get((FuelChannel)row) + (right ? .05f : -.05f));
                return;
            }

            if (HoverSelected)
            {
                if (activate && row == HoverResetRow)
                    ResetHover();
                else if (row < HoverResetRow && left != right)
                {
                    var channel = (HoverChannel)row;
                    float increment = channel == HoverChannel.Deadzone ? .01f : .05f;
                    ChangeHover(channel, Settings.HoverHandling.Get(channel) + (right ? increment : -increment));
                }
                return;
            }

            if (GroundSelected)
            {
                if (activate && !MotorcycleSelected && row >= GroundOptionsRow)
                    ChooseGroundOption(row - GroundOptionsRow);
                else if (activate && !MotorcycleSelected && row == GroundRows.Length + 1 && CanOpenProvingGround)
                    OpenProvingGround();
                else if (activate && row == GroundRows.Length)
                    ResetGround();
                else if (row < GroundRows.Length && left != right)
                {
                    GroundChannel channel = GroundRows[row].Channel;
                    float increment = GroundTuning.IsDeadzone(channel) ? .01f : .05f;
                    ChangeGround(channel, GroundProfile.Get(channel) + (right ? increment : -increment));
                }
                return;
            }

            if (!AudioSelected && row == 0 && (activate || left || right))
                InvertPitch();
            if (row == ResetRow && activate)
                ResetProfile();
            if (left == right)
                return;

            float direction = right ? 1f : -1f;
            if (row == VolumeRow)
                ChangeVolume(Settings.MasterVolume + direction * .05f);
            else if (AudioSelected)
            {
                if (row < AudioRowCount)
                    ChangeChannel(row, AudioLevel(row) + direction * .05f);
            }
            else if (row > 0 && row < FirstDeadzoneRow)
            {
                StickAxis axis = AxisRows[tab][row - 1].Axis;
                ChangeSensitivity(axis, Profile.Sensitivity(axis) + direction * .05f);
            }
            else if (row >= FirstDeadzoneRow && row < FirstHandlingRow)
            {
                bool rightStick = row == FirstDeadzoneRow + 1;
                ChangeDeadzone(rightStick, Profile.Deadzone(rightStick) + direction * .025f);
            }
            else if (row < VolumeRow)
            {
                bool first = row == FirstHandlingRow;
                if (OrbitalHandlingSelected)
                    ChangeHandling(first, HandlingValue(first) + direction * .05f);
                else
                    ChangeSmoothing(first, SmoothingValue(first) + direction * .05f);
            }
        }

        private void ChangeGround(GroundChannel channel, float value)
        {
            GroundProfile.Set(channel, value);
            dirty = true;
        }

        internal static void CycleGroundPreset()
        {
            Settings.GroundPreset = GroundHandlingProfile.NextPreset(Settings.GroundPreset);
            instance?.GroundSelectionChanged();
        }

        internal static void CycleGroundGravity()
        {
            Settings.GroundGravity = GroundSession.NextGravity(Settings.GroundGravity);
            instance?.GroundSelectionChanged();
        }

        internal static void CycleGroundAssist()
        {
            Settings.GroundAssist = Settings.GroundAssist switch
            {
                GroundStabilityAssist.Off => GroundStabilityAssist.Low,
                GroundStabilityAssist.Low => GroundStabilityAssist.High,
                _ => GroundStabilityAssist.Off
            };
            instance?.GroundSelectionChanged();
        }

        private void GroundSelectionChanged()
        {
            dirty = true;
            if (!open)
                SaveIfChanged();
        }

        private void ChooseGroundOption(int option)
        {
            switch (option)
            {
                case 0: CycleGroundPreset(); break;
                case 1: CycleGroundGravity(); break;
                case 2: CycleGroundAssist(); break;
                case 3: groundTelemetry = !groundTelemetry; break;
                case 4:
                    editorSession = GroundSession.Active;
                    groundEditor = new GroundProfileEditor(editorSession);
                    Toggle();
                    break;
            }
        }

        private void ResetGround()
        {
            Settings.ResetGroundHandling(MotorcycleSelected);
            dirty = true;
        }

        private void ChangeHover(HoverChannel channel, float value)
        {
            Settings.HoverHandling.Set(channel, value);
            dirty = true;
        }

        private void ResetHover()
        {
            Settings.ResetHoverHandling();
            dirty = true;
        }

        private void ChangeFuel(int index, float value)
        {
            Settings.Fuel.Set((FuelChannel)index, value);
            dirty = true;
        }

        private void ResetFuel()
        {
            Settings.ResetFuel();
            dirty = true;
        }

        private void ExportTunings()
        {
            bool saved = Settings.Export(out string path, out string json);
            GUIUtility.systemCopyBuffer = json;
            tuningExportStatus = saved ? "Tunings saved as JSON and copied to clipboard." :
                "Could not save the file. Tuning JSON copied to clipboard.";
            tuningExportPath = saved ? path : null;
        }

        private void ChooseRaceAction(int selected)
        {
            if (raceActions == null || (selected == RestartRaceRow && !raceActions.CanRestart) ||
                (selected == ReturnToHubRow && !TrialInput.HasMenu))
                return;

            IRacePauseActions actions = raceActions;
            Toggle();
            if (selected == RestartRaceRow)
                actions.RestartRace();
            else
                actions.ReturnToRacingHub();
        }

        private void OpenProvingGround()
        {
            Toggle();
            RaceLaunch.Load(TrialCourses.ProvingGround, RaceMode.TimeTrial);
        }

        private static void ApplyDisplay()
        {
            if (Application.isBatchMode)
                return;
            if (Settings.Windowed)
                Screen.SetResolution(1280, 720, FullScreenMode.Windowed);
            else
                Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
        }

        private void ToggleOption(int index)
        {
            if (index == 0)
            {
                Settings.Windowed = !Settings.Windowed;
                ApplyDisplay();
            }
            else if (index == 1)
                Settings.ReducedEffects = !Settings.ReducedEffects;
            else if (index == 3)
                Settings.AdaptiveTriggers = !Settings.AdaptiveTriggers;
            else if (index == 4)
                Settings.FlightRumble = !Settings.FlightRumble;
            dirty = true;
        }

        private void ToggleVideo(int index)
        {
            if (index == 0)
                Settings.Outline = !Settings.Outline;
            else if (index == 3)
                Settings.Painted = !Settings.Painted;
            else
                Settings.Crt = !Settings.Crt;
            dirty = true;
        }

        private static float VideoValue(int index) => index switch
        {
            1 => Settings.VehicleLine,
            2 => Settings.TrackLine,
            4 => Settings.PaintedStrength,
            _ => Settings.CrtStrength
        };

        private void ChangeVideo(int index, float value)
        {
            if (index == 1)
                Settings.VehicleLine = value;
            else if (index == 2)
                Settings.TrackLine = value;
            else if (index == 4)
                Settings.PaintedStrength = value;
            else if (index == 6)
                Settings.CrtStrength = value;
            dirty = true;
        }

        private void DrawVideoControls(float x, float y)
        {
            DrawVideoToggle(x, y + 137f, 0, "Comic book outline", Settings.Outline);
            DrawVideoSlider(x, y + 180f, 1, "Vehicle lines", ControllerTuning.MinimumLine, ControllerTuning.MaximumLine,
                $"{Settings.VehicleLine:0.00}");
            DrawVideoSlider(x, y + 217f, 2, "Track lines", ControllerTuning.MinimumLine, ControllerTuning.MaximumLine,
                $"{Settings.TrackLine:0.00}");
            DrawVideoToggle(x, y + 270f, 3, "Painted filter", Settings.Painted);
            DrawVideoSlider(x, y + 313f, 4, "Paint strength", 0f, 1f, $"{Settings.PaintedStrength:P0}");
            DrawVideoToggle(x, y + 366f, 5, "CRT lines filter", Settings.Crt);
            DrawVideoSlider(x, y + 409f, 6, "Line strength", 0f, 1f, $"{Settings.CrtStrength:P0}");
            if (RetroConsole.Button(new Rect(x + 25f, y + 460f, 224f, 35f), "Close and apply", row == VideoCloseRow))
                Toggle();

            Label(new Rect(x + 635f, y + 137f, 380f, 22f), "Filters change the 3D view only.", 15, Light);
            Label(new Rect(x + 635f, y + 165f, 380f, 22f), "Race displays stay sharp.", 15, Light);
            Label(new Rect(x + 635f, y + 193f, 380f, 22f), "Resume to see the picture.", 15, Light);
            Label(new Rect(x + 25f, y + 510f, 1000f, 22f), saveFailed ? "Settings could not be saved. Close the panel to retry." :
                TrialInput.Pad == null ? "Arrows to adjust   •   Enter to switch   •   Page Up / Down for tabs" :
                "D-pad to adjust   •   Cross to switch   •   L1 / R1 for tabs", 14, saveFailed ? Accent : Muted);
        }

        private void DrawVideoToggle(float x, float y, int index, string text, bool on)
        {
            if (RetroConsole.Button(new Rect(x + 25f, y, 400f, 36f), $"{text}    {(on ? "ON" : "OFF")}", row == index))
            {
                row = index;
                ToggleVideo(index);
            }
        }

        private void DrawVideoSlider(float x, float y, int index, string label, float min, float max, string display)
        {
            float value = VideoValue(index);
            float next = DrawSlider(new Rect(x + 25f, y, 580f, 34f), index, label, value, min, max, display);
            if (!Mathf.Approximately(value, next))
                ChangeVideo(index, next);
        }

        private void OpenFeedback()
        {
            feedbackSelected = true;
            row = SceneManager.GetActiveScene().name == TrialCourses.RedMeridian ? 3 : 0;
        }

        private void CloseFeedback()
        {
            feedbackSelected = false;
            row = FeedbackRow;
        }

        private static FlightFeedbackTuning FeedbackProfile(int index) =>
            index < 3 ? Settings.TitanFeedback : Settings.OrbitalFeedback;

        private static float FeedbackValue(int index) => FeedbackProfile(index).Level((FeedbackAxis)(index % 3));

        private void ChangeFeedback(int index, float value)
        {
            FeedbackProfile(index).SetLevel((FeedbackAxis)(index % 3), Mathf.Round(value * 100f) / 100f);
            dirty = true;
        }

        private void ConfirmReset()
        {
            row = DeleteRow;
            confirmingReset = true;
            deleteSelected = false;
            resetFailed = false;
        }

        private void ReadResetConfirmation(Gamepad pad)
        {
            if (TrialInput.Back || Input.GetKeyDown(KeyCode.F1) || pad?.startButton.wasPressedThisFrame == true)
            {
                confirmingReset = false;
                return;
            }

            if (Input.GetKeyDown(KeyCode.LeftArrow) || pad?.dpad.left.wasPressedThisFrame == true)
                deleteSelected = false;
            if (Input.GetKeyDown(KeyCode.RightArrow) || pad?.dpad.right.wasPressedThisFrame == true)
                deleteSelected = true;
            if (Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true)
            {
                if (deleteSelected)
                    ResetSavedGame();
                else
                    confirmingReset = false;
            }
        }

        /// <summary>Deletes every saved file and reloads defaults; used by the main menu's Delete all saves.</summary>
        internal static bool DeleteAllSaves()
        {
            if (!GameProfile.DeleteSavedGame())
                return false;
            Settings = new ControllerTuning();
            AudioListener.volume = Settings.MasterVolume;
            ApplyDisplay();
            return true;
        }

        private void ResetSavedGame()
        {
            confirmingReset = false;
            if (!GameProfile.DeleteSavedGame())
            {
                resetFailed = true;
                return;
            }

            Settings = new ControllerTuning();
            dirty = saveFailed = false;
            AudioListener.volume = Settings.MasterVolume;
            ApplyDisplay();
            Toggle();
            TrialInput.OpenMenu();
        }

        private void SelectTab(int value)
        {
            if (tab == value)
                return;
            tab = value;
            row = 0;
        }

        private void InvertPitch()
        {
            Profile.invertPitch = !Profile.invertPitch;
            dirty = true;
        }

        private void ChangeSensitivity(StickAxis axis, float value)
        {
            float rounded = Mathf.Round(value * 20f) / 20f;
            Profile.SetSensitivity(axis, rounded);
            dirty = true;
        }

        private void ChangeDeadzone(bool rightStick, float value)
        {
            Profile.SetDeadzone(rightStick, Mathf.Round(value * 40f) / 40f);
            dirty = true;
        }

        private static float HandlingValue(bool braking) =>
            braking ? Settings.OrbitalHandling.BrakeStrength : Settings.OrbitalHandling.SideThrusterPower;

        private void ChangeHandling(bool braking, float value)
        {
            float rounded = Mathf.Round(value * 100f) / 100f;
            if (braking)
                Settings.OrbitalHandling.BrakeStrength = rounded;
            else
                Settings.OrbitalHandling.SideThrusterPower = rounded;
            dirty = true;
        }

        private void ChangeVolume(float value)
        {
            Settings.MasterVolume = Mathf.Round(value * 100f) / 100f;
            AudioListener.volume = Settings.MasterVolume;
            dirty = true;
        }

        private float AudioLevel(int index)
        {
            if (!OrbitalAudioSelected)
                return Settings.BlackshoreAudio.Level(AudioRows[index].Channel);

            return index == 0 ? Settings.OrbitalAudio.Engine : Settings.OrbitalAudio.GateChime;
        }

        private void ChangeChannel(int index, float value)
        {
            float level = Mathf.Round(value * 100f) / 100f;
            if (!OrbitalAudioSelected)
                Settings.BlackshoreAudio.SetLevel(AudioRows[index].Channel, level);
            else if (index == 0)
                Settings.OrbitalAudio.Engine = level;
            else
                Settings.OrbitalAudio.GateChime = level;
            dirty = true;
        }

        private void ResetProfile()
        {
            if (OrbitalAudioSelected)
                Settings.OrbitalAudio.Reset();
            else if (AudioSelected)
                Settings.BlackshoreAudio.Reset();
            else if (tab == 0)
            {
                Settings.blackshore = new StickTuning();
                Settings.ResetTitanHandling();
            }
            else
            {
                Settings.redMeridian = new StickTuning();
                Settings.OrbitalHandling.Reset();
            }
            dirty = true;
        }

        private void SaveIfChanged()
        {
            if (!dirty)
                return;
            saveFailed = !Settings.Save();
            dirty = saveFailed;
        }

        private void OnApplicationQuit() => SaveIfChanged();

        private void OnGUI()
        {
            if (!open)
            {
                DrawGroundTools();
                return;
            }

            int previousDepth = GUI.depth;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.depth = -100;
            GUI.matrix = Matrix4x4.identity;

            const float designWidth = 1100f;
            float designHeight = tab is 0 or RedMeridianTab ? 667f : 595f;
            float scale = Mathf.Min(Screen.width / designWidth, Screen.height / designHeight);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            DrawPanel(width, height);

            GUI.depth = previousDepth;
            GUI.matrix = previousMatrix;
        }

        private void DrawGroundTools()
        {
            GroundDriving car = GroundSession.Active?.Player;
            if (car == null || (!groundTelemetry && groundEditor == null))
                return;

            Matrix4x4 previousMatrix = GUI.matrix;
            int previousDepth = GUI.depth;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 576f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            GUI.depth = -100;
            if (groundTelemetry)
                car.Telemetry.Draw(Screen.width / scale);
            if (editorSession == GroundSession.Active && groundEditor != null && !groundEditor.Draw())
                groundEditor = null;
            GUI.depth = previousDepth;
            GUI.matrix = previousMatrix;
        }

        private void DrawPanel(float width, float height)
        {
            Paint(new Rect(0, 0, width, height), new Color(0f, 0f, 0f, .68f));
            if (confirmingReset)
            {
                DrawResetConfirmation(width, height);
                return;
            }
            if (feedbackSelected)
            {
                DrawFeedback(width, height);
                return;
            }
            float panelWidth = 1052f;
            float x = (width - panelWidth) * .5f;
            float panelHeight = AudioSelected ? 300f + AudioRowCount * 36f : OptionsSelected || VideoSelected || FuelSelected || HoverSelected || GroundSelected ? 560f : 632f;
            float y = (height - panelHeight) * .5f;
            Rect panel = new(x, y, panelWidth, panelHeight);
            RetroConsole.Panel(panel, strong: true);
            Title(new Rect(x + 25f, y + 15f, 410f, 26f), SceneManager.GetActiveScene().name == TrialCourses.Menu ? "OPTIONS" : "RACE PAUSED", 21, Accent);
            string subtitle = tab switch
            {
                OptionsTab => "DISPLAY AND CONTROL LAYOUT",
                FuelTab => "FUEL TUNING",
                VideoTab => "PICTURE FILTERS",
                HoverTab => "ANTIGRAVITY HANDLING",
                CarTab => "CR-04 HANDLING",
                MotorcycleTab => "MR-12 HANDLING",
                BlackshoreAudioTab => "BLACKSHORE AUDIO MIX",
                OrbitalAudioTab => "RED MERIDIAN AUDIO MIX",
                RedMeridianTab => "R-47 FLIGHT TUNING",
                _ => "DUALSENSE CONTROL TUNING"
            };
            Title(new Rect(x + 25f, y + 42f, 480f, 24f), subtitle, 15, Light);

            const float tabWidth = 1002f / TabCount;
            for (int i = 0; i < Tabs.Length; i++)
                DrawTab(new Rect(x + 25f + i * tabWidth, y + 79f, tabWidth - 7f, 32f), Tabs[i].Tab, Tabs[i].Label);
            if (OptionsSelected)
            {
                DrawOptions(x, y);
                RetroConsole.DrawScanlines(panel);
                return;
            }

            if (VideoSelected)
            {
                DrawVideoControls(x, y);
                RetroConsole.DrawScanlines(panel);
                return;
            }

            if (FuelSelected)
            {
                DrawFuelControls(x, y);
                RetroConsole.DrawScanlines(panel);
                return;
            }

            if (HoverSelected)
            {
                DrawHoverControls(x, y);
                RetroConsole.DrawScanlines(panel);
                return;
            }

            if (GroundSelected)
            {
                DrawGroundControls(x, y);
                RetroConsole.DrawScanlines(panel);
                return;
            }

            if (AudioSelected)
                DrawAudioControls(x, y);
            else
                DrawStickControls(x, y);

            float buttonY = y + (AudioSelected ? 180f + AudioRowCount * 36f : SliderRow(x, 0f, VolumeRow).yMax + 17f);
            Rect reset = new(x + 25f, buttonY, 185f, 34f);
            if (row == ResetRow)
                Paint(new Rect(reset.x - 4f, reset.y - 3f, reset.width + 8f, reset.height + 6f), Selected);
            if (RetroConsole.Button(reset, AudioSelected ? "Reset this mix" : "Reset this course", row == ResetRow))
            {
                row = ResetRow;
                ResetProfile();
            }
            if (RetroConsole.Button(new Rect(x + 436f, buttonY, 169f, 34f), "Close and apply"))
                Toggle();

            string message = saveFailed ? "Settings could not be saved. Close the panel to retry." :
                AudioSelected ? "100% uses the original level for that sound." :
                OrbitalHandlingSelected ? "A deadzone ignores small inputs near the center of a stick." :
                "Higher smoothing eases stick changes over more time.";
            Label(new Rect(x + 25f, buttonY + 46f, 580f, 25f), message, 14, saveFailed ? Accent : Muted);
            Label(new Rect(x + 25f, buttonY + 77f, 580f, 24f),
                TrialInput.Pad == null ? "Arrows to adjust   •   Page Up / Down for tabs   •   F1 or Esc to close"
                                       : "D-pad to adjust   •   L1 / R1 for tabs   •   Options to close", 14, Light);
            RetroConsole.DrawScanlines(panel);
        }

        private void DrawGroundControls(float x, float y)
        {
            for (int index = 0; index < GroundRows.Length; index++)
            {
                (GroundChannel channel, string label) = GroundRows[index];
                float value = GroundProfile.Get(channel);
                float spacing = MotorcycleSelected ? 33f : 37f;
                Rect rect = new(x + 25f, y + 128f + index * spacing, 580f, spacing - 4f);
                float next = DrawSlider(rect, index, label, value,
                    GroundTuning.Min(channel), GroundTuning.Max(channel), $"{value:P0}");
                if (!Mathf.Approximately(value, next))
                    ChangeGround(channel, next);
            }

            if (MotorcycleSelected)
            {
                Label(new Rect(x + 635f, y + 132f, 372f, 34f),
                    $"Low speed   Up to {GroundTuning.LowSpeedEndKph:F0} km/h", 15, Light);
                Label(new Rect(x + 635f, y + 170f, 372f, 34f),
                    $"High speed   From {GroundTuning.HighSpeedStartKph:F0} km/h", 15, Light);
                Label(new Rect(x + 635f, y + 208f, 372f, 34f),
                    "The two settings blend between those speeds.", 15, Light);
            }
            else
                DrawGroundOptions(x + 635f, y + 132f);
            int resetRow = GroundRows.Length;
            if (RetroConsole.Button(new Rect(x + 25f, y + 436f, 224f, 35f), "Reset this vehicle", row == resetRow))
            {
                row = resetRow;
                ResetGround();
            }
            if (RetroConsole.Button(new Rect(x + 270f, y + 436f, 170f, 35f), "Close and apply"))
                Toggle();
            if (!MotorcycleSelected && CanOpenProvingGround &&
                RetroConsole.Button(new Rect(x + 461f, y + 436f, 180f, 35f), "Proving ground", row == resetRow + 1))
                OpenProvingGround();

            string message = saveFailed ? "Settings could not be saved. Close the panel to retry." :
                "Applies on resume. Fuel > Export all tunings includes both ground profiles.";
            Label(new Rect(x + 25f, y + 483f, 1000f, 22f), message, 15, saveFailed ? Accent : Muted);
            Label(new Rect(x + 25f, y + 522f, 1000f, 22f),
                TrialInput.Pad == null ? "Arrows to adjust   •   Enter to select   •   Page Up / Down for tabs" :
                "D-pad to adjust   •   Cross to select   •   L1 / R1 for tabs", 14, Muted);
        }

        private void DrawGroundOptions(float x, float y)
        {
            DrawGroundOption(x, y, 0, $"Handling   /   {GroundHandlingProfile.PresetName(Settings.GroundPreset)}");
            DrawGroundOption(x, y, 1, $"Gravity   /   {GroundSession.GravityName(Settings.GroundGravity)}");
            DrawGroundOption(x, y, 2, $"Stability assist   /   {Settings.GroundAssist}");
            Label(new Rect(x, y + 120f, 372f, 22f), "Handling and gravity apply at the next Ground scene load.", 15, Muted);
            DrawGroundOption(x, y + 30f, 3, groundTelemetry ? "Telemetry ON   /   F4" : "Telemetry OFF   /   F4");
            if (GroundSession.Active?.Player != null)
                DrawGroundOption(x, y + 30f, 4, "Open live profile editor");
        }

        private void DrawGroundOption(float x, float y, int option, string label)
        {
            int optionRow = GroundOptionsRow + option;
            if (RetroConsole.Button(new Rect(x, y + option * 40f, 350f, 33f), label, row == optionRow))
            {
                row = optionRow;
                ChooseGroundOption(option);
            }
        }

        private void DrawHoverControls(float x, float y)
        {
            for (int index = 0; index < HoverLabels.Length; index++)
            {
                var channel = (HoverChannel)index;
                float value = Settings.HoverHandling.Get(channel);
                Rect rect = new(x + 25f, y + 133f + index * 40f, 582f, 35f);
                float next = DrawSlider(rect, index, HoverLabels[index], value,
                    HoverHandling.Min(channel), HoverHandling.Max(channel), $"{value:P0}");
                if (!Mathf.Approximately(value, next))
                    ChangeHover(channel, next);
            }

            Label(new Rect(x + 633f, y + 133f, 385f, 22f), "HIGHER VALUES", 16, Accent);
            Label(new Rect(x + 633f, y + 173f, 385f, 22f), "Turn rate: faster nose rotation", 15, Light);
            Label(new Rect(x + 633f, y + 213f, 385f, 22f), "Response: quicker stick corrections", 15, Light);
            Label(new Rect(x + 633f, y + 253f, 385f, 22f), "Grip: less slide in ordinary turns", 15, Light);
            Label(new Rect(x + 633f, y + 293f, 385f, 22f), "Airbrake rotation: sharper brake turns", 15, Light);
            Label(new Rect(x + 633f, y + 333f, 385f, 22f), "Airbrake grip: less drift under braking", 15, Light);
            Label(new Rect(x + 633f, y + 373f, 385f, 22f), "Deadzone: ignores more small stick inputs", 15, Light);
            if (RetroConsole.Button(new Rect(x + 25f, y + 398f, 224f, 35f), "Reset antigravity tuning", row == HoverResetRow))
            {
                row = HoverResetRow;
                ResetHover();
            }
            if (RetroConsole.Button(new Rect(x + 270f, y + 398f, 170f, 35f), "Close and apply"))
                Toggle();

            string message = saveFailed ? "Settings could not be saved. Close the panel to retry." :
                "Applies on resume. Fuel > Export all tunings includes these settings.";
            Label(new Rect(x + 25f, y + 454f, 1000f, 25f), message, 15, saveFailed ? Accent : Muted);
            Label(new Rect(x + 25f, y + 510f, 1000f, 22f),
                TrialInput.Pad == null ? "Arrows to adjust   •   Enter to select   •   Page Up / Down for tabs" :
                "D-pad to adjust   •   Cross to select   •   L1 / R1 for tabs", 14, Muted);
        }

        private void DrawFuelControls(float x, float y)
        {
            Title(new Rect(x + 25f, y + 137f, 460f, 24f), "TITAN", 15, Accent);
            Title(new Rect(x + 540f, y + 137f, 460f, 24f), "SATURN'S RINGS", 15, Accent);
            for (int index = 0; index < FuelLabels.Length; index++)
            {
                bool orbital = index >= (int)FuelChannel.OrbitalCapacity;
                Rect rect = new(x + (orbital ? 540f : 25f),
                    y + 174f + (orbital ? index - (int)FuelChannel.OrbitalCapacity : index) * 40f, 485f, 34f);
                float value = Settings.Fuel.Get((FuelChannel)index);
                float next = DrawSlider(rect, index, FuelLabels[index], value, FuelTuning.Minimum, FuelTuning.Maximum, $"{value:P0}");
                if (!Mathf.Approximately(value, next))
                    ChangeFuel(index, next);
            }

            Label(new Rect(x + 25f, y + 309f, 1000f, 24f),
                "Capacity changes apply on restart or at the start of a run. Heat and fuel use update immediately.", 16, Light);
            Label(new Rect(x + 25f, y + 338f, 1000f, 24f),
                "100% uses stock tuning. Orbital corrections are strafe and lift.", 15, Muted);
            if (RetroConsole.Button(new Rect(x + 25f, y + 382f, 235f, 35f), "Reset fuel tuning", row == FuelResetRow))
            {
                row = FuelResetRow;
                ResetFuel();
            }
            if (RetroConsole.Button(new Rect(x + 274f, y + 382f, 235f, 35f), "Export all tunings", row == FuelExportRow))
            {
                row = FuelExportRow;
                ExportTunings();
            }
            if (RetroConsole.Button(new Rect(x + 523f, y + 382f, 235f, 35f), "Close and apply"))
                Toggle();

            if (tuningExportStatus != null)
                Label(new Rect(x + 25f, y + 433f, 1000f, 25f), tuningExportStatus, 16, Accent);
            if (tuningExportPath != null)
                Label(new Rect(x + 25f, y + 463f, 1000f, 24f), tuningExportPath, 15, Light);
            Label(new Rect(x + 25f, y + 511f, 1000f, 24f),
                TrialInput.Pad == null ? "Arrows to adjust   •   Enter to select   •   Page Up / Down for tabs" :
                    "D-pad to adjust   •   Cross to select   •   L1 / R1 for tabs", 14, Muted);
        }

        private void DrawResetConfirmation(float width, float height)
        {
            Rect panel = new((width - 588f) * .5f, (height - 218f) * .5f, 588f, 218f);
            RetroConsole.Panel(panel, strong: true);
            float x = panel.x + 24f;
            float y = panel.y + 20f;
            Title(new Rect(x, y, 540, 27), "DELETE SAVED GAME?", 21, Accent);
            Label(new Rect(x, y + 42, 540, 23), "Erases championships, workshop progress, records and ghosts.", 16, Light);
            Label(new Rect(x, y + 69, 540, 23), "Restores default options and returns to the racing hub.", 16, Light);
            if (RetroConsole.Button(new Rect(x, y + 116, 255, 37), "Cancel", !deleteSelected))
                confirmingReset = false;
            if (RetroConsole.Button(new Rect(x + 285, y + 116, 255, 37), "Delete and restart", deleteSelected))
                ResetSavedGame();
            RetroConsole.DrawScanlines(panel);
        }

        private void DrawFeedback(float width, float height)
        {
            Rect panel = new((width - 1000f) * .5f, (height - 376f) * .5f, 1000f, 376f);
            RetroConsole.Panel(panel, strong: true);
            float x = panel.x + 25f;
            float y = panel.y;
            Title(new Rect(x, y + 18, 950, 29), "DUALSENSE FEEDBACK", 21, Accent);
            Title(new Rect(x, y + 66, 450, 25), "TITAN RACING", 17, Accent);
            Title(new Rect(x + 490, y + 66, 450, 25), "ORBITAL RACING", 17, Accent);
            for (int index = 0; index < FeedbackBackRow; index++)
            {
                var rect = new Rect(x + (index < 3 ? 0 : 490), y + 104 + index % 3 * 42, 450, 34);
                float level = FeedbackValue(index);
                float next = DrawSlider(rect, index, FeedbackLabels[index % 3], level, 0f, 1f, $"{level:P0}");
                if (!Mathf.Approximately(level, next))
                    ChangeFeedback(index, next);
            }

            Label(new Rect(x, y + 239, 950, 24),
                "Resistance and rumble apply in flight when their switches are on.", 15, Light);
            if (RetroConsole.Button(new Rect(x, y + 281, 270, 34), "Back to Options", row == FeedbackBackRow))
                CloseFeedback();
            Label(new Rect(x, y + 326, 950, 24), "D-pad / Arrows   Adjust     Cross / Enter   Select", 14, Muted);
            RetroConsole.DrawScanlines(panel);
        }

        private void DrawOptions(float x, float y)
        {
            if (RetroConsole.Button(new Rect(x + 25, y + 151, 400, 38),
                Settings.Windowed ? "Display    WINDOWED" : "Display    FULLSCREEN", row == 0))
                ToggleOption(0);
            if (RetroConsole.Button(new Rect(x + 25, y + 202, 400, 38),
                Settings.ReducedEffects ? "CRT effects    REDUCED" : "CRT effects    STANDARD", row == 1))
                ToggleOption(1);
            float volume = Settings.MasterVolume;
            float next = DrawSlider(new Rect(x + 25, y + 261, 450, 34), 2, "Master volume", volume, 0f, 1f, $"{volume:P0}");
            if (!Mathf.Approximately(volume, next))
                ChangeVolume(next);
            if (RetroConsole.Button(new Rect(x + 25, y + 304, 400, 34),
                Settings.AdaptiveTriggers ? "DualSense trigger resistance    ON" : "DualSense trigger resistance    OFF", row == 3))
                ToggleOption(3);
            if (RetroConsole.Button(new Rect(x + 25, y + 345, 400, 34),
                Settings.FlightRumble ? "Controller rumble    ON" : "Controller rumble    OFF", row == 4))
                ToggleOption(4);
            if (RetroConsole.Button(new Rect(x + 25, y + 386, 400, 34), "DualSense feedback tuning", row == FeedbackRow))
                OpenFeedback();
            if (RetroConsole.Button(new Rect(x + 25, y + 426, 400, 34), "Delete saved game", row == DeleteRow))
                ConfirmReset();
            if (RetroConsole.Button(new Rect(x + 25, y + 466, 400, 34), "Close and apply", row == CloseRow))
                Toggle();
            if (resetFailed)
                Label(new Rect(x + 25, y + 502, 460, 19), "Save could not be deleted. Close other copies of the game and retry.", 14, Accent);

            string scene = SceneManager.GetActiveScene().name;
            if (scene is TrialCourses.Breakwater or TrialCourses.Kestrel or TrialCourses.Switchyard)
                DrawBreakwaterControls(x + 499, y + 137);
            else if (scene is TrialCourses.CopperRidge or TrialCourses.VesperDome or TrialCourses.ProvingGround)
            {
                float cx = x + 499;
                float cy = y + 137;
                bool proving = scene == TrialCourses.ProvingGround;
                bool bike = !proving && TitanHub.GroundMotorcycle;
                Title(new Rect(cx, cy, 506, 24), bike ? "MOTORCYCLE" : "GROUND RACING", 17, Accent);
                Label(new Rect(cx, cy + 29, 506, 22), bike ? "Left stick    Lean / steer        A / D" :
                    "Left stick    Steering            A / D", 14, Light);
                Label(new Rect(cx, cy + 51, 506, 22), "R2 / L2       Throttle / brake    W / S", 14, Light);
                Label(new Rect(cx, cy + 73, 506, 22), bike ? "R1            Rear brake          Space" :
                    "R1            Handbrake           Space", 14, Light);
                Label(new Rect(cx, cy + 95, 506, 22), bike ? "Right stick   Tuck / sit back     Up / Down" :
                    "L2 / S reverses at rest. R2 / W brakes in reverse.", 14, Light);
                if (proving)
                    Label(new Rect(cx, cy + 117, 506, 22), "              Reset to start      R", 14, Light);
            }
            else
            {
                bool orbit = scene == TrialCourses.RedMeridian;
                ControlTable(x + 499, y + 137, orbit ? "ORBITAL FLIGHT" : "TITAN FLIGHT", orbit);
                ControlTable(x + 499, y + 278, orbit ? "TITAN FLIGHT" : "ORBITAL FLIGHT", !orbit);
            }
            if (raceActions != null)
            {
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && raceActions.CanRestart;
                string restart = scene switch
                {
                    TrialCourses.VesperDome => "Return to plaza",
                    TrialCourses.ProvingGround => "Reset to start",
                    _ => "Restart race"
                };
                if (RetroConsole.Button(new Rect(x + 499, y + 426, 246, 34), restart, row == RestartRaceRow))
                    ChooseRaceAction(RestartRaceRow);
                GUI.enabled = enabled && TrialInput.HasMenu;
                if (RetroConsole.Button(new Rect(x + 759, y + 426, 246, 34), "Return to racing hub", row == ReturnToHubRow))
                    ChooseRaceAction(ReturnToHubRow);
                GUI.enabled = enabled;
                if (raceActions.ResultMessage is string resultMessage)
                    Label(new Rect(x + 499, y + 467, 506, 34), resultMessage, 14, Accent);
            }
            Label(new Rect(x + 25, y + 526, 1000, 22),
                "Menu   D-pad / Arrows     Confirm   Cross / Enter     Pages   L1 / R1 or PgUp / PgDn     Options   F1", 14, Light);
        }

        private static void DrawBreakwaterControls(float x, float y)
        {
            Title(new Rect(x, y, 506, 24), "ANTIGRAVITY", 17, Accent);
            Label(new Rect(x, y + 29, 506, 22), "Left stick    Steering            A / D", 14, Light);
            Label(new Rect(x, y + 51, 506, 22), "R2 / L2       Throttle / brake    W / S", 14, Light);
            Label(new Rect(x, y + 73, 506, 22), "L1 / R1       Left / right brake  Q / E", 14, Light);
            Label(new Rect(x, y + 95, 506, 22), "Cross         Boost               Left Shift", 14, Light);
        }

        private static void ControlTable(float x, float y, string title, bool orbit)
        {
            Title(new Rect(x, y, 521, 24), title, 17, Accent);
            string[] rows = orbit ? new[]
            {
                "Left stick    Strafe / lift       Z / C and Q / E",
                "Right stick   Yaw / pitch         A / D and Up / Down",
                "R2 / L2       Thrust / reverse    W / S",
                "L1            Stop and hold       Space"
            } : new[]
            {
                "Left stick    Bank / pitch        A / D bank",
                "Right stick   Yaw / climb         Q / E climb",
                "R2 / L2       Power / brake       W / S",
                "Cross         Boost               Left Shift"
            };
            for (int i = 0; i < rows.Length; i++)
                Label(new Rect(x, y + 27 + i * 22, 521, 22), rows[i], 14, Light);
        }

        private void DrawAudioControls(float x, float y)
        {
            for (int i = 0; i < AudioRowCount; i++)
            {
                string label = OrbitalAudioSelected ? OrbitalAudioRows[i] : AudioRows[i].Label;
                float value = AudioLevel(i);
                Rect rect = new(x + 25f, y + 124f + i * 36f, 580f, 34f);
                float next = DrawSlider(rect, i, label, value, 0f, 1f, $"{value:P0}");
                if (!Mathf.Approximately(value, next))
                    ChangeChannel(i, next);
            }

            DrawVolume(new Rect(x + 25f, y + 134f + AudioRowCount * 36f, 580f, 34f));
        }

        private void DrawStickControls(float x, float y)
        {
            DrawToggle(new Rect(x + 25f, y + 121f, 580f, 35f));
            var axes = AxisRows[tab];
            for (int i = 0; i < axes.Length; i++)
                DrawSensitivity(SliderRow(x, y, i + 1), i + 1, axes[i].Label, axes[i].Axis);
            DrawDeadzone(SliderRow(x, y, FirstDeadzoneRow), FirstDeadzoneRow, rightStick: false);
            DrawDeadzone(SliderRow(x, y, FirstDeadzoneRow + 1), FirstDeadzoneRow + 1, rightStick: true);
            if (OrbitalHandlingSelected)
            {
                DrawHandling(SliderRow(x, y, FirstHandlingRow), FirstHandlingRow, "L1 braking strength", braking: true);
                DrawHandling(SliderRow(x, y, FirstHandlingRow + 1), FirstHandlingRow + 1, "Side thruster power", braking: false);
            }

            else
            {
                DrawSmoothing(SliderRow(x, y, FirstHandlingRow), FirstHandlingRow, "Bank smoothing", bank: true);
                DrawSmoothing(SliderRow(x, y, FirstHandlingRow + 1), FirstHandlingRow + 1, "Pitch smoothing", bank: false);
            }

            DrawVolume(SliderRow(x, y, VolumeRow));
            StickPreview.Draw(new Rect(x + 626f, y + 79f, 401f, 413f), TrialInput.Pad, OrbitalHandlingSelected);
        }

        private void DrawTab(Rect rect, int value, string text)
        {
            if (tab == value)
                Paint(new Rect(rect.x - 3f, rect.y - 3f, rect.width + 6f, rect.height + 6f), Accent);
            if (RetroConsole.Button(rect, text, tab == value))
                SelectTab(value);
        }

        private void DrawToggle(Rect rect)
        {
            if (row == 0)
                Paint(rect, Selected);
            Label(new Rect(rect.x + 12f, rect.y, 260f, rect.height), "Invert pitch", 17, Light);
            if (RetroConsole.Button(new Rect(rect.xMax - 125f, rect.y + 4f, 109f, rect.height - 8f),
                Profile.invertPitch ? "On" : "Off"))
            {
                row = 0;
                InvertPitch();
            }
        }

        private static Rect SliderRow(float x, float y, int index) =>
            new(x + 25f, y + 160f + (index - 1) * 36f, 580f, 34f);

        private void DrawSensitivity(Rect rect, int index, string text, StickAxis axis)
        {
            float value = Profile.Sensitivity(axis);
            float next = DrawSlider(rect, index, text, value, StickTuning.Minimum, StickTuning.Maximum, $"{value:0.00}×");
            if (!Mathf.Approximately(value, next))
                ChangeSensitivity(axis, next);
        }

        private void DrawDeadzone(Rect rect, int index, bool rightStick)
        {
            float value = Profile.Deadzone(rightStick);
            string label = rightStick ? "Right stick deadzone" : "Left stick deadzone";
            float next = DrawSlider(rect, index, label, value, 0f, StickTuning.MaximumDeadzone, $"{value * 100f:0.#}%");
            if (!Mathf.Approximately(value, next))
                ChangeDeadzone(rightStick, next);
        }

        private float SmoothingValue(bool bank) =>
            bank ? Settings.TitanHandling.BankSmoothing : Settings.TitanHandling.PitchSmoothing;

        private void ChangeSmoothing(bool bank, float value)
        {
            if (bank)
                Settings.TitanHandling.BankSmoothing = value;
            else
                Settings.TitanHandling.PitchSmoothing = value;
            dirty = true;
        }

        private void DrawSmoothing(Rect rect, int index, string label, bool bank)
        {
            float value = SmoothingValue(bank);
            float next = DrawSlider(rect, index, label, value, TitanHandling.Minimum, TitanHandling.Maximum, $"{value:P0}");
            if (!Mathf.Approximately(value, next))
                ChangeSmoothing(bank, next);
        }

        private void DrawHandling(Rect rect, int index, string label, bool braking)
        {
            float value = HandlingValue(braking);
            float next = DrawSlider(rect, index, label, value, OrbitalHandling.Minimum, OrbitalHandling.Maximum, $"{value:P0}");
            if (!Mathf.Approximately(value, next))
                ChangeHandling(braking, next);
        }

        private void DrawVolume(Rect rect)
        {
            float value = Settings.MasterVolume;
            float next = DrawSlider(rect, VolumeRow, "Master volume", value, 0f, 1f, $"{value:P0}");
            if (!Mathf.Approximately(value, next))
                ChangeVolume(next);
        }

        private float DrawSlider(Rect rect, int index, string label, float value, float min, float max, string display)
        {
            if (row == index)
                Paint(rect, Selected);

            Label(new Rect(rect.x + 12f, rect.y, 190f, rect.height), label, 16, Light);
            float next = RetroConsole.Slider(new Rect(rect.x + 180f, rect.y + 7f, rect.width - 273f, 20f), value, min, max);
            if (!Mathf.Approximately(value, next))
                row = index;
            Label(new Rect(rect.xMax - 86f, rect.y, 69f, rect.height), display, 16, Accent, TextAnchor.MiddleRight);
            return next;
        }

        private static void Paint(Rect rect, Color color)
        {
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
