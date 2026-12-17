using UnityEngine;

namespace BurnWindow
{
    public sealed class BreakwaterRace : MonoBehaviour, IRacePauseActions
    {
        internal const float GridStation = -22f;
        internal const float GridLane = -5.4f;
        private const float TimeLimit = 220f;
        private HoverCourse course;
        private BreakwaterView view;
        private HoverFlight craft;
        private HoverPresentation presentation;
        private TimedGates timing;
        private ArcadeRace arcade;
        private HoverSeasonEvent seasonEvent;
        private bool retrySettlement;
        private string settlementError;
        private BreakwaterPilot[] hoverRivals;
        private TrialGhost ghost;
        private HoverControls controls;
        private bool launched;
        private bool smoke;
        private bool smokeSecondRun;
        private bool ghostSeen;
        private float smokeTime;
        private Vector3 cameraOffset;

        private void Awake()
        {
            Time.fixedDeltaTime = 1f / 60f;
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            bool kestrel = scene == TrialCourses.Kestrel;
            bool switchyard = scene == TrialCourses.Switchyard;
            course = new HoverCourse(kestrel, switchyard);
            timing = new TimedGates(course.Gates, course.LapCount, allowLapSkip: false, alternateGates: course.AlternateGates);
            view = new BreakwaterView(transform, course);
            craft = new HoverFlight(course, DevPanel.Settings);
            Transform model = view.CreateCraft(0);
            seasonEvent = HoverSeasonEvent.Pending;
            HoverSeasonEvent.Pending = null;
            if (RaceLaunch.TakeArcadeDifficulty() is ArcadeDifficulty difficulty)
            {
                int[] rivals = seasonEvent?.RivalIds ?? ArcadeRace.DefaultRivals;
                hoverRivals = new BreakwaterPilot[rivals.Length];
                for (int i = 0; i < rivals.Length; i++)
                    hoverRivals[i] = new BreakwaterPilot(course, view, rivals[i], difficulty);
                arcade = new ArcadeRace(timing, hoverRivals, difficulty, TimeLimit, rivals, GridOffset);
                if (seasonEvent == null)
                {
                    arcade.CareerDiscipline = Discipline.AntiGrav;
                    arcade.CareerEvent = RaceEvent.Find(Discipline.AntiGrav, kestrel ? 1 : switchyard ? 2 : 0);
                }
            }
            else
                ghost = new TrialGhost(course.Record, timing, TrialGhost.CreateModel(model), TrialVerification.Folder);

            presentation = new HoverPresentation(model);
            smoke = TrialVerification.HoverSmoke || TitanVerification.AntigravityActive;
            ResetRace();
            if (smoke)
            {
                if (seasonEvent == null && (!VerifyBankPhysics() || (course.IsSprint ? !VerifyFork() : !VerifyHandling())))
                {
                    Fail("Handling or strict checkpoint verification failed.");
                    return;
                }
                Launch();
                Time.timeScale = 9f;
            }
        }

        private Vector3 GridOffset(int slot)
        {
            Vector3 local = new(slot % 2 == 1 ? -2f * GridLane : 0f, 0f, slot >= 2 ? -12f : 0f);
            return course.Gates[0].Orientation * local;
        }

        private void ResetRace()
        {
            timing.Reset();
            ghost?.Reset();
            controls = default;
            launched = false;
            smokeTime = 0f;
            ghostSeen = false;
            craft.Reset(GridStation, arcade == null ? 0f : GridLane);
            arcade?.Reset(false, craft.Position);
            view.SetGate(0);
            DrawCraft(true);
        }

        private void Launch()
        {
            launched = true;
            arcade?.Arm();
        }

        private void Update()
        {
            if (smoke || DevPanel.BlocksControls)
                return;

            var pad = TrialInput.Pad;
            bool confirm = Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true;
            if (ResultsReady)
            {
                if (confirm)
                    ReturnToHub();
                return;
            }

            float steer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            controls = new HoverControls
            {
                Steer = TrialInput.Blend(steer, TrialInput.ReadHoverSteer(pad, DevPanel.Settings.HoverHandling)),
                Throttle = Input.GetKey(KeyCode.W) ? 1f : pad?.rightTrigger.ReadValue() ?? 0f,
                Brake = Input.GetKey(KeyCode.S) ? 1f : pad?.leftTrigger.ReadValue() ?? 0f,
                LeftAirbrake = Input.GetKey(KeyCode.Q) || pad?.leftShoulder.isPressed == true ? 1f : 0f,
                RightAirbrake = Input.GetKey(KeyCode.E) || pad?.rightShoulder.isPressed == true ? 1f : 0f,
                Boost = TrialInput.KeyboardBoost || TrialInput.ControllerBoost(pad)
            };
            if (!launched && (confirm || controls.Throttle > .12f))
                Launch();
        }

