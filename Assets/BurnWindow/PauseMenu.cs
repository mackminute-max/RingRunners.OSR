using UnityEngine;
using UnityEngine.SceneManagement;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    /// <summary>
    /// Start / F1 menu for the Ground front end. In a race: Resume, Restart, Free look, Settings, Controls,
    /// Dev tools and Quit to main menu. On the main menu it is the Options screen. The old DevPanel still
    /// draws the handling sliders when Dev tools opens them, and still runs everything in legacy smoke runs.
    /// </summary>
    [DefaultExecutionOrder(-999)]
    internal sealed class PauseMenu : MonoBehaviour
    {
        private enum Section { Resume, Restart, FreeLook, Settings, Controls, DevTools, Quit, Close }

        private const string CarTuningLabel = "Car handling tuning";
        private const string MotorcycleTuningLabel = "Motorcycle handling tuning";
        private const string DeleteLabel = "Delete saved game";

        private static PauseMenu instance;

        internal static bool IsOpen => instance != null && instance.open;
        internal static bool Blocks => instance != null && (instance.open || instance.toggleFrame == Time.frameCount);
        internal static bool FreeLookActive => instance != null && instance.freeLook != null;
        internal static FreeLookCamera FreeLook => instance?.freeLook;
        internal static bool InPage => instance != null && instance.inPage;
        internal static string SectionName => instance?.CurrentSection.ToString();
        internal static int SectionIndex(string name) => instance == null ? -1 : instance.sectionKinds.FindIndex(s => s.ToString() == name);
        internal static int PageRowIndex(string label) => instance == null ? -1 : instance.page.IndexOf(label);
        internal static int SelectedSection => instance == null ? -1 : instance.sections.Row;
        internal static bool DeleteArmed => instance != null && instance.confirmingDelete;

        private readonly MenuList sections = new();
        private readonly System.Collections.Generic.List<Section> sectionKinds = new();
        private readonly MenuList page = new();
        private bool open;
        private bool inPage;
        private int toggleFrame = -1;
        private float resumeScale = 1f;
        private bool resumeAudioPause;
        private bool menuScene;
        private IRacePauseActions race;
        private FreeLookCamera freeLook;
        private bool confirmingDelete;
        private string status;

        private Section CurrentSection => sectionKinds.Count == 0 ? Section.Close : sectionKinds[Mathf.Clamp(sections.Row, 0, sectionKinds.Count - 1)];

        private void Awake()
        {
            instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

        // A scene change (quit, proving ground, delete saves) always leaves the game running.
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (freeLook != null)
                freeLook.End();
            freeLook = null;
            if (!open)
                return;
            open = false;
            Time.timeScale = resumeScale;
            AudioListener.pause = resumeAudioPause;
            DevPanel.SaveNow();
        }

        internal static void OpenOptions() => instance?.Open();

        private void Open()
        {
            if (open)
                return;
            toggleFrame = Time.frameCount;
            menuScene = SceneManager.GetActiveScene().name == TrialCourses.Menu;
            race = null;
            if (!menuScene)
                foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                    if (behaviour is IRacePauseActions actions)
                    {
                        race = actions;
                        break;
                    }
            resumeScale = Time.timeScale;
            resumeAudioPause = AudioListener.pause;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            open = true;
            inPage = false;
            confirmingDelete = false;
            status = null;
            sections.Row = 0;
            Rebuild();
        }

        private void Close()
        {
            if (freeLook != null)
                ExitFreeLook();
            toggleFrame = Time.frameCount;
            open = false;
            inPage = false;
            confirmingDelete = false;
            Time.timeScale = resumeScale;
            AudioListener.pause = resumeAudioPause;
            DevPanel.SaveNow();
        }

        private void Update()
        {
            if (FrontEnd.Legacy)
                return;
            if (freeLook != null)
            {
                if (FrontEnd.Back || FrontEnd.PausePressed)
                    ExitFreeLook();
                return;
            }
            if (DevPanel.PanelBlocks)
                return;
            if (!open)
            {
                if (FrontEnd.PausePressed)
                    Open();
                return;
            }
            if (FrontEnd.PausePressed)
            {
                Close();
                return;
            }

            if (inPage)
            {
                if (FrontEnd.Back)
                {
                    inPage = false;
                    confirmingDelete = false;
                    return;
                }
                int before = page.Row;
                if (page.Update() || page.Row != before)
                    AfterPageInput(before);
                return;
            }

            if (FrontEnd.Back)
            {
                Close();
                return;
            }
            int previous = sections.Row;
            sections.Update();
            if (sections.Row != previous && open && !inPage)
            {
                status = null;
                Rebuild();
            }
        }

        private void AfterPageInput(int previousRow)
        {
            if (page.Row != previousRow)
            {
                confirmingDelete = false;
                status = null;
            }
            if (open)
                Rebuild();
        }

        private void Rebuild()
        {
            BuildSections();
            BuildPage();
        }

        private void BuildSections()
        {
            int row = sections.Row;
            sections.Clear();
            sectionKinds.Clear();
            void Add(Section kind, string label, System.Action select, bool enabled = true, bool opens = false)
            {
                sectionKinds.Add(kind);
                sections.Add(label, select, enabled: enabled).Opens = opens;
            }

            if (!menuScene)
            {
                Add(Section.Resume, "Resume", Close);
                string restart = SceneManager.GetActiveScene().name switch
                {
                    TrialCourses.VesperDome => "Return to plaza",
                    TrialCourses.ProvingGround => "Reset to start",
                    _ => "Restart race"
                };
                Add(Section.Restart, restart, Restart, race != null && race.CanRestart);
                Add(Section.FreeLook, "Free look", EnterFreeLook);
            }
            Add(Section.Settings, "Settings", OpenPage, opens: true);
            Add(Section.Controls, "Controls", OpenPage, opens: true);
            Add(Section.DevTools, "Dev tools", OpenPage, opens: true);
            if (menuScene)
                Add(Section.Close, "Back to main menu", Close);
            else
                Add(Section.Quit, "Quit to main menu", Quit, race != null && TrialInput.HasMenu);
            sections.Row = row;
            sections.Clamp();
        }

        private void OpenPage()
        {
            if (page.Items.Count == 0)
                return;
            inPage = true;
            page.Row = 0;
            confirmingDelete = false;
            status = null;
        }

        private void Restart()
        {
            IRacePauseActions actions = race;
            Close();
            actions?.RestartRace();
        }

        private void Quit()
        {
            IRacePauseActions actions = race;
            Close();
            actions?.ReturnToRacingHub();
        }

        private void EnterFreeLook()
        {
            freeLook = FreeLookCamera.Begin();
        }

        private void ExitFreeLook()
        {
            if (freeLook != null)
                freeLook.End();
            freeLook = null;
            toggleFrame = Time.frameCount;
        }

        private void BuildPage()
        {
            int row = page.Row;
            page.Clear();
            switch (CurrentSection)
            {
                case Section.Settings: BuildSettings(); break;
                case Section.DevTools: BuildDevTools(); break;
            }
            page.Row = row;
            page.Clamp();
        }

        private static string OnOff(bool value) => value ? "On" : "Off";

        private void BuildSettings()
        {
            ControllerTuning settings = DevPanel.Settings;
            page.Add("Display", value: settings.Windowed ? "Windowed" : "Fullscreen", change: _ =>
            {
                settings.Windowed = !settings.Windowed;
                DevPanel.ApplyDisplayNow();
                DevPanel.MarkChanged();
            });
            page.Add("Anti-aliasing", value: Smoothing.Name(settings.AntiAliasing), change: direction =>
            {
                settings.AntiAliasing = Smoothing.Next(settings.AntiAliasing, direction);
                Smoothing.Apply();
                DevPanel.MarkChanged();
            });
            page.Add("Field of view", value: $"{settings.FieldOfView} deg", change: direction =>
            {
                settings.FieldOfView += direction * 5;
                DevPanel.MarkChanged();
            });
            page.Add("Speed widening", value: GroundSpeedFx.Boosts[settings.SpeedWidening].Name, change: direction =>
            {
                settings.SpeedWidening = (settings.SpeedWidening + direction + GroundSpeedFx.Boosts.Length) % GroundSpeedFx.Boosts.Length;
                DevPanel.MarkChanged();
            });
            page.Add("Scanlines", value: settings.ReducedEffects ? "Reduced" : "Standard", change: _ =>
            {
                settings.ReducedEffects = !settings.ReducedEffects;
                DevPanel.MarkChanged();
            });
            page.Add("Master volume", value: $"{settings.MasterVolume:P0}", change: direction =>
                DevPanel.SetVolume(settings.MasterVolume + direction * .05f));
            page.Add("Stability assist", value: settings.GroundAssist.ToString(), change: direction =>
            {
                int next = ((int)settings.GroundAssist + direction + 3) % 3;
                settings.GroundAssist = (GroundStabilityAssist)next;
                DevPanel.MarkChanged();
            });
            page.Add("Trigger resistance", value: OnOff(settings.AdaptiveTriggers), change: _ =>
            {
                settings.AdaptiveTriggers = !settings.AdaptiveTriggers;
                DevPanel.MarkChanged();
            });
            page.Add("Controller rumble", value: OnOff(settings.FlightRumble), change: _ =>
            {
                settings.FlightRumble = !settings.FlightRumble;
                DevPanel.MarkChanged();
            });
            MenuItem delete = page.Add(DeleteLabel, DeleteSaves);
            delete.Danger = true;
            delete.Value = confirmingDelete ? "PRESS AGAIN" : null;
        }

        // Two presses: the first arms the row, the second erases. Moving off the row disarms it.
        private void DeleteSaves()
        {
            if (!confirmingDelete)
            {
                confirmingDelete = true;
                status = "Erases championships, garage, records, ghosts and settings. Select again to confirm.";
                return;
            }
            confirmingDelete = false;
            if (!DevPanel.DeleteAllSaves())
            {
                status = "Saves could not be deleted. Close other copies of the game and try again.";
                return;
            }
            TitanHub.ResetSelection();
            RacingMenu.ResetSelection();
            Close();
            TrialInput.OpenMenu();
        }

        private void BuildDevTools()
        {
            ControllerTuning settings = DevPanel.Settings;
            page.Add("Handling preset", value: GroundHandlingProfile.PresetName(settings.GroundPreset),
                change: _ => DevPanel.CycleGroundPreset());
            page.Add("Gravity", value: GroundSession.GravityName(settings.GroundGravity),
                change: _ => DevPanel.CycleGroundGravity());
            page.Add("Telemetry overlay", value: OnOff(DevPanel.Telemetry), change: _ => DevPanel.Telemetry = !DevPanel.Telemetry);
            if (GroundSession.Active?.Player != null)
                page.Add("Live profile editor", () =>
                {
                    Close();
                    DevPanel.OpenProfileEditor();
                });
            page.Add(CarTuningLabel, () => DevPanel.OpenTuning(motorcycle: false)).Opens = true;
            page.Add(MotorcycleTuningLabel, () => DevPanel.OpenTuning(motorcycle: true)).Opens = true;
            page.Add("Export all tunings", () =>
            {
                DevPanel.ExportAll(out string message, out string path);
                status = path == null ? message : $"{message}  {path}";
            });
            page.Add("Proving ground", () =>
            {
                Close();
                RaceLaunch.Load(TrialCourses.ProvingGround, RaceMode.TimeTrial);
            }, enabled: DevPanel.CanOpenProvingGround);
        }

        private void OnGUI()
        {
            if (!open || freeLook != null || DevPanel.TuningOpen)
                return;
            int previousDepth = GUI.depth;
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.depth = -90;
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 650f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            Draw(width, height);
            GUI.depth = previousDepth;
            GUI.matrix = previousMatrix;
        }

        private void Draw(float width, float height)
        {
            RetroConsole.Fill(new Rect(0, 0, width, height), menuScene ? FrontEnd.Ink : new Color(0f, 0f, 0f, .72f));
            float x = (width - 1010f) * .5f;
            float y = (height - 560f) * .5f;

            Title(new Rect(x, y, 600, 46), menuScene ? "OPTIONS" : "PAUSED", 36, RetroConsole.Ivory);
            string subtitle = menuScene ? "SETTINGS  /  CONTROLS  /  DEV TOOLS" : SceneTitle();
            Label(new Rect(x, y + 48, 600, 24), subtitle, 16, RetroConsole.Amber);
            RetroConsole.Fill(new Rect(x, y + 82, 1010, 2), RetroConsole.Amber);

            // Left: sections.
            float listY = y + 104;
            if (sections.Draw(x, listY, 300, 44, 52, !inPage, 19) && open)
                Rebuild();

            // Right: the highlighted section's page.
            var panel = new Rect(x + 330, listY, 680, 400);
            RetroConsole.Panel(panel, strong: inPage);
            DrawPage(panel);

            RetroConsole.Fill(new Rect(x, y + 528, 1010, 1), FrontEnd.Edge);
            string prompts = FrontEnd.Prompts(inPage) + (FrontEnd.UsingPad ? "     OPTIONS  CLOSE" : "     F1  CLOSE");
            Label(new Rect(x, y + 534, 1010, 24), prompts, 15, RetroConsole.Ivory);
            RetroConsole.DrawScanlines(new Rect(0, 0, width, height));
        }

        private static string SceneTitle() => SceneManager.GetActiveScene().name switch
        {
            TrialCourses.VesperDome => "FREE ROAM  /  " + VesperCity.Name.ToUpperInvariant(),
            TrialCourses.ProvingGround => "DEV TOOLS  /  PROVING GROUND",
            _ => GroundLayout.Get(TitanHub.GroundCourseIndex).Name.ToUpperInvariant()
        };

        private void DrawPage(Rect panel)
        {
            float x = panel.x + 22;
            float y = panel.y + 18;
            float w = panel.width - 44;
            switch (CurrentSection)
            {
                case Section.Resume:
                    FrontEnd.Heading(x, y, w, "RESUME");
                    FrontEnd.Line(x, y + 44, w, "Back to the action.");
                    break;
                case Section.Restart:
                    FrontEnd.Heading(x, y, w, "RESTART");
                    FrontEnd.Line(x, y + 44, w, race != null && race.CanRestart ? "Start this session again from the grid." :
                        "This round's result is already recorded.");
                    break;
                case Section.FreeLook:
                    FrontEnd.Heading(x, y, w, "FREE LOOK");
                    FrontEnd.Line(x, y + 44, w, "Fly a free camera around the frozen scene to inspect cars and track.");
                    FrontEnd.Line(x, y + 84, w, "Left stick  Move          WASD", 16, RetroConsole.Amber);
                    FrontEnd.Line(x, y + 110, w, "Right stick  Look         Mouse", 16, RetroConsole.Amber);
                    FrontEnd.Line(x, y + 136, w, "R2 / L2  Up / down         E / Q", 16, RetroConsole.Amber);
                    FrontEnd.Line(x, y + 162, w, "R1 fast   L1 slow           Shift / Ctrl", 16, RetroConsole.Amber);
                    FrontEnd.Line(x, y + 188, w, "D-pad  Speed               Mouse wheel", 16, RetroConsole.Amber);
                    FrontEnd.Line(x, y + 214, w, "Cross  Reset view         R", 16, RetroConsole.Amber);
                    FrontEnd.Line(x, y + 240, w, "Triangle  Hide help       H", 16, RetroConsole.Amber);
                    FrontEnd.Line(x, y + 266, w, "Circle  Back to pause     Esc", 16, RetroConsole.Amber);
                    break;
                case Section.Settings:
                case Section.DevTools:
                    float step = page.Items.Count > 8 ? 34f : 44f;
                    if (page.Draw(x, y, w, step - 5f, step, inPage, page.Items.Count > 8 ? 16 : 17) && open)
                        Rebuild();
                    float noteY = y + page.Items.Count * step + 4;
                    if (status != null)
                        Label(new Rect(x, noteY, w, 40), status, 15, confirmingDelete ? FrontEnd.Warning : RetroConsole.Amber);
                    else if (inPage && page.Current?.Label == "Anti-aliasing")
                        Label(new Rect(x, noteY, w, 24), AntiAliasingNote(DevPanel.Settings.AntiAliasing), 15, RetroConsole.Ivory);
                    else if (CurrentSection == Section.DevTools)
                        Label(new Rect(x, noteY, w, 24), "Handling preset and gravity apply at the next track load.", 15, RetroConsole.Ivory);
                    else if (!inPage)
                        Label(new Rect(x, noteY, w, 24), "Select to change settings.", 15, RetroConsole.Ivory);
                    break;
                case Section.Controls:
                    DrawControls(x, y, w);
                    break;
                case Section.Quit:
                case Section.Close:
                    FrontEnd.Heading(x, y, w, menuScene ? "MAIN MENU" : "QUIT TO MAIN MENU");
                    FrontEnd.Line(x, y + 44, w, menuScene ? "Close options." :
                        "Leave this session. Championship rounds can be resumed from Career.");
                    if (race?.ResultMessage is string message)
                        Label(new Rect(x, y + 80, w, 24), message, 15, FrontEnd.Warning);
                    break;
            }
        }

        private static string AntiAliasingNote(AntiAliasingMode mode) => mode switch
        {
            AntiAliasingMode.Off => "No edge smoothing. Fastest, with visible jaggies.",
            AntiAliasingMode.Msaa2 or AntiAliasingMode.Msaa4 or AntiAliasingMode.Msaa8 =>
                "Multisample: clean geometry edges. Higher counts cost more.",
            AntiAliasingMode.Fxaa => "Fast post-process blur of edges. Cheapest, slightly soft.",
            AntiAliasingMode.Smaa => "Sharper post-process edge smoothing than FXAA.",
            _ => "Temporal: smoothest in motion and on thin lines; can ghost at speed."
        };

        private static void DrawControls(float x, float y, float w)
        {
            FrontEnd.Heading(x, y, w, "DRIVING", 18);
            (string Action, string Pad, string Keys)[] rows =
            {
                ("Steer", "Left stick", "A / D"),
                ("Throttle", "R2", "W"),
                ("Brake / reverse", "L2", "S"),
                ("Handbrake", "R1", "Space"),
                ("Camera view", "Triangle", "C"),
                ("Telemetry", "", "F4"),
                ("Pause", "Options", "F1"),
                ("Motorcycle tuck / sit back", "Right stick", "Up / Down")
            };
            Label(new Rect(x + 290, y + 34, 160, 22), "CONTROLLER", 14, RetroConsole.Amber);
            Label(new Rect(x + 460, y + 34, 160, 22), "KEYBOARD", 14, RetroConsole.Amber);
            for (int i = 0; i < rows.Length; i++)
            {
                float rowY = y + 60 + i * 30;
                Label(new Rect(x, rowY, 280, 26), rows[i].Action, 16, RetroConsole.Ivory);
                Label(new Rect(x + 290, rowY, 160, 26), rows[i].Pad, 16, RetroConsole.Ivory);
                Label(new Rect(x + 460, rowY, 170, 26), rows[i].Keys, 16, RetroConsole.Ivory);
            }
            Label(new Rect(x, y + 60 + rows.Length * 30 + 10, w, 24),
                "L2 reverses from rest. R2 brakes while reversing.", 15, RetroConsole.Amber);
        }
    }
}
