using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace BurnWindow
{
    internal sealed class TrialVerification : MonoBehaviour
    {
        internal static readonly string[] Arguments = Environment.GetCommandLineArgs();
        private static string folder;
        private static bool started;
        private static bool returningFromSolo;
        private static Gamepad stockChampionshipPad;
        private bool orbitalFeedbackFailed;

        internal static string Folder
        {
            get
            {
                if (folder != null)
                    return folder;

                int index = Array.IndexOf(Arguments, "-trial-verification-folder");
                if (index >= 0 && index + 1 < Arguments.Length)
                    folder = Arguments[index + 1];
                else if (Has("-blackshore-smoke") || Has("-red-meridian-smoke") || Has("-trial-menu-smoke") ||
                         Has("-blackshore-arcade-smoke") || Has("-red-meridian-arcade-smoke") || TitanVerification.Active ||
                         Has("-titan-modified-smoke") || Has("-orbital-championship-smoke") || CombinedVerification.Active ||
                         TitanVerification.AntigravityActive || GroundChampionshipSmoke ||
                         Has("-orbital-cup-smoke") || Has("-orbital-modified-smoke") ||
                         Has("-titan-impact-smoke") || Has("-orbital-impact-smoke") || Has("-titan-solo-smoke") || Has("-orbital-solo-smoke") ||
                         HoverSmoke || GroundSmoke || GroundHandlingSmoke || GroundSlideSmoke || GroundClassSmoke ||
                         GroundArcadeSmoke || DunehammerDrive || CitySmoke || ProvingGroundSmoke || Has(FrontEnd.SmokeFlag))
                    folder = Path.Combine(Path.GetTempPath(), "BurnWindowVerification", Guid.NewGuid().ToString("N"));
                return folder;
            }
        }

        internal static bool Has(string flag) => Array.IndexOf(Arguments, flag) >= 0;

        // Some smoke runs return to the hub after Boot stops intercepting it.
        internal static bool Active => Has("-trial-verification-folder") || Has("-legacy-profile-for-verification") ||
            Has("-legacy-motorcycle-turning-fixture") || Has("-titan-alt-lines") || Has("-arcade-difficulty") ||
            Has("-kestrel-easy") || Has("-kestrel-hard") || MotorcycleDynamicsSmoke || Array.Exists(Arguments, argument =>
                argument.StartsWith("-", StringComparison.Ordinal) && argument.EndsWith("-smoke", StringComparison.Ordinal)) ||
            Folder != null;

        internal static bool KestrelSmoke => Has("-kestrel-trial-smoke") || Has("-kestrel-arcade-smoke");
        internal static bool SwitchyardSmoke => Has("-switchyard-trial-smoke") || Has("-switchyard-arcade-smoke");
        internal static bool HoverSmoke => KestrelSmoke || SwitchyardSmoke || Has("-breakwater-trial-smoke") || Has("-breakwater-arcade-smoke");

        internal static bool CitySmoke => Has("-vesper-city-smoke") || Has("-vesper-bike-smoke");
        internal static bool ProvingGroundSmoke => Has("-proving-ground-smoke");
        // Ground physics smoke runs, on Ringward Dome.
        internal static bool GroundRollSmoke => Has("-ground-roll-smoke");
        internal static bool MotorcycleDynamicsSmoke => Has("-ground-bike-dynamics");
        internal static bool MotorcycleSmoke => Has("-ground-bike-smoke") || MotorcycleDynamicsSmoke;
        internal static bool GroundSmoke => !returningFromSolo && (Has("-ground-trial-smoke") || GroundRollSmoke || MotorcycleSmoke);
        internal static bool GroundHandlingSmoke => Has("-ground-handling-smoke");
        internal static bool GroundSlideSmoke => Has("-ground-slide-smoke");
        internal static bool GroundClassSmoke => Has("-ground-class-smoke") || BikeArcadeSmoke || WheelContactSmoke || RivalPaceSmoke ||
            CircuitSmoke;
        internal static bool CircuitSmoke => Has("-gp-circuits-smoke");
        internal static bool WheelContactSmoke => Has("-wheel-contact-smoke");
        internal static bool RivalPaceSmoke => Has("-rival-pace-smoke");
        internal static bool BikeArcadeSmoke => Has("-bike-arcade-smoke");
        internal static bool GroundArcadeSmoke => DomeSmokeCourse >= 0;
        // Arcade races on the domed circuits, which also check that the trackside kit loaded.
        internal static int DomeSmokeCourse => Has("-ringward-dome-smoke") ? GroundCourse.RingwardDomeIndex :
            Has("-kraken-dome-smoke") ? GroundCourse.KrakenIndex :
            Has("-dunehammer-smoke") ? OffroadCourse : -1;
        // Solo AI laps of an offroad course in the V-740R, with jump, surface and lap time checks.
        internal static bool DunehammerDrive => Has("-dunehammer-drive-smoke");
        // The offroad course the offroad checks run on: Dunehammer unless -offroad-course names another by its key
        // (selk-drop, ligeia-knot, hotei-ring, xanadu-traverse, belet-crossing).
        internal static int OffroadCourse
        {
            get
            {
                int at = Array.IndexOf(Arguments, "-offroad-course");
                if (at >= 0 && at + 1 < Arguments.Length)
                    for (int i = 0; i < GroundLayout.Count; i++)
                        if (GroundLayout.Get(i).Key == Arguments[at + 1])
                            return i;
                return GroundCourse.DunehammerIndex;
            }
        }
        internal static bool GroundChampionshipSmoke => Has("-ground-championship-smoke");

        internal static IEnumerator StartGroundRace(TitanHub hub)
        {
            yield return null;
            hub.SelectPage(TitanMode.ModifiedTrial, ChampionshipKind.Titan);
            var pad = InputSystem.AddDevice<Gamepad>();
            pad.MakeCurrent();
            yield return null;
            yield return PressButton(pad, GamepadButton.DpadLeft);
            if (TitanHub.Kind != ChampionshipKind.Ground)
            {
                Fail("Ground Time Trials could not be selected with the controller.");
                yield break;
            }
            if (MotorcycleSmoke || Has("-vesper-bike-smoke"))
            {
                yield return PressButton(pad, GamepadButton.DpadDown);
                yield return PressButton(pad, GamepadButton.South);
                if (!TitanHub.GroundMotorcycle)
                {
                    Fail("The motorcycle could not be selected with the controller.");
                    yield break;
                }
                yield return PressButton(pad, GamepadButton.DpadUp);
            }
            string destination = ProvingGroundSmoke ? TrialCourses.ProvingGround :
                CitySmoke ? TrialCourses.VesperDome : TrialCourses.GroundRace;
            if (ProvingGroundSmoke)
                yield return PressButton(pad, GamepadButton.DpadDown, 4);
            else if (CitySmoke)
                yield return PressButton(pad, GamepadButton.DpadDown, 2);
            else if (GroundArcadeSmoke)
            {
                RaceLaunch.SetDifficulty(destination, SmokeDifficulty());
                yield return PressButton(pad, GamepadButton.DpadDown, 3);
            }
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(destination);
            if (SceneManager.GetActiveScene().name != destination)
                Fail($"The Racing Hub did not launch {destination}.");
        }

        internal static IEnumerator StartHoverRace(TitanHub hub)
        {
            TitanMode page = Has("-breakwater-arcade-smoke") || Has("-kestrel-arcade-smoke") || Has("-switchyard-arcade-smoke") ? TitanMode.Cup : TitanMode.ModifiedTrial;
            yield return null;
            hub.SelectPage(page, ChampionshipKind.Titan);
            var pad = InputSystem.AddDevice<Gamepad>();
            pad.MakeCurrent();
            yield return null;
            yield return PressButton(pad, GamepadButton.DpadLeft, page == TitanMode.ModifiedTrial ? 2 : 1);
            if (TitanHub.Kind != ChampionshipKind.Antigravity)
            {
                Fail($"Antigravity could not be selected in the Racing Hub (selected {TitanHub.Kind}).");
                yield break;
            }
            if (KestrelSmoke || SwitchyardSmoke)
            {
                yield return PressButton(pad, GamepadButton.DpadDown);
                yield return PressButton(pad, GamepadButton.South, SwitchyardSmoke ? 2 : 1);
                yield return PressButton(pad, GamepadButton.DpadUp);
            }
            string scene = SwitchyardSmoke ? TrialCourses.Switchyard : KestrelSmoke ? TrialCourses.Kestrel : TrialCourses.Breakwater;
            if (Has("-kestrel-easy"))
                RaceLaunch.SetDifficulty(scene, ArcadeDifficulty.Easy);
            else if (Has("-kestrel-hard"))
                RaceLaunch.SetDifficulty(scene, ArcadeDifficulty.Hard);
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(scene);
            if (SceneManager.GetActiveScene().name != scene)
                Fail($"The Racing Hub did not launch {scene}.");
        }

        internal static IEnumerator StartStockChampionship(ChampionshipKind kind)
        {
            yield return null;
            bool ground = kind == ChampionshipKind.Ground;
            string label = ground ? "Ground" : "Anti-Grav";
            void FailChampionship(string message)
            {
                if (ground)
                    TitanVerification.FailGround(message);
                else
                    TitanVerification.FailAntigravity(message);
            }

            bool firstVisit = stockChampionshipPad == null;
            if (firstVisit)
            {
                stockChampionshipPad = InputSystem.AddDevice<Gamepad>();
                stockChampionshipPad.MakeCurrent();
                yield return PressButton(stockChampionshipPad, GamepadButton.DpadRight, ground ? 2 : 1);
            }
            else
            {
                // Loading the race can destroy the menu coroutine before it releases South.
                stockChampionshipPad.MakeCurrent();
                InputSystem.QueueStateEvent(stockChampionshipPad, new GamepadState());
                yield return null;
                yield return null;
            }

            if (TitanHub.Tab != TitanMode.Championship || TitanHub.Kind != kind)
            {
                FailChampionship($"The hub did not open the {label} championship.");
                yield break;
            }
            var store = new TitanSeasonStore(kind);
            TitanSeason season = store.Read();
            if (!season.HasSchedule || (firstVisit && season.round != 0) ||
                (ground && season.seasonLength != SeasonLengths.Short))
            {
                FailChampionship($"The smoke run needs a fresh {label} schedule.");
                yield break;
            }
            if (season.round == season.results.Length)
            {
                Debug.Log(ground ? "GROUND CHAMPIONSHIP SMOKE PASS" : "ANTIGRAV CHAMPIONSHIP SMOKE PASS");
                Application.Quit(0);
                yield break;
            }

            if (ground && firstVisit)
            {
                yield return PressButton(stockChampionshipPad, GamepadButton.DpadDown, 3);
                foreach (int length in new[] { SeasonLengths.Sprint, SeasonLengths.Standard, SeasonLengths.Short })
                {
                    yield return PressButton(stockChampionshipPad, GamepadButton.South);
                    season = store.Read();
                    if (season.seasonLength != length || season.results.Length != length ||
                        season.schedule?.Length != length || season.FinalRound != length - 1)
                    {
                        FailChampionship($"The hub did not save a {length}-round season and schedule.");
                        yield break;
                    }
                }
                yield return PressButton(stockChampionshipPad, GamepadButton.DpadUp, 3);
            }

            if (ground && season.round == 1)
            {
                int offerIndex = Array.FindIndex(season.RoundOffers, offer => offer.FinishReputation > 0);
                if (offerIndex < 0)
                {
                    FailChampionship("The between-race manufacturer offer was missing.");
                    yield break;
                }
                yield return PressButton(stockChampionshipPad, GamepadButton.DpadDown);
                yield return PressButton(stockChampionshipPad, GamepadButton.South);
                yield return PressButton(stockChampionshipPad, GamepadButton.DpadDown, offerIndex + 1);
                yield return PressButton(stockChampionshipPad, GamepadButton.South);
                if (store.Read().AcceptedOffer?.Id != season.RoundOffers[offerIndex].Id)
                {
                    FailChampionship("The hub did not save the selected between-race offer.");
                    yield break;
                }
                yield return PressButton(stockChampionshipPad, GamepadButton.South);
            }

            int route = season.schedule[season.round];
            string scene = ground ? GroundSeasonEvent.Courses[route].Scene : HoverCourse.Tracks[route].Scene;
            yield return PressButton(stockChampionshipPad, GamepadButton.South);
            yield return WaitForScene(scene);
            if (SceneManager.GetActiveScene().name != scene)
                FailChampionship($"The hub did not launch round {season.round + 1} at {scene}. " +
                    $"Active scene was {SceneManager.GetActiveScene().name}.");
        }

        private static int CircuitIndex(string flag)
        {
            int index = Array.IndexOf(Arguments, flag) + 1;
            return index > 0 && index < Arguments.Length && int.TryParse(Arguments[index], out int circuit) ?
                Mathf.Clamp(circuit, 0, 4) : 0;
        }

        internal static bool Boot()
        {
            if (returningFromSolo)
                return false;
            if (Has("-titan-solo-smoke"))
            {
                int route = TitanRoutes.TrackCount + CircuitIndex("-titan-solo-smoke");
                new TitanEvent(TitanMode.ModifiedTrial, route, default).Launch();
                return true;
            }
            if (Has("-orbital-solo-smoke"))
            {
                int route = OrbitalSeasonCourses.TrackCount + CircuitIndex("-orbital-solo-smoke");
                new OrbitalSeasonEvent(TitanMode.ModifiedTrial, route, new OrbitalRaceBuild(false, false, 0)).Launch();
                return true;
            }
            if (Has("-titan-circuit-smoke"))
            {
                int route = TitanRoutes.TrackCount + CircuitIndex("-titan-circuit-smoke");
                new TitanEvent(TitanMode.OpenRace, route, default).Launch(SmokeDifficulty());
                return true;
            }
            if (Has("-orbital-circuit-smoke"))
            {
                int route = OrbitalSeasonCourses.TrackCount + CircuitIndex("-orbital-circuit-smoke");
                new OrbitalSeasonEvent(TitanMode.OpenRace, route, new OrbitalRaceBuild(false, false, 0)).Launch(SmokeDifficulty());
                return true;
            }
            if (CombinedVerification.Active)
            {
                CombinedVerification.Begin();
                return true;
            }
            if (Has("-orbital-cup-smoke"))
            {
                CombinedVerification.BeginOrbitalCup();
                return true;
            }
            if (Has("-orbital-modified-smoke"))
            {
                new OrbitalSeasonEvent(TitanMode.ModifiedTrial, 0, new OrbitalRaceBuild(true, true, 0)).Launch();
                return true;
            }
            if (Has("-orbital-championship-smoke"))
            {
                OrbitalVerification.Begin();
                return true;
            }
            if (TitanVerification.Active)
            {
                TitanVerification.Begin();
                return true;
            }
            if (Has("-titan-modified-smoke") || Has("-orbital-championship-smoke") || CombinedVerification.Active ||
                         Has("-orbital-cup-smoke") || Has("-orbital-modified-smoke"))
            {
                new TitanEvent(TitanMode.ModifiedTrial, 3, new TitanBuild(true, true)).Launch();
                return true;
            }
            if (Has("-blackshore-arcade-smoke"))
            {
                RaceLaunch.Load(TrialCourses.Blackshore, RaceMode.Arcade, SmokeDifficulty());
                return true;
            }
            if (Has("-red-meridian-arcade-smoke"))
            {
                RaceLaunch.Load(TrialCourses.RedMeridian, RaceMode.Arcade, SmokeDifficulty());
                return true;
            }
            if (Has("-blackshore-smoke") || Has("-titan-impact-smoke"))
            {
                SceneManager.LoadScene(TrialCourses.Blackshore);
                return true;
            }
            if (Has("-red-meridian-smoke") || Has("-orbital-impact-smoke"))
            {
                SceneManager.LoadScene(TrialCourses.RedMeridian);
                return true;
            }
            if (Has("-trial-menu-smoke") && !started)
            {
                started = true;
                var runner = new GameObject("Trial Verification", typeof(TrialVerification));
                DontDestroyOnLoad(runner);
            }
            return false;
        }

        internal static IEnumerator CheckGateImpact(RaceGate gate, GateObstacles obstacles, CraftImpact impact,
            CraftImpactEffects effects, Action reset, bool orbital)
        {
            const float radius = 1.3f;
            Vector3 approach = gate.Normal * 20f;
            Vector3 right = gate.Orientation * Vector3.right;
            Vector3 edge = gate.Center + right * (gate.InnerHalfWidth + .20f);
            Vector3 rail = gate.Center + right * (orbital ? gate.Width * .5f + 10f : gate.Width * .62f);
            if (!gate.Crosses(gate.Center - approach, gate.Center + approach) ||
                gate.Crosses(edge - approach, edge + approach) ||
                obstacles.Sweep(gate.Center - approach, gate.Center + approach, radius, 1f, out _) ||
                !obstacles.Sweep(rail - approach, rail + approach, radius, 1f, out GateImpact light))
            {
                Fail("The rendered gate and timing opening did not agree with the physical frame.");
                yield break;
            }

            impact.HitGate(light, gate.Normal * light.Speed, orbital);
            if (impact.Condition <= 0 || impact.Crashed)
            {
                Fail("A moderate gate strike should cause damage without destroying the craft.");
                yield break;
            }
            yield return null;
            if (!obstacles.Sweep(rail - approach, rail + approach, radius, orbital ? .52f : .27f, out GateImpact heavy))
            {
                Fail("A high-speed sweep tunneled through the gate.");
                yield break;
            }

            impact.HitGate(heavy, gate.Normal * heavy.Speed, orbital);
            yield return null;
            yield return null;
            if (!impact.Crashed || impact.Condition != 100 || (orbital ? !effects.Exploded : effects.Exploded))
            {
                Fail("The crash did not distinguish an orbital explosion from a falling Titan wreck.");
                yield break;
            }

            if (!orbital && (effects.DetachedParts != 1 || !effects.WreckSmokeEmitting))
            {
                Fail("The falling Titan wreck did not shed a rotor pod and leave a smoke trail.");
                yield break;
            }

            float deadline = Time.realtimeSinceStartup + 7f;
            while (!effects.Exploded && Time.realtimeSinceStartup < deadline)
                yield return null;
            if (!effects.Exploded)
            {
                Fail("The falling wreck did not explode on the ground.");
                yield break;
            }

            if (effects.DetachedParts < 4 || effects.WreckSmokeEmitting)
            {
                Fail("The explosion did not scatter the craft's parts or stop adding to the falling smoke trail.");
                yield break;
            }

            reset();
            if (impact.Crashed || impact.Damage != 0 || effects.Exploded || effects.DetachedParts != 0 || effects.WreckSmokeEmitting)
            {
                Fail("Restart left collision damage or explosion state behind.");
                yield break;
            }

            if (!orbital)
            {
                if (!obstacles.Sweep(rail - approach, rail + approach, radius, .185f, out GateImpact extreme))
                {
                    Fail("An extreme impact tunneled through the gate.");
                    yield break;
                }
                impact.HitGate(extreme, gate.Normal * extreme.Speed, orbital);
                yield return null;
                yield return null;
                if (!impact.ImmediateExplosion || !effects.Exploded || effects.DetachedParts < 4)
                {
                    Fail("An extreme Titan crash did not explode in the air.");
                    yield break;
                }
            }

            Debug.Log($"{(orbital ? "ORBITAL" : "TITAN")} GATE IMPACT SMOKE PASS: aperture, damage, hull breakup, wreck smoke, and restart.");
            Application.Quit(0);
        }

        internal static IEnumerator CheckSoloReturn(ChampionshipKind kind)
        {
            returningFromSolo = true;
            Time.timeScale = 1f;
            var pad = InputSystem.AddDevice<Gamepad>();
            SceneManager.sceneLoaded += OnHubLoaded;
            yield return PressButton(pad, GamepadButton.South);
            yield return new WaitForSecondsRealtime(5f);
            SceneManager.sceneLoaded -= OnHubLoaded;
            Fail("Cross did not return a finished solo trial to the hub.");

            void OnHubLoaded(Scene scene, LoadSceneMode mode)
            {
                SceneManager.sceneLoaded -= OnHubLoaded;
                if (scene.name != TrialCourses.Menu || TitanHub.Tab != TitanMode.ModifiedTrial ||
                    TitanHub.Kind != kind || GameObject.Find("Racing hub") == null)
                {
                    Fail("The completed trial returned to the wrong hub page.");
                    return;
                }

                Debug.Log($"{kind} SOLO RETURN SMOKE PASS: Cross returned the finished trial to Time Trials.");
                Application.Quit(0);
            }
        }

        private static ArcadeDifficulty SmokeDifficulty()
        {
            int option = Array.IndexOf(Arguments, "-arcade-difficulty");
            if (option >= 0 && option + 1 < Arguments.Length &&
                Enum.TryParse(Arguments[option + 1], true, out ArcadeDifficulty difficulty) &&
                Enum.IsDefined(typeof(ArcadeDifficulty), difficulty))
                return difficulty;

            return ArcadeDifficulty.Normal;
        }

        private IEnumerator Start()
        {
            if (new TrialRecordStore(TrialCourses.BlackshoreRecord, Folder).Read() == null ||
                new TrialRecordStore(TrialCourses.RedMeridianRecord, Folder).Read() == null)
            {
                Fail("Could not reload both course records in a fresh session.");
                yield break;
            }

            if (InputSystem.LoadLayout("DualSenseGamepadHID") == null)
            {
                Fail("DualSense HID layout is unavailable.");
                yield break;
            }

            ControllerTuning initialTuning = ControllerTuning.Load();
            if (Has("-legacy-motorcycle-turning-fixture") &&
                (!Mathf.Approximately(initialTuning.MotorcycleHandling.Get(GroundChannel.LowSpeedTurning), 1.30f) ||
                 !Mathf.Approximately(initialTuning.MotorcycleHandling.Get(GroundChannel.HighSpeedTurning), 1.30f)))
            {
                Fail("The previous motorcycle Turning Strength did not migrate to both speed ranges.");
                yield break;
            }
            if (initialTuning.MasterVolume != 0f || AudioListener.volume != 0f)
            {
                Fail("The game did not start muted.");
                yield break;
            }
            if (initialTuning.blackshore.Deadzone(false) != StickTuning.DefaultDeadzone ||
                initialTuning.blackshore.Deadzone(true) != StickTuning.DefaultDeadzone ||
                initialTuning.redMeridian.Deadzone(false) != StickTuning.DefaultDeadzone ||
                initialTuning.redMeridian.Deadzone(true) != StickTuning.DefaultDeadzone)
            {
                Fail("An existing profile without deadzones did not inherit the original stick response.");
                yield break;
            }

            var pad = InputSystem.AddDevice<Gamepad>();
            if (GameObject.Find("Racing hub") == null || TitanHub.Tab != TitanMode.Championship)
            {
                Fail("The unified racing hub did not open at boot.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.Start);
            if (!DevPanel.BlocksControls || Time.timeScale != 0f)
            {
                Fail("Start did not open Options from the racing hub.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.Start);
            yield return PressButton(pad, GamepadButton.RightShoulder);
            yield return PressButton(pad, GamepadButton.DpadRight);
            if (TitanHub.Tab != TitanMode.ModifiedTrial || TitanHub.Kind != ChampionshipKind.Orbital)
            {
                Fail("The orbital trial page was not reachable through the new controller menu.");
                yield break;
            }

            var state = new GamepadState { leftStick = Vector2.down, rightStick = new Vector2(.6f, .75f), rightTrigger = .8f };
            InputSystem.QueueStateEvent(pad, state);
            yield return null;
            yield return null;
            if (TrialInput.Pad != pad || pad.leftStick.y.ReadValue() >= -.55f ||
                pad.rightStick.x.ReadValue() <= .4f || !Mathf.Approximately(TrialInput.ReadTriggerAxis(pad), .8f))
            {
                Fail("The controller input tests did not see both sticks and the trigger.");
                yield break;
            }

            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(TrialCourses.RedMeridian);
            if (SceneManager.GetActiveScene().name != TrialCourses.RedMeridian || GameObject.Find("Solid drifting debris") != null)
            {
                Fail("Stock Red Meridian was not available through the unified hub.");
                yield break;
            }

            yield return PressButton(pad, GamepadButton.Start);
            if (!DevPanel.BlocksControls || !AudioListener.pause || Time.timeScale != 0f)
            {
                Fail("Start did not pause orbital flight and open Options.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.Start);
            yield return VerifyOrbitalFeedback(pad);
            if (orbitalFeedbackFailed)
                yield break;

            yield return ChooseRaceOption(pad, DevPanel.ReturnToHubRow);
            yield return WaitForScene(TrialCourses.Menu);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(TrialCourses.Blackshore);
            if (SceneManager.GetActiveScene().name != TrialCourses.Blackshore)
            {
                Fail("Stock Blackshore was not available through the unified hub.");
                yield break;
            }

            var rotorAxes = new GamepadState
            {
                leftStick = new Vector2(.55f, .72f),
                rightStick = new Vector2(-.6f, .75f),
                rightTrigger = .84f
            }.WithButton(GamepadButton.South);
            InputSystem.QueueStateEvent(pad, rotorAxes);
            yield return null;
            yield return null;
            RotorcraftControls rotor = TrialInput.ReadRotorcraft(pad);
            if (rotor.Bank <= .4f || rotor.Pitch <= .55f || rotor.Yaw >= -.4f ||
                rotor.Climb <= .55f || !Mathf.Approximately(rotor.Power, .84f) || !rotor.Boost)
            {
                Fail("Blackshore gamepad controls did not read bank, pitch, yaw, climb, power, and Cross boost.");
                yield break;
            }

            var brake = new GamepadState { leftStick = Vector2.up, leftTrigger = .75f }
                .WithButton(GamepadButton.RightShoulder);
            InputSystem.QueueStateEvent(pad, brake);
            yield return null;
            yield return null;
            rotor = TrialInput.ReadRotorcraft(pad);
            if (rotor.Pitch <= .8f || !Mathf.Approximately(rotor.Power, -.75f) || rotor.Boost)
            {
                Fail("Blackshore did not keep pitch, L2 brake, and Cross boost independent.");
                yield break;
            }

            float expectedMaster = Mathf.Round(Mathf.Clamp01(initialTuning.MasterVolume - .05f) * 100f) / 100f;
            var initialAudio = DevPanel.Settings.BlackshoreAudio;
            if (!Mathf.Approximately(DevPanel.Settings.MasterVolume, initialTuning.MasterVolume) ||
                !Mathf.Approximately(AudioListener.volume, initialTuning.MasterVolume) ||
                initialAudio.Level(BlackshoreAudioChannel.Rotor) != 1f ||
                initialAudio.Level(BlackshoreAudioChannel.Wind) != 1f ||
                initialAudio.Level(BlackshoreAudioChannel.Boost) != 1f ||
                initialAudio.Level(BlackshoreAudioChannel.GateChime) != 1f ||
                initialTuning.OrbitalAudio.Engine != 1f || initialTuning.OrbitalAudio.GateChime != 1f ||
                initialTuning.OrbitalHandling.BrakeStrength != 1f || initialTuning.OrbitalHandling.SideThrusterPower != 1f)
            {
                Fail("The existing master volume or new channel defaults did not load.");
                yield break;
            }

            yield return PressButton(pad, GamepadButton.Start);
            if (!DevPanel.BlocksControls || Time.timeScale != 0f || !AudioListener.pause)
            {
                Fail("Options did not open the dev panel and pause the trial.");
                yield break;
            }

            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.RightShoulder);
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.DpadDown);

            var previewMotion = new GamepadState
            {
                leftStick = new Vector2(.74f, .29f),
                rightStick = new Vector2(-.34f, .64f)
            };
            InputSystem.QueueStateEvent(pad, previewMotion);
            yield return null;
            yield return null;
            (StickReading previewLeft, StickReading previewRight) = TrialInput.ReadFlightSticks(pad, orbital: false);
            if (previewLeft.Raw != previewMotion.leftStick || previewRight.Raw != previewMotion.rightStick ||
                previewLeft.Tuned.y >= 0f || previewRight.Tuned.y <= 0f ||
                DevPanel.Settings.blackshore.Sensitivity(StickAxis.LeftX) != 1f)
            {
                Fail("The live preview did not show both raw inputs and Blackshore's tuned output without changing settings.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.DpadRight);
            yield return PressButton(pad, GamepadButton.DpadDown, 4);
            yield return PressButton(pad, GamepadButton.DpadRight);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadRight, 2);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadRight, 2);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.RightShoulder);
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.DpadDown, 4);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 2);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadRight, 3);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 4);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft);

            yield return PressButton(pad, GamepadButton.RightShoulder);
            yield return PressButton(pad, GamepadButton.DpadLeft, 20);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 2);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 3);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 4);
            yield return PressButton(pad, GamepadButton.RightShoulder);
            yield return PressButton(pad, GamepadButton.DpadLeft, 2);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 6);
            yield return PressButton(pad, GamepadButton.RightShoulder);
            for (int slider = 0; slider < 5; slider++)
            {
                yield return PressButton(pad, GamepadButton.DpadRight, slider + 1);
                yield return PressButton(pad, GamepadButton.DpadDown);
            }
            yield return PressButton(pad, GamepadButton.RightShoulder);
            for (int slider = 0; slider < 6; slider++)
            {
                yield return PressButton(pad, GamepadButton.DpadRight);
                yield return PressButton(pad, GamepadButton.DpadDown);
            }
            yield return PressButton(pad, GamepadButton.RightShoulder);
            for (int slider = 0; slider < 7; slider++)
            {
                yield return PressButton(pad, GamepadButton.DpadRight);
                yield return PressButton(pad, GamepadButton.DpadDown);
            }
            yield return PressButton(pad, GamepadButton.RightShoulder);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.DpadDown, 9);
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.DpadUp, 9);
            for (int slider = 0; slider < 9; slider++)
            {
                yield return PressButton(pad, GamepadButton.DpadRight, slider == 0 ? 1 : 2);
                yield return PressButton(pad, GamepadButton.DpadDown);
            }
            yield return PressButton(pad, GamepadButton.LeftShoulder, 3);
            yield return PressButton(pad, GamepadButton.DpadDown, 6);
            string previousClipboard = GUIUtility.systemCopyBuffer;
            yield return PressButton(pad, GamepadButton.South);
            string exportedJson = GUIUtility.systemCopyBuffer;
            GUIUtility.systemCopyBuffer = previousClipboard;
            string exportDirectory = Path.Combine(Folder, "Tuning Exports");
            string[] exports = Directory.Exists(exportDirectory) ? Directory.GetFiles(exportDirectory, "*.json") : Array.Empty<string>();
            if (exports.Length != 1 || exportedJson != File.ReadAllText(exports[0]) ||
                !exportedJson.Contains("\"orbitalCorrectionUse\"") || !exportedJson.Contains("\"blackshore\"") ||
                !exportedJson.Contains("\"hoverCorneringGrip\"") || !exportedJson.Contains("\"groundCar\"") ||
                !exportedJson.Contains("\"groundMotorcycle\"") || !exportedJson.Contains("\"lowSpeedTurning\"") ||
                !exportedJson.Contains("\"highSpeedTurning\""))
            {
                Fail("The Fuel tab did not export all tunings to JSON and copy the file contents.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.Start);

            ControllerTuning saved = ControllerTuning.Load();
            for (int slider = 0; slider < 8; slider++)
            {
                var channel = (GroundChannel)slider;
                bool deadzone = GroundTuning.IsDeadzone(channel);
                float car = slider == 7 ? .09f : deadzone ? .10f : 1.05f;
                float motorcycle = channel == GroundChannel.Steering ? 1f : deadzone ? .11f : 1.10f;
                if (!Mathf.Approximately(saved.CarHandling.Get(channel), car) ||
                    !Mathf.Approximately(saved.MotorcycleHandling.Get(channel), motorcycle))
                {
                    Fail("Ground tuning profiles did not adjust, reset, and save independently.");
                    yield break;
                }
            }
            if (!Mathf.Approximately(saved.MotorcycleHandling.Get(GroundChannel.LowSpeedTurning), 1.05f) ||
                !Mathf.Approximately(saved.MotorcycleHandling.Get(GroundChannel.HighSpeedTurning), 1.10f))
            {
                Fail("The low-speed and high-speed turning sliders did not save separate values.");
                yield break;
            }
            if (DevPanel.BlocksControls || Time.timeScale != 1f || AudioListener.pause ||
                !saved.Windowed || !saved.ReducedEffects ||
                !Mathf.Approximately(saved.MasterVolume, expectedMaster) ||
                !Mathf.Approximately(AudioListener.volume, expectedMaster) ||
                SceneManager.GetActiveScene().name != TrialCourses.Blackshore ||
                !saved.blackshore.invertPitch || !saved.redMeridian.invertPitch ||
                !Mathf.Approximately(saved.blackshore.Sensitivity(StickAxis.LeftX), 1.05f) ||
                !Mathf.Approximately(saved.redMeridian.Sensitivity(StickAxis.RightX), .95f) ||
                saved.blackshore.Sensitivity(StickAxis.LeftY) != initialTuning.blackshore.Sensitivity(StickAxis.LeftY) ||
                saved.redMeridian.Sensitivity(StickAxis.RightY) != initialTuning.redMeridian.Sensitivity(StickAxis.RightY) ||
                !Mathf.Approximately(saved.blackshore.Deadzone(false), .15f) ||
                !Mathf.Approximately(saved.blackshore.Deadzone(true), .175f) ||
                !Mathf.Approximately(saved.redMeridian.Deadzone(false), .10f) ||
                !Mathf.Approximately(saved.redMeridian.Deadzone(true), .075f) ||
                !Mathf.Approximately(saved.TitanHandling.BankSmoothing, 1.10f) ||
                !Mathf.Approximately(saved.TitanHandling.PitchSmoothing, .95f) ||
                !Mathf.Approximately(saved.OrbitalHandling.BrakeStrength, 1.15f) ||
                !Mathf.Approximately(saved.OrbitalHandling.SideThrusterPower, .80f))
            {
                Fail("Controller profiles, R-47 handling, or master volume did not save, or the trial did not resume.");
                yield break;
            }

            for (int slider = 0; slider < 5; slider++)
            {
                if (!Mathf.Approximately(saved.Fuel.Get((FuelChannel)slider), 1f + .05f * (slider + 1)))
                {
                    Fail("The individual fuel sliders did not save their adjustments.");
                    yield break;
                }
            }

            for (int slider = 0; slider < 6; slider++)
            {
                var channel = (HoverChannel)slider;
                float expected = channel == HoverChannel.Deadzone ? .095f : 1.05f;
                if (!Mathf.Approximately(saved.HoverHandling.Get(channel), expected))
                {
                    Fail("The individual antigravity handling sliders did not save their adjustments.");
                    yield break;
                }
            }

            var levels = saved.BlackshoreAudio;
            AudioSource rotorSound = GameObject.Find("Rotor blades")?.GetComponent<AudioSource>();
            AudioSource ignitionSound = GameObject.Find("Boost ignition")?.GetComponent<AudioSource>();
            AudioSource gateSound = GameObject.Find("Gate chime")?.GetComponent<AudioSource>();
            if (!Mathf.Approximately(saved.OrbitalAudio.Engine, .90f) ||
                !Mathf.Approximately(saved.OrbitalAudio.GateChime, .70f) ||
                levels.Level(BlackshoreAudioChannel.Rotor) != 0f ||
                !Mathf.Approximately(levels.Level(BlackshoreAudioChannel.Wind), .90f) ||
                !Mathf.Approximately(levels.Level(BlackshoreAudioChannel.Boost), .85f) ||
                !Mathf.Approximately(levels.Level(BlackshoreAudioChannel.GateChime), .80f) ||
                rotorSound == null || rotorSound.volume != 0f ||
                ignitionSound == null || !Mathf.Approximately(ignitionSound.volume, .60f * .43f * .85f) ||
                gateSound == null || !Mathf.Approximately(gateSound.volume, .60f * .67f * .80f))
            {
                Fail("Course audio channel controls did not save or route independently.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, rotorAxes);
            yield return null;
            yield return null;
            rotor = TrialInput.ReadRotorcraft(pad);
            (Vector2 attitude, Vector2 translation) = TrialInput.ReadOrbitalSticks(pad);
            (StickReading rotorLeft, StickReading rotorRight) = TrialInput.ReadFlightSticks(pad, orbital: false);
            (StickReading shuttleLeft, StickReading shuttleRight) = TrialInput.ReadFlightSticks(pad, orbital: true);
            if (shuttleLeft.Raw != rotorAxes.leftStick || shuttleRight.Raw != rotorAxes.rightStick ||
                rotorLeft.Raw != shuttleLeft.Raw || rotorRight.Raw != shuttleRight.Raw ||
                rotorLeft.Tuned != new Vector2(rotor.Bank, rotor.Pitch) ||
                rotorRight.Tuned != new Vector2(rotor.Yaw, rotor.Climb) ||
                shuttleLeft.Tuned != translation || shuttleRight.Tuned != attitude ||
                rotor.Pitch >= 0f || attitude.y >= 0f ||
                !Mathf.Approximately(rotor.Bank, saved.blackshore.ApplyDeadzone(rotorLeft.Raw, false).x * 1.05f) ||
                !Mathf.Approximately(attitude.x, saved.redMeridian.ApplyDeadzone(shuttleRight.Raw, true).x * .95f))
            {
                Fail("The preview and flight controllers did not agree after applying the saved profiles.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, new GamepadState
            {
                leftStick = Vector2.right * .16f,
                rightStick = Vector2.right * .16f
            });
            yield return null;
            yield return null;
            rotor = TrialInput.ReadRotorcraft(pad);
            if (rotor.Bank <= 0f || rotor.Yaw != 0f)
            {
                Fail("Blackshore did not apply separate left and right stick deadzones.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, new GamepadState
            {
                leftStick = Vector2.right * .085f,
                rightStick = Vector2.right * .085f
            });
            yield return null;
            yield return null;
            (attitude, translation) = TrialInput.ReadOrbitalSticks(pad);
            if (attitude.x <= 0f || translation.x != 0f)
            {
                Fail("Red Meridian did not apply separate left and right stick deadzones.");
                yield break;
            }

            yield return ChooseRaceOption(pad, DevPanel.ReturnToHubRow);
            yield return WaitForScene(TrialCourses.Menu);
            yield return PressButton(pad, GamepadButton.RightShoulder, 2);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            if (TitanHub.Tab != TitanMode.Championship || TitanHub.Kind != ChampionshipKind.Combined)
            {
                Fail("The combined circuit was not reachable through the championship selector.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.South);
            if (FindAnyObjectByType<TitanHub>()?.LineupOpen != true)
            {
                Fail("The combined championship opened without its starting grid.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.East);
            if (FindAnyObjectByType<TitanHub>()?.LineupOpen != true)
            {
                Fail("Circle acted on the starting grid.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.South);
            if (FindAnyObjectByType<TitanHub>()?.LineupOpen != false)
            {
                Fail("Back did not dismiss the starting grid.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(TrialCourses.Blackshore);
            var season = new TitanSeasonStore(combined: true).Read();
            int committedRoute = season.route;
            if (!season.committed || committedRoute != season.schedule[0] || season.credits != 300 ||
                GameObject.Find(TitanRoutes.All[committedRoute].Name + " art") == null)
            {
                Fail("The combined garage did not launch its first Titan round.");
                yield break;
            }

            yield return ChooseRaceOption(pad, DevPanel.ReturnToHubRow);
            yield return WaitForScene(TrialCourses.Menu);
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(TrialCourses.Blackshore);
            season = new TitanSeasonStore(combined: true).Read();
            if (SceneManager.GetActiveScene().name != TrialCourses.Blackshore || !season.committed ||
                season.round != 0 || season.route != committedRoute || season.credits != 300)
            {
                Fail("Resuming the combined round changed its saved start.");
                yield break;
            }

            yield return ChooseRaceOption(pad, DevPanel.ReturnToHubRow);
            yield return WaitForScene(TrialCourses.Menu);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.South);
            if (FindAnyObjectByType<TitanHub>()?.LineupOpen != true)
            {
                Fail("The orbital championship opened without its starting grid.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(TrialCourses.RedMeridian);
            var orbital = new TitanSeasonStore(orbital: true).Read();
            if (!orbital.committed || orbital.route != orbital.schedule[0] || orbital.credits != 300 ||
                GameObject.Find(OrbitalSeasonCourses.ForRoute(orbital.route).Name + " art") == null)
            {
                Fail("The orbital selector did not commit its scheduled qualifier.");
                yield break;
            }

            yield return PressButton(pad, GamepadButton.Start);
            yield return PressButton(pad, GamepadButton.DpadDown, 3);
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.South);
            if (DevPanel.Settings.AdaptiveTriggers || DevPanel.Settings.FlightRumble)
            {
                Fail("The controller feedback options did not toggle independently.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.South);
            // Opening in an orbital race selects the first orbital slider.
            yield return PressButton(pad, GamepadButton.DpadRight);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 2);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadRight, 2);
            yield return PressButton(pad, GamepadButton.DpadUp, 5);
            yield return PressButton(pad, GamepadButton.DpadLeft);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadRight);
            yield return PressButton(pad, GamepadButton.DpadDown);
            yield return PressButton(pad, GamepadButton.DpadLeft, 2);
            yield return PressButton(pad, GamepadButton.Start);
            ControllerTuning savedFeedback = ControllerTuning.Load();
            if (savedFeedback.AdaptiveTriggers || savedFeedback.FlightRumble ||
                Mathf.Abs(savedFeedback.TitanFeedback.LeftTrigger - .325f) > .006f ||
                !Mathf.Approximately(savedFeedback.TitanFeedback.RightTrigger, .30f) ||
                !Mathf.Approximately(savedFeedback.TitanFeedback.Rumble, .65f) ||
                Mathf.Abs(savedFeedback.OrbitalFeedback.LeftTrigger - .425f) > .006f ||
                !Mathf.Approximately(savedFeedback.OrbitalFeedback.RightTrigger, .15f) ||
                !Mathf.Approximately(savedFeedback.OrbitalFeedback.Rumble, .85f))
            {
                Fail("The six flight feedback levels and their switches did not persist independently.");
                yield break;
            }

            yield return PressButton(pad, GamepadButton.Start);
            yield return PressButton(pad, GamepadButton.DpadDown, 6);
            yield return PressButton(pad, GamepadButton.South, 2);
            if (!DevPanel.BlocksControls || !new TitanSeasonStore(orbital: true).Read().committed)
            {
                Fail("The reset confirmation did not default to Cancel.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.South);
            yield return PressButton(pad, GamepadButton.DpadRight);
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(TrialCourses.Menu);
            if (SceneManager.GetActiveScene().name != TrialCourses.Menu || DevPanel.BlocksControls ||
                TitanHub.Tab != TitanMode.Championship || TitanHub.Kind != ChampionshipKind.Titan ||
                new TitanSeasonStore(orbital: true).Read().committed || new TitanSeasonStore(combined: true).Read().committed ||
                new TrialRecordStore(TrialCourses.BlackshoreRecord, Folder).Read() != null ||
                new TrialRecordStore(TrialCourses.RedMeridianRecord, Folder).Read() != null ||
                !DevPanel.Settings.AdaptiveTriggers || !DevPanel.Settings.FlightRumble ||
                DevPanel.Settings.TitanFeedback.Rumble != FlightFeedbackTuning.DefaultRumble ||
                DevPanel.Settings.OrbitalFeedback.Rumble != FlightFeedbackTuning.DefaultRumble || AudioListener.volume != 0f)
            {
                Fail("Confirmed profile reset did not return to a fresh hub with default options.");
                yield break;
            }

            yield return PressButton(pad, GamepadButton.RightShoulder, 2);
            yield return PressButton(pad, GamepadButton.South);
            if (TitanHub.Tab != TitanMode.Cup || FindAnyObjectByType<TitanHub>()?.LineupOpen != true)
            {
                Fail("The custom cup opened without its starting grid.");
                yield break;
            }
            yield return PressButton(pad, GamepadButton.South);
            yield return WaitForScene(TrialCourses.Blackshore);
            if (SceneManager.GetActiveScene().name != TrialCourses.Blackshore || !TitanEvent.Cup.Started)
            {
                Fail("The custom cup did not launch from its starting grid.");
                yield break;
            }

            InputSystem.RemoveDevice(pad);
            Debug.Log("TRIAL MENU SMOKE PASS: controller navigation, cup and championship starting grids, and profile reset verified.");
            Application.Quit(0);
        }

        private IEnumerator VerifyOrbitalFeedback(Gamepad pad)
        {
            Transform shuttle = GameObject.Find("R-47 Inspection Shuttle")?.transform;
            AudioSource engine = GameObject.Find("R-47 engine")?.GetComponent<AudioSource>();
            AudioSource chime = GameObject.Find("R-47 gate chime")?.GetComponent<AudioSource>();
            LineRenderer vector = GameObject.Find("Velocity line")?.GetComponent<LineRenderer>();
            LineRenderer tip = GameObject.Find("Velocity chevron")?.GetComponent<LineRenderer>();
            if (shuttle == null || engine == null || chime == null || vector == null || tip == null)
            {
                FailOrbitalFeedback("The shuttle feedback was not created.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
            yield return new WaitForSeconds(.85f);
            Color slow = vector.sharedMaterial.color;
            if (ActivePlumes(shuttle, "Main drive exhaust") != 2 || engine.volume <= 0f ||
                !tip.enabled || tip.GetPosition(1) != vector.GetPosition(1) || slow.g <= slow.r)
            {
                FailOrbitalFeedback("Forward thrust did not light both engines or show the green velocity chevron.");
                yield break;
            }

            Vector3 brakingStart = shuttle.position;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.LeftShoulder));
            yield return new WaitForSeconds(.38f);
            if (ActivePlumes(shuttle, "Main drive exhaust") != 0 || ActivePlumes(shuttle, "Retro nozzle") != 2)
            {
                FailOrbitalFeedback("The retro brake did not switch thrust to the front nozzles.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(.95f);
            Vector3 held = shuttle.position;
            if (Vector3.Distance(brakingStart, held) < 2f || vector.enabled)
            {
                FailOrbitalFeedback("A tap of L1 did not coast down to a full stop.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.right });
            yield return new WaitForSeconds(.25f);
            if (shuttle.position != held || vector.enabled)
            {
                FailOrbitalFeedback("Rotating released position hold.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, new GamepadState { leftTrigger = 1f, leftStick = Vector2.right });
            yield return new WaitForSeconds(.30f);
            if (ActivePlumes(shuttle, "Retro nozzle") != 2 || ActivePlumes(shuttle, "Strafe nozzle") != 1 ||
                !shuttle.Find("Strafe nozzle").Find("Correction exhaust").gameObject.activeSelf)
            {
                FailOrbitalFeedback("Reverse and rightward strafe did not light the front and port-facing nozzles.");
                yield break;
            }

            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return new WaitForSeconds(.25f);
            if (ActivePlumes(shuttle, "Retro nozzle") != 0 || ActivePlumes(shuttle, "Strafe nozzle") != 0 ||
                engine.volume != 0f || !vector.enabled)
            {
                FailOrbitalFeedback("The engine did not fall silent while the shuttle coasted.");
                yield break;
            }

            Vector3 driftPosition = shuttle.position;
            yield return PressButton(pad, GamepadButton.East);
            yield return PressButton(pad, GamepadButton.North);
            if (SceneManager.GetActiveScene().name != TrialCourses.RedMeridian ||
                Vector3.Distance(driftPosition, shuttle.position) > 15f)
            {
                FailOrbitalFeedback("Triangle or Circle acted on the race.");
                yield break;
            }

            yield return ChooseRaceOption(pad, DevPanel.RestartRaceRow);
            InputSystem.QueueStateEvent(pad, new GamepadState { rightTrigger = 1f });
            bool playedGate = false;
            bool sawYellow = false;
            float stop = Time.time + 4.8f;
            while (Time.time < stop)
            {
                Color color = vector.sharedMaterial.color;
                sawYellow |= color.r > .92f && color.g > .82f && color.b < .28f;
                playedGate |= chime.isPlaying;
                yield return null;
            }

            Color fast = vector.sharedMaterial.color;
            if (!playedGate || !sawYellow || fast.r <= .90f || fast.g >= .38f ||
                vector.sharedMaterial != tip.sharedMaterial)
                FailOrbitalFeedback("The start gate did not chime or the velocity chevron did not progress from yellow to red.");
        }

        private static int ActivePlumes(Transform shuttle, string name)
        {
            int active = 0;
            foreach (Transform child in shuttle)
            {
                if (child.name != name)
                    continue;
                Transform plume = name == "Main drive exhaust" ? child : child.Find("Correction exhaust");
                if (plume != null && plume.gameObject.activeSelf)
                    active++;
            }
            return active;
        }

        private void FailOrbitalFeedback(string message)
        {
            orbitalFeedbackFailed = true;
            Fail(message);
        }

        private static IEnumerator ChooseRaceOption(Gamepad pad, int option)
        {
            yield return PressButton(pad, GamepadButton.Start);
            yield return PressButton(pad, GamepadButton.DpadDown, option);
            yield return PressButton(pad, GamepadButton.South);
        }

        private static IEnumerator PressButton(Gamepad pad, GamepadButton button, int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
                yield return null;
                yield return null;
                InputSystem.QueueStateEvent(pad, new GamepadState());
                yield return null;
                yield return null;
            }
        }

        private static IEnumerator WaitForScene(string scene)
        {
            float timeout = Time.realtimeSinceStartup + 5f;
            while (SceneManager.GetActiveScene().name != scene && Time.realtimeSinceStartup < timeout)
                yield return null;
        }

        private static void Fail(string reason)
        {
            Debug.LogError("TRIAL MENU SMOKE FAILED: " + reason);
            Application.Quit(1);
        }
    }
}