        private void FixedUpdate()
        {
            if (!launched || DevPanel.BlocksControls || ResultsReady)
                return;

            float dt = Time.fixedDeltaTime;
            if (arcade != null && !arcade.BeginStep(dt))
                return;

            if (smoke)
            {
                smokeTime += dt;
                if (smokeTime > TimeLimit + 2f)
                {
                    Fail($"Race timed out at gate {timing.Next}, station {craft.Station:F0}.");
                    launched = false;
                    return;
                }
                int route = smokeSecondRun ? SwitchyardTrack.Bypass : SwitchyardTrack.Service;
                controls = BreakwaterPilot.Guide(course, craft, 0f, smokeSecondRun ? 60f : 91f, 1.08f, smokeSecondRun ? 0f : .74f, route);
            }

            int previousGate = timing.Next;
            bool active = arcade?.Player.Active ?? !timing.Finished;
            RaceMotion motion = active ? craft.Step(controls, timing, dt) :
                new RaceMotion(craft.Position, craft.Position, routeProgress: craft.Station);
            if (arcade != null)
            {
                arcade.Step(motion, dt);
                if (arcade.Player.Impact)
                    craft.SlowForContact();
            }
            else
            {
                if (motion.GateContact)
                    timing.AddCollision();
                timing.Step(motion.From, motion.To, dt);
                ghost.RecordStep(previousGate, craft.Position, craft.Attitude);
            }

            view.SetGate(arcade?.Player.Retired == true ? -1 : timing.ActiveGateIndex, craft.RouteLocked ? craft.Route : -1);
            if (ResultsReady)
            {
                if (seasonEvent != null)
                {
                    bool settled = SettleRound();
                    if (TitanVerification.AntigravityActive &&
                        TitanVerification.VerifyAntigravityRound(seasonEvent, arcade, settled))
                        ReturnToHub();
                }
                else if (smoke)
                    CheckResult();
            }
        }

        private void LateUpdate()
        {
            DrawCraft(false);
            arcade?.Render();
            ghost?.Draw(Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime));
            ghostSeen |= ghost?.Visible == true;
        }

        private void DrawCraft(bool snap)
        {
            Vector3 position = presentation.Draw(craft, active: launched && !timing.Finished && arcade?.Player.Retired != true &&
                (arcade == null || arcade.Countdown <= 0f), snap: snap);
            HoverCourse.Frame road = course.Sample(craft.Station, craft.Route);
            HoverCourse.Frame ahead = course.Sample(craft.Station + 23f, craft.Route);
            bool reduced = DevPanel.Settings.ReducedEffects;
            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            float blend = snap ? 1f : 1f - Mathf.Exp(-12f * dt);
            Vector3 chaseDirection = Vector3.Lerp(road.Forward, ahead.Forward, .21f).normalized;
            cameraOffset = Vector3.Lerp(cameraOffset, -chaseDirection * 12.9f + Vector3.up * 5.4f, blend);
            Vector3 look = position + chaseDirection * 18f + Vector3.up * .7f;
            Quaternion rotation = Quaternion.LookRotation(look - position - cameraOffset,
                Vector3.Lerp(Vector3.up, road.Up, reduced ? 0f : .32f));
            Camera camera = view.Camera;
            camera.transform.SetPositionAndRotation(position + cameraOffset, Quaternion.Slerp(camera.transform.rotation, rotation, blend));
            camera.fieldOfView = Mathf.Lerp(camera.fieldOfView, reduced ? 68f : Mathf.Lerp(68f, 77f, craft.Speed / 125f), blend);
        }

        private bool ResultsReady => arcade?.Over ?? timing.Finished;

        private void OnGUI()
        {
            if (view == null)
                return;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 576f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            RaceHud.Antigravity.DrawRaceControl(width, course.Name, timing, ghost, arcade);
            float rampDistance = course.HasJump ? course.Lip - course.LapStation(craft.Station) : float.PositiveInfinity;
            string routeCue = null;
            if (course.IsSprint && craft.Station >= 196f && craft.Station <= SwitchyardTrack.Merge + 33f)
                routeCue = !craft.RouteLocked ? "SERVICE CUT LEFT   /   BYPASS RIGHT" :
                    craft.Route == SwitchyardTrack.Service ? "SERVICE CUT" : "WIDE BYPASS";
            RaceHud.Antigravity.DrawHover(width, height, craft, rampDistance, routeCue);
            RaceHud.Antigravity.DrawRaceState(width, height, timing, arcade, !launched, false);
            bool returnToHub = ResultsReady && !DevPanel.BlocksControls &&
                RaceHud.Antigravity.DrawTimeTrialReturn(width, height, timing, settlementError);
            GUI.matrix = previous;
            if (returnToHub)
                ReturnToHub();
        }

