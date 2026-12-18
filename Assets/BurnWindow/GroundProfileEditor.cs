using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEngine;
using static BurnWindow.RetroConsole;

namespace BurnWindow
{
    internal sealed class GroundProfileEditor
    {
        private const string FilePrefix = "profile-";
        private const string NameControl = "GroundPresetName";
        private static readonly string DirectoryPath = Path.Combine(Application.persistentDataPath, "Ground Presets");
        private static readonly Regex ValidName = new(@"\A[A-Za-z0-9][A-Za-z0-9 _-]{0,31}\z");
        private static readonly (string Name, ProfileField[] Fields)[] Groups = GroundHandlingProfile.TuningGroups
            .Select(group => (group.Name, group.Fields.Select(name => new ProfileField(name)).ToArray())).ToArray();

        [Serializable]
        private sealed class PresetFile
        {
            public int version;
            public GroundHandlingProfile profile;
        }

        private sealed class ProfileField
        {
            internal readonly FieldInfo Field;
            internal readonly string Label;
            internal readonly float Min, Max, Step;

            internal ProfileField(string name)
            {
                Field = typeof(GroundHandlingProfile).GetField(name);
                Label = Regex.Replace(name, "(?<=[a-z])(?=[A-Z])", " ");
                float value = Read(GroundHandlingProfile.Club());
                float magnitude = Mathf.Abs(value);
                (Min, Max, Step) = name switch
                {
                    nameof(GroundHandlingProfile.CenterOfMassX) or nameof(GroundHandlingProfile.CenterOfMassZ) => (-.25f, .25f, .01f),
                    nameof(GroundHandlingProfile.CenterOfMassY) => (-.30f, 1.08f, .02f),
                    nameof(GroundHandlingProfile.LiftOffYawGain) => (0f, 600f, 15f),
                    nameof(GroundHandlingProfile.RearDownforce) => (0f, .40f, .01f),
                    nameof(GroundHandlingProfile.LateralSlipFalloff) or nameof(GroundHandlingProfile.RearLateralSlipFalloff) => (0f, .35f, .01f),
                    nameof(GroundHandlingProfile.MinContactNormalDot) or nameof(GroundHandlingProfile.MaxAntiRollLoadFraction) => (0f, 1f, .025f),
                    nameof(GroundHandlingProfile.SpringRate) or nameof(GroundHandlingProfile.Downforce) or
                    nameof(GroundHandlingProfile.FullRollSupportLoad) or nameof(GroundHandlingProfile.ReferenceTireLoad)
                        => (value * .10f, value * 3f, magnitude * .025f),
                    nameof(GroundHandlingProfile.GripAtReferenceLoad) or nameof(GroundHandlingProfile.GripLoadSensitivity) or
                    nameof(GroundHandlingProfile.MinLoadGripMultiplier) or nameof(GroundHandlingProfile.MaxLoadGripMultiplier) or
                    nameof(GroundHandlingProfile.LateralForceScale) => (value * .25f, value * 10f, magnitude * .05f),
                    _ when value < 0f => (value * 3f, value * .25f, magnitude * .05f),
                    _ => (value * .25f, value * 3f, magnitude * .05f)
                };
            }

            internal float Read(GroundHandlingProfile profile) => (float)Field.GetValue(profile);
            internal bool IsInRange(GroundHandlingProfile profile)
            {
                float value = Read(profile);
                return value >= Min && value <= Max;
            }
        }

        private readonly GroundSession session;
        private GroundHandlingProfile profile;
        private string[] saved = Array.Empty<string>();
        private int selectedFile, group;
        private Vector2 scroll;
        private string name = "";
        private string status;

        internal bool CapturesKeyboard { get; private set; }

        internal GroundProfileEditor(GroundSession session)
        {
            this.session = session;
            profile = session.Player.CopyProfile();
            RefreshFiles();
        }