        private bool SettleRound()
        {
            try
            {
                bool settled = seasonEvent.Settle(TitanResult.FromRace(seasonEvent.Route, arcade));
                retrySettlement = false;
                settlementError = settled ? null : "Entry already settled or changed.";
                return settled;
            }
            catch (System.Exception error) when (error is System.IO.IOException || error is System.UnauthorizedAccessException)
            {
                retrySettlement = true;
                settlementError = "Results could not be saved. Select Return to Hub to retry.";
                Debug.LogWarning(error.Message);
                return false;
            }
        }

        private void ReturnToHub()
        {
            if (retrySettlement)
            {
                SettleRound();
                if (retrySettlement)
                    return;
            }
            if (TitanVerification.AntigravityActive)
                Time.timeScale = 1f;
            TitanMode mode = seasonEvent != null ? TitanMode.Championship :
                arcade == null ? TitanMode.ModifiedTrial : TitanMode.OpenRace;
            TitanHub.ReturnFromRace(mode, ChampionshipKind.Antigravity);
        }

        bool IRacePauseActions.CanRestart => seasonEvent == null || !ResultsReady;
        string IRacePauseActions.ResultMessage => settlementError;
        void IRacePauseActions.RestartRace() => ResetRace();
        void IRacePauseActions.ReturnToRacingHub() => ReturnToHub();

        private void CheckResult()
        {
            if (!timing.Finished || (!course.IsSprint && timing.CompletedLaps != course.LapCount) || timing.SkippedGates != 0)
            {
                Fail($"Incomplete legal race at gate {timing.Next}/{timing.Gates.Length}.");
                return;
            }
            if (course.HasJump && (craft.Landings != HoverCourse.Laps || craft.MissedLandings != 0))
            {
                Fail($"Kestrel player landings {craft.Landings}, missed {craft.MissedLandings}.");
                return;
            }
            if (arcade != null)
            {
                if (course.HasJump)
                {
                    for (int i = 0; i < hoverRivals.Length; i++)
                    {
                        BreakwaterPilot rival = hoverRivals[i];
                        Debug.Log($"KESTREL {ArcadeRace.Names[i + 1]} landings {rival.Landings}, missed {rival.MissedLandings}.");
                        if (rival.Landings != HoverCourse.Laps || rival.MissedLandings != 0)
                        {
                            Fail("A rival did not clear all three jumps cleanly.");
                            return;
                        }
                    }
                }
                if (course.IsSprint)
                {
                    bool usedService = false;
                    bool usedBypass = false;
                    for (int i = 0; i < hoverRivals.Length; i++)
                    {
                        int route = hoverRivals[i].Route;
                        usedService |= route == SwitchyardTrack.Service;
                        usedBypass |= route == SwitchyardTrack.Bypass;
                        Debug.Log($"SWITCHYARD {ArcadeRace.Names[i + 1]} route {(route == SwitchyardTrack.Service ? "service" : "bypass")}.");
                    }
                    if (!usedService || !usedBypass)
                    {
                        Fail("Arcade rivals did not use both branches.");
                        return;
                    }
                }
                foreach (ArcadeRace.Entry entry in arcade.Standings)
                {
                    Debug.Log($"{course.Name.ToUpperInvariant()} {ArcadeRace.Names[entry.Index]} gate {entry.Timing.Next}: " +
                        $"{entry.Timing.Elapsed:F2} seconds, +{entry.Timing.Penalty:F0} penalty seconds.");
                    if (!entry.Timing.Finished || (!course.IsSprint && entry.Timing.CompletedLaps != course.LapCount))
                    {
                        Fail("A rival did not finish the race.");
                        return;
                    }
                }
                Debug.Log($"{course.Name.ToUpperInvariant()} ARCADE SMOKE PASS");
                Application.Quit(0);
                return;
            }
            if (course.IsSprint && (!craft.RouteLocked || craft.Route != (smokeSecondRun ? SwitchyardTrack.Bypass : SwitchyardTrack.Service)))
            {
                Fail("The trial pilot did not take the intended fork.");
                return;
            }
            if (ghost.Best == null || !ghost.CheckReload())
            {
                Fail("The personal best ghost could not be reloaded.");
                return;
            }
            if (!smokeSecondRun)
            {
                Debug.Log($"{course.Name.ToUpperInvariant()} FIRST TIME {timing.AdjustedTime:F2}");
                smokeSecondRun = true;
                ResetRace();
                Launch();
                return;
            }
            if (!ghostSeen || timing.AdjustedTime <= ghost.Best.OfficialTime)
            {
                Fail("The saved ghost did not play on the slower run.");
                return;
            }
            Debug.Log($"{course.Name.ToUpperInvariant()} TIME TRIAL SMOKE PASS");
            Application.Quit(0);
        }