        internal bool Draw()
        {
            Rect panel = new(20f, 100f, 404f, 345f);
            Panel(panel, strong: true);
            float x = panel.x + 12f;
            float y = panel.y + 9f;
            DrawText(new Rect(x, y, 255f, 24f), "LIVE HANDLING", 15, Amber, title: true);
            if (Button(new Rect(x + 296f, y, 84f, 26f), "Close"))
                return false;

            if (Button(new Rect(x, y + 33f, 33f, 26f), "<"))
                ChangeGroup(-1);
            if (Button(new Rect(x + 160f, y + 33f, 33f, 26f), ">"))
                ChangeGroup(1);
            DrawText(new Rect(x + 37f, y + 33f, 119f, 26f), Groups[group].Name, 16, Ivory, TextAnchor.MiddleCenter);
            if (Button(new Rect(x + 268f, y + 33f, 112f, 26f), "Reset profile"))
            {
                Apply(session.DefaultProfile());
                status = "Restored this drive's preset";
            }

            ProfileField[] fields = Groups[group].Fields;
            scroll = GUI.BeginScrollView(new Rect(x, y + 66f, 380f, 157f), scroll,
                new Rect(0f, 0f, 360f, fields.Length * 26f));
            for (int i = 0; i < fields.Length; i++)
                DrawField(fields[i], i * 26f);
            GUI.EndScrollView();

            Rect nameBox = new(x, y + 230f, 245f, 26f);
            Fill(nameBox, new Color(.24f, .16f, .08f));
            GUI.SetNextControlName(NameControl);
            name = GUI.TextField(nameBox, name, 32);
            if (string.IsNullOrEmpty(name) && GUI.GetNameOfFocusedControl() != NameControl)
                DrawText(new Rect(x + 6f, nameBox.y, 229f, 26f), "Preset name", 14, Muted);
            if (Button(new Rect(x + 253f, y + 230f, 127f, 26f), "Save preset"))
            {
                GUI.FocusControl(null);
                Save();
            }

            bool enabled = GUI.enabled;
            GUI.enabled = enabled && saved.Length > 1;
            if (Button(new Rect(x, y + 263f, 33f, 26f), "<"))
                selectedFile = (selectedFile + saved.Length - 1) % saved.Length;
            if (Button(new Rect(x + 212f, y + 263f, 33f, 26f), ">"))
                selectedFile = (selectedFile + 1) % saved.Length;
            DrawText(new Rect(x + 39f, y + 263f, 167f, 26f), saved.Length == 0 ? "No saved presets" : saved[selectedFile],
                16, Ivory, TextAnchor.MiddleCenter);
            GUI.enabled = enabled && saved.Length > 0;
            if (Button(new Rect(x + 253f, y + 263f, 127f, 26f), "Load preset"))
            {
                GUI.FocusControl(null);
                Load();
            }
            GUI.enabled = enabled;
            DrawText(new Rect(x, y + 300f, 380f, 19f), status, 14, Muted);
            DrawScanlines(panel);
            CapturesKeyboard = GUI.GetNameOfFocusedControl() == NameControl;
            return true;
        }

        private void ChangeGroup(int direction)
        {
            group = (group + direction + Groups.Length) % Groups.Length;
            scroll = Vector2.zero;
        }

        private void DrawField(ProfileField field, float y)
        {
            float value = field.Read(profile);
            DrawText(new Rect(3f, y, 211f, 24f), field.Label, 14, Ivory);
            DrawText(new Rect(215f, y, 72f, 24f), $"{value:0.####}", 14, Ivory, TextAnchor.MiddleRight);
            int direction = 0;
            if (Button(new Rect(295f, y + 1f, 30f, 22f), "-")) direction = -1;
            if (Button(new Rect(329f, y + 1f, 30f, 22f), "+")) direction = 1;
            if (direction == 0)
                return;

            GUI.FocusControl(null);
            GroundHandlingProfile next = profile.Copy();
            field.Field.SetValue(next, Mathf.Clamp(value + direction * field.Step, field.Min, field.Max));
            if (RangesAreOrdered(next))
            {
                Apply(next);
                status = null;
            }
            else
                status = "Adjust the paired limit first";
        }

        private void Apply(GroundHandlingProfile next)
        {
            session.Player.SetProfile(next);
            profile = next;
        }

        private static bool RangesAreOrdered(GroundHandlingProfile p) =>
            p.ResetSuspensionLength <= p.SuspensionTravel && p.MinLoadGripMultiplier <= p.MaxLoadGripMultiplier &&
            p.LateralSlipFalloffStartDegrees < p.LateralSlipFalloffEndDegrees &&
            p.SteeringLockFadeStartSpeed < p.SteeringLockFadeEndSpeed && p.SteeringRateFadeStartSpeed < p.SteeringRateFadeEndSpeed &&
            (!p.UseSteeringLockTable || (p.SteeringLockAt50Kph >= p.SteeringLockAt100Kph && p.SteeringLockAt100Kph >= p.SteeringLockAt150Kph)) &&
            p.IdleRpm < p.MaxEngineRpm && p.DownshiftRpm < p.UpshiftRpm &&
            p.TorqueRiseStartRpm < p.TorqueRiseEndRpm && p.TorqueFalloffStartRpm < p.TorqueFalloffEndRpm &&
            p.ForwardTorqueRiseStartRpm < p.ForwardTorqueRiseEndRpm &&
            p.ForwardLimiterStartRpm < p.ForwardLimiterEndRpm && p.ReverseLimiterStartRpm < p.ReverseLimiterEndRpm;

        private static string PresetPath(string presetName) => Path.Combine(DirectoryPath, FilePrefix + presetName + ".json");

        private void RefreshFiles(string selected = null)
        {
            try
            {
                saved = Directory.Exists(DirectoryPath)
                    ? Directory.EnumerateFiles(DirectoryPath, FilePrefix + "*.json")
                        .Select(path => Path.GetFileNameWithoutExtension(path).Substring(FilePrefix.Length))
                        .Where(file => ValidName.IsMatch(file) && file == file.Trim())
                        .OrderBy(file => file, StringComparer.OrdinalIgnoreCase).ToArray()
                    : Array.Empty<string>();
                selectedFile = Mathf.Max(0, Array.IndexOf(saved, selected));
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                status = "Could not list Ground Presets";
                Debug.LogWarning($"Ground presets could not be listed: {error.Message}");
            }
        }

        private void Save()
        {
            name = name.Trim();
            if (!ValidName.IsMatch(name))
            {
                status = "Use letters, digits, spaces, - or _";
                return;
            }

            string path = PresetPath(name);
            string pending = Path.Combine(DirectoryPath, Guid.NewGuid().ToString("N") + ".pending");
            try
            {
                Directory.CreateDirectory(DirectoryPath);
                if (File.Exists(path))
                {
                    status = "Name already used. Choose a new name.";
                    return;
                }

                File.WriteAllText(pending, JsonUtility.ToJson(new PresetFile { version = 1, profile = profile }, true));
                File.Move(pending, path);
                status = $"Saved {name}";
                RefreshFiles(name);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                status = "Could not save preset";
                Debug.LogWarning($"Ground preset could not be saved: {error.Message}");
                try { File.Delete(pending); }
                catch (Exception cleanup) when (cleanup is IOException || cleanup is UnauthorizedAccessException) { }
            }
        }

        private void Load()
        {
            string selected = saved[selectedFile];
            try
            {
                var preset = new PresetFile { profile = GroundHandlingProfile.Club() };
                JsonUtility.FromJsonOverwrite(File.ReadAllText(PresetPath(selected)), preset);
                if (preset.version != 1 || preset.profile == null || !RangesAreOrdered(preset.profile) ||
                    Groups.Any(category => category.Fields.Any(field => !field.IsInRange(preset.profile))))
                {
                    status = "Invalid preset or unsupported values";
                    return;
                }

                Apply(preset.profile);
                name = selected;
                status = $"Loaded {selected}";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                status = "Could not load preset";
                Debug.LogWarning($"Ground preset could not be loaded: {error.Message}");
            }
        }
    }
}