        private bool VerifyFork()
        {
            var route = new TimedGates(course.Gates, allowLapSkip: false, alternateGates: course.AlternateGates);
            for (int i = 0; i < course.Gates.Length; i++)
            {
                RaceGate gate = course.AlternateGates[i] ?? course.Gates[i];
                Vector3 before = gate.Center - gate.Normal * 3f;
                Vector3 after = gate.Center + gate.Normal * 3f;
                if (route.Step(after, before, .1f) || !route.Step(before, after, .1f))
                    return false;
            }
            if (!route.Finished)
                return false;
            route.Reset();
            RaceGate finish = course.Gates[^1];
            return !route.Step(finish.Center - finish.Normal, finish.Center + finish.Normal, .1f) && !route.Finished;
        }

        private static bool VerifyBankPhysics()
        {
            Vector3 incline = new Vector3(0f, .24f, 1f).normalized;
            HoverCourse.Frame flat = new(Vector3.zero, incline, 0f);
            HoverCourse.Frame rightBank = new(Vector3.zero, incline, -25f);
            HoverCourse.Frame leftBank = new(Vector3.zero, incline, 25f);
            Vector2 right = HoverFlight.BankAcceleration(rightBank, 67f);
            Vector2 left = HoverFlight.BankAcceleration(leftBank, 67f);
            float slowTurn = HoverFlight.RedirectTravel(0f, 70f, 42f, 7f, 155f, .02f);
            float fastTurn = HoverFlight.RedirectTravel(0f, 70f, 112f, 7f, 155f, .02f);
            return HoverFlight.BankAcceleration(flat, 67f).sqrMagnitude < .0001f &&
                HoverFlight.BankAcceleration(rightBank, 0f) == Vector2.zero &&
                right.x > 8f && left.x < -8f && Mathf.Abs(right.x + left.x) < .01f &&
                fastTurn > 0f && slowTurn > fastTurn;
        }

        private bool VerifyHandling()
        {
            var split = new TimedGates(course.Gates, HoverCourse.Laps, allowLapSkip: false);
            for (int i = 0; i < course.Gates.Length - 1; i++)
            {
                RaceGate gate = split.Gates[i];
                if (!split.Step(gate.Center - gate.Normal, gate.Center + gate.Normal, .1f))
                    return false;
            }
            RaceGate line = course.Gates[0];
            if (split.Step(line.Center - line.Normal, line.Center + line.Normal, .1f) || split.CompletedLaps != 0)
                return false;

            var flight = new HoverFlight(course);
            var clean = new TimedGates(course.Gates, allowLapSkip: false);
            flight.Reset(0f, 0f);
            const float dt = 1f / 60f;
            bool sawBoost = false;
            for (int i = 0; i < 160; i++)
            {
                flight.Step(new HoverControls { Throttle = 1f, Boost = true }, clean, dt);
                // Give the test space to measure heat without running past the start line.
                if (flight.Station > 0f)
                    clean.Step(line.Center - line.Normal, line.Center + line.Normal, dt);
                sawBoost |= flight.Boosting;
            }
            if (!sawBoost || !flight.Cooling || flight.Heat < .85f)
            {
                Debug.LogWarning($"Breakwater heat check: boosted={sawBoost}, lockout={flight.Cooling}, heat={flight.Heat:F2}");
                return false;
            }

            float oldHeading = flight.Heading;
            for (int i = 0; i < 4; i++)
                flight.Step(new HoverControls { Throttle = 1f, RightAirbrake = 1f }, clean, dt);
            return flight.Heading > oldHeading + .5f && flight.Slip > .5f && !flight.Boosting;
        }

        private static void Fail(string reason)
        {
            Debug.LogError("ANTIGRAVITY SMOKE FAILED: " + reason);
            Application.Quit(1);
        }
    }
}
