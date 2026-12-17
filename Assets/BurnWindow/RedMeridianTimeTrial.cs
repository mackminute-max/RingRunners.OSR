using UnityEngine;

namespace BurnWindow
{
    public sealed class RedMeridianTimeTrial : MonoBehaviour, IRacePauseActions
    {
        private RaceGate[] Gates => timing.Gates;
        private OrbitalCourse course;
        private OrbitalRaceBuild build;
        private OrbitalSeasonEvent seasonEvent;

        private ShuttleFlight craft;
        private TimedGates timing;
        private RedMeridianGraybox view;
        private R47Feedback feedback;
        private ArcadeRace arcade;
        private bool arcadeSmoke;
        private bool orbitalSmoke;
        private bool settlementAttempted;
        private bool settled;
        private bool threatened;
        private float debrisTime;
        private string settlementError;
        private Vector2 rotation;
        private Vector3 translation;
        private bool holdPosition;
        private bool smokeRecovering;
        private bool focused = true;
        private readonly FlightHaptics haptics = new(orbital: true);
        private bool smoke;
        private TrialGhost ghost;
        private bool smokeGhostSeen;
        private bool smokeRestarted;
        private float smokeTime;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 60f;
            seasonEvent = OrbitalSeasonEvent.Pending;
            OrbitalSeasonEvent.Pending = null;
            int courseIndex = seasonEvent?.Route ?? -1;
            course = OrbitalSeasonCourses.ForRoute(courseIndex);
            build = seasonEvent?.Build ?? default;
            timing = new TimedGates(course.Gates, course.Laps);
            ArcadeDifficulty? arcadeDifficulty = RaceLaunch.TakeArcadeDifficulty();
            float propellant = arcadeDifficulty.HasValue ? course.RacePropellantAllowance : course.PropellantAllowance;
            craft = new ShuttleFlight(DevPanel.Settings.OrbitalHandling, build, course.Laps, propellant, DevPanel.Settings);
            view = new RedMeridianGraybox(transform, course, build);
            craft.Obstacles = view.Obstacles;
            feedback = view.CreateFeedback(DevPanel.Settings.OrbitalAudio);
            if (arcadeDifficulty is ArcadeDifficulty difficulty)
            {
                int[] ids = seasonEvent?.RivalIds ?? ArcadeRace.DefaultRivals;
                var rivals = new IArcadeRival[ids.Length];
                for (int i = 0; i < ids.Length; i++)
                    rivals[i] = view.CreateRival(ids[i], Gates[0], difficulty, build.Career);
                float limit = course.Laps > 1 ? 450f : build.Career ? OrbitalSeasonCourses.TimeLimit : RedMeridianCourse.ArcadeTimeLimit;
                arcade = new ArcadeRace(timing, rivals, difficulty, limit, ids)
                {
                    CareerDiscipline = Discipline.Orbital,
                    CareerEvent = RaceEvent.Find(Discipline.Orbital, Mathf.Max(-1, courseIndex))
                };
            }
            else
                ghost = new TrialGhost(seasonEvent?.Record ?? TrialCourses.RedMeridianRecord, timing, view.CreateGhost(), TrialVerification.Folder);
            ResetTrial();
            if (TrialVerification.Has("-orbital-impact-smoke"))
                StartCoroutine(TrialVerification.CheckGateImpact(timing.Layout[0], view.Obstacles, craft.Impact,
                    view.ImpactEffects, () => ResetTrial(), orbital: true));

            arcadeSmoke = arcade != null && (TrialVerification.Has("-red-meridian-arcade-smoke") || TrialVerification.Has("-orbital-circuit-smoke"));
            orbitalSmoke = seasonEvent != null && arcade != null && (TrialVerification.Has("-orbital-championship-smoke") ||
                TrialVerification.Has("-orbital-cup-smoke") || CombinedVerification.Active);
            if (arcadeSmoke || orbitalSmoke)
            {
                Time.timeScale = orbitalSmoke ? 14f : 8f;
                ResetTrial(arm: true);
                return;
            }

            smoke = TrialVerification.Has("-red-meridian-smoke") || TrialVerification.Has("-orbital-modified-smoke") || TrialVerification.Has("-orbital-solo-smoke");
            if (!smoke)
                return;

            if (!CheckFlightAndGates() || !CheckPropellantTuning() || !CheckHandlingTuning() || !CheckDebrisImpact() || !CheckManeuverRumble() || !CheckDebrisWarnings())
            {
                Debug.LogError("RED MERIDIAN SMOKE FAILED: shuttle handling or gate rules.");
                Application.Quit(1);
                return;
            }

            Time.timeScale = 8f;
        }

        private void ResetTrial(bool arm = false)
        {
            timing.Reset();
            ghost?.Reset();
            craft.Reset(Gates[0]);
            arcade?.Reset(arm, craft.Position);
            rotation = Vector2.zero;
            translation = Vector3.zero;
            holdPosition = smokeRecovering = threatened = false;
            debrisTime = 0f;
            view.SetEnvironmentTime(0f);
            view.Debris?.Draw(debrisTime);
            view.Debris?.ResetWarnings();
            view.SetPose(craft, true);
            feedback.Reset();
            UpdateTargetGate();
        }

        private bool CanReturnFromTrial => arcade == null && (timing.Finished || craft.Impact.Crashed) && TrialInput.HasMenu && !DevPanel.BlocksControls;

        private void Update()
        {
            if (DevPanel.BlocksControls)
            {
                rotation = Vector2.zero;
                translation = Vector3.zero;
                return;
            }
            if (smoke || arcadeSmoke || orbitalSmoke || !focused)
                return;


            var pad = TrialInput.Pad;
            if (CanReturnFromTrial && (Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true))
            {
                ReturnToMenu();
                return;
            }
            (Vector2 attitude, Vector2 strafe) = TrialInput.ReadOrbitalSticks(pad);
            float thrust = TrialInput.ReadTriggerAxis(pad);
            rotation = new Vector2(TrialInput.Blend(Axis(KeyCode.A, KeyCode.D), attitude.x),
                TrialInput.Blend(Axis(KeyCode.DownArrow, KeyCode.UpArrow), attitude.y));
            translation = new Vector3(TrialInput.Blend(Axis(KeyCode.Z, KeyCode.C), strafe.x),
                TrialInput.Blend(Axis(KeyCode.Q, KeyCode.E), strafe.y), TrialInput.Blend(Axis(KeyCode.S, KeyCode.W), thrust));
            bool holdPressed = Input.GetKey(KeyCode.Space) || pad?.leftShoulder.isPressed == true;
            if (holdPressed)
                holdPosition = true;
            else if (translation.sqrMagnitude > .075f * .075f)
                holdPosition = false;

            if (arcade != null && !arcade.Armed &&
                (translation.z > .2f || holdPressed || pad?.buttonSouth.wasPressedThisFrame == true))
                arcade.Arm();
        }

        private static float Axis(KeyCode negative, KeyCode positive) =>
            (Input.GetKey(positive) ? 1f : 0f) - (Input.GetKey(negative) ? 1f : 0f);

        private void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            if (!hasFocus)
            {
                rotation = Vector2.zero;
                translation = Vector3.zero;
            }
        }

        private void FixedUpdate()
        {
            if (DevPanel.BlocksControls || (!focused && !smoke && !arcadeSmoke && !orbitalSmoke))
                return;

            float dt = Time.fixedDeltaTime;
            if (arcade != null)
            {
                StepArcade(dt);
                return;
            }
            if (timing.Finished || craft.Impact.Crashed || (smoke && !SetSmokeControls(dt)))
                return;

            craft.Step(rotation, translation, holdPosition, dt);
            debrisTime += dt;
            if (view.Debris?.Resolve(craft, debrisTime, dt) == true)
                timing.AddCollision(debris: true);
            if (craft.GateContact)
                timing.AddCollision();
            if (craft.Impact.Crashed)
            {
                UpdateTargetGate();
                if (smoke)
                {
                    Debug.LogError($"RED MERIDIAN SMOKE FAILED: crashed at gate {timing.Next}.");
                    Application.Quit(1);
                }
                return;
            }
            int before = timing.Next;
            bool crossed = timing.Step(craft.PreviousPosition, craft.Position, dt);
            ghost.RecordStep(before, craft.Position, craft.Attitude);
            if (crossed)
            {
                GateCleared();
                if (smoke && timing.Finished)
                    VerifySmokeFinish();
            }
        }

        private void StepArcade(float dt)
        {
            if (!arcade.BeginStep(dt))
                return;
            if (arcadeSmoke || orbitalSmoke)
            {
                if (arcade.Player.Active)
                {
                    GuideSmokePilot(orbitalSmoke ? 42f : 38f);
                }
                else
                {
                    translation = Vector3.zero;
                    holdPosition = true;
                }
            }

            debrisTime = arcade.RaceTime;
            bool hit = false;
            if (arcade.Player.Active)
            {
                craft.Step(rotation, translation, holdPosition, dt);
                hit = view.Debris?.Resolve(craft, debrisTime, dt) == true;
            }
            if (arcade.Step(new RaceMotion(craft.PreviousPosition, craft.Position, debrisContact: hit,
                gateContact: craft.GateContact, crashed: craft.Impact.Crashed), dt))
                GateCleared();
            else if (arcade.Player.Retired)
                UpdateTargetGate();
            if (arcade.Player.Impact)
                craft.SlowForContact();
            if (arcadeSmoke && arcade.Over)
            {
                if (course.Laps > 1)
                    Debug.Log($"{course.Name} player remaining propellant: {craft.Budget:F0} m/s.");
                arcade.VerifyFinish(course.Laps > 1 ? course.Name : "RED MERIDIAN");
            }
            if (seasonEvent != null && seasonEvent.Mode != TitanMode.OpenRace && arcade.Over && !settlementAttempted)
            {
                SettleEvent();
                if (orbitalSmoke && seasonEvent.Combined)
                    CombinedVerification.RaceFinished(seasonEvent.Round, arcade, settled);
                else if (orbitalSmoke && seasonEvent.Mode == TitanMode.Cup)
                    CombinedVerification.OrbitalCupFinished(settled, arcade);
                else if (orbitalSmoke)
                    OrbitalVerification.RaceFinished(seasonEvent, arcade, settled);
            }
        }

        private void SettleEvent()
        {
            settlementAttempted = true;
            try
            {
                TitanResult result = TitanResult.FromRace(seasonEvent.Route, arcade);
                result.hullDamage = craft.ImpactDamage;
                settled = seasonEvent.Settle(result);
                settlementError = settled ? null : "Entry already settled or changed. Return to the orbital garage.";
            }
            catch (System.Exception error) when (error is System.IO.IOException || error is System.UnauthorizedAccessException)
            {
                settlementError = "Results could not be saved. Select Return to racing hub to retry.";
                Debug.LogWarning(error.Message);
            }
        }

        bool IRacePauseActions.CanRestart => seasonEvent == null || seasonEvent.Mode == TitanMode.OpenRace || arcade?.Over != true;
        string IRacePauseActions.ResultMessage => settlementError;
        void IRacePauseActions.RestartRace() => ResetTrial(arm: true);
        void IRacePauseActions.ReturnToRacingHub() => ReturnToMenu();

        private void ReturnToMenu()
        {
            if (seasonEvent == null)
            {
                if (arcade == null)
                    TitanHub.ReturnFromRace(TitanMode.ModifiedTrial, ChampionshipKind.Orbital);
                else
                    TrialInput.OpenMenu();
                return;
            }
            if (arcade?.Over == true && !settled && settlementError != null && settlementError.StartsWith("Results"))
            {
                SettleEvent();
                if (!settled && settlementError.StartsWith("Results"))
                    return;
            }
            TitanHub.ReturnFromOrbital(seasonEvent.Mode, seasonEvent.Combined);
        }

        private void GateCleared()
        {
            UpdateTargetGate();
            if (!timing.Finished)
                feedback.PlayGateChime();
        }

        private void UpdateTargetGate()
        {
            int target = craft.Impact.Crashed || arcade?.Player.Retired == true ? -1 : timing.ActiveGateIndex;
            view.SetTargetGate(target);
            if ((smoke || arcadeSmoke || orbitalSmoke) && !view.TargetLightsMatch(target))
            {
                Debug.LogError($"Orbital race lit the wrong gate. Expected {target}.");
                Application.Quit(1);
            }
        }

        private void OnDisable() => haptics.Stop();

        private void LateUpdate()
        {
            view.SetPose(craft, false);
            view.SetEnvironmentTime(debrisTime);
            view.Debris?.Draw(debrisTime);
            threatened = view.Debris?.DrawWarnings(craft.Position, craft.Velocity, debrisTime,
                !timing.Finished && !craft.Impact.Crashed && !DevPanel.BlocksControls && (arcade == null || !arcade.Over)) == true;
            bool flying = !craft.Impact.Crashed && !DevPanel.BlocksControls && (focused || smoke || arcadeSmoke || orbitalSmoke) &&
                (arcade == null || (arcade.Armed && arcade.Countdown <= 0f && arcade.Player.Active));
            feedback.SetThrust(flying ? craft.LocalThrust : Vector3.zero);
            haptics.Update(flying && focused && !timing.Finished,
                RumbleThrust(craft.LocalThrust, rotation, holdPosition));
            arcade?.Render();
            ghost?.Draw(Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime), visible: !craft.Impact.Crashed);
            smokeGhostSeen |= smoke && ghost.Visible;
        }

        internal static float RumbleThrust(Vector3 localThrust, Vector2 attitude, bool braking)
        {
            const float maneuverScale = .40f;
            if (!braking)
            {
                if (attitude.sqrMagnitude > .075f * .075f)
                    localThrust *= maneuverScale;
                else
                {
                    localThrust.x *= maneuverScale;
                    localThrust.y *= maneuverScale;
                }
            }
            return localThrust.magnitude / ShuttleFlight.ForwardAcceleration;
        }

        private void OnGUI()
        {
            if (view == null)
                return;

            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 576f);
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;

            RaceHud.Orbital.DrawRaceControl(width, course.Name.ToUpperInvariant(), timing, ghost, arcade);
            RaceHud.Orbital.DrawOrbitalFlight(width, height, craft, threatened, holdPosition);
            RaceHud.Orbital.DrawRaceState(width, height, timing, arcade, arcade?.Armed == false, craft.Impact.Crashed);
            bool returnToHub = CanReturnFromTrial && RaceHud.Orbital.DrawTimeTrialReturn(width, height, timing);

            GUI.matrix = previous;
            if (returnToHub)
                ReturnToMenu();
        }

        private bool SetSmokeControls(float dt)
        {
            smokeTime += dt;
            float limit = course.Laps > 1 ? 450f : build.Career ? OrbitalSeasonCourses.TimeLimit : RedMeridianCourse.ArcadeTimeLimit;
            if (smokeTime > limit)
            {
                Debug.LogError($"RED MERIDIAN SMOKE FAILED: gate {timing.Next}, position {craft.Position}.");
                Application.Quit(1);
                return false;
            }

            GuideSmokePilot(smokeRestarted ? 29f : 38f);
            return true;
        }

        private void GuideSmokePilot(float speed)
        {
            RaceGate gate = Gates[timing.Next];
            Vector3 target = RivalGuidance.Target(gate, Vector2.zero, craft.Position, 20f, ref smokeRecovering);
            bool verifyCrash = orbitalSmoke && seasonEvent.Mode == TitanMode.Championship &&
                seasonEvent.Round == (seasonEvent.Combined ? 1 : 0) && timing.Next == 2 && craft.ImpactDamage == 0;
            if (!verifyCrash && view.Debris != null)
                target = view.Debris.Avoid(timing.NextPhysicalGate, craft.Position, target, smokeRecovering);
            bool combinedQualifier = orbitalSmoke && seasonEvent.Combined && seasonEvent.Round < CombinedCircuit.RoundCount - 1;
            translation = ShuttleRival.Guide(craft, gate, target, combinedQualifier && !verifyCrash ? speed + 1.5f : speed);
            if (course.Laps > 1)
            {
                Vector3 local = Quaternion.Inverse(craft.Attitude) * (target - craft.Position);
                rotation = new Vector2(
                    Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg / 65f, -1f, 1f),
                    Mathf.Clamp(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg / 55f, -1f, 1f));
                holdPosition = smokeRecovering && Vector3.Dot(craft.Velocity, target - craft.Position) < 0f &&
                    craft.Velocity.magnitude > 15f;
            }
        }

        private void VerifySmokeFinish()
        {
            for (int i = 1; i < timing.Splits.Length; i++)
            {
                if (timing.Splits[i] <= timing.Splits[i - 1])
                {
                    Debug.LogError("RED MERIDIAN SMOKE FAILED: splits must increase.");
                    Application.Quit(1);
                    return;
                }
            }

            if (smokeRestarted)
            {
                if (!smokeGhostSeen || ghost.NewBest || ghost.Best.OfficialTime >= timing.AdjustedTime || !ghost.CheckReload())
                {
                    Debug.LogError("Red Meridian did not preserve and replay the best after a slower effort.");
                    Application.Quit(1);
                    return;
                }
                Debug.Log($"RED MERIDIAN SMOKE PASS: best {ghost.Best.finishTime:F2}s; slower {timing.Elapsed:F2}s; saved ghost replayed.");
                if (TrialVerification.Has("-orbital-solo-smoke"))
                {
                    smoke = false;
                    focused = true;
                    StartCoroutine(TrialVerification.CheckSoloReturn(ChampionshipKind.Orbital));
                    return;
                }
                Application.Quit(0);
                return;
            }

            if (!ghost.NewBest || !ghost.CheckReload())
            {
                Debug.LogError("Red Meridian could not save and reload its first record.");
                Application.Quit(1);
                return;
            }
            Debug.Log($"RED MERIDIAN FINISH 1: {timing.Elapsed:F2}s");
            smokeRestarted = true;
            smokeTime = 0f;
            ResetTrial();
            if (!ghost.HasPlayback || timing.Next != 0 || timing.Elapsed != 0f || timing.Splits[^1] != 0f ||
                craft.Velocity != Vector3.zero || craft.PropellantFraction != 1f ||
                Gates[0].IsPast(craft.Position))
            {
                Debug.LogError("RED MERIDIAN SMOKE FAILED: stale restart state.");
                Application.Quit(1);
            }
        }

        private static bool CheckDebrisImpact()
        {
            if (!OrbitalDebris.Sweep(new Vector3(-80, 0, 0), new Vector3(80, 0, 0), 10f, out float hit) ||
                !Mathf.Approximately(hit, .4375f) ||
                OrbitalDebris.Sweep(new Vector3(-80, 12, 0), new Vector3(80, 12, 0), 10f, out _))
                return false;

            var craft = new ShuttleFlight(build: new OrbitalRaceBuild(false, false, 12));
            craft.Reset(RedMeridianCourse.Gates[0]);
            craft.Step(Vector2.zero, Vector3.forward, false, 3f);
            float speed = craft.Velocity.magnitude;
            float braking = craft.BrakingAcceleration;
            bool damage = craft.HitDebris(craft.Position, -craft.Velocity, 12f, 4f);
            return damage && craft.HullDamage > 12 && craft.ImpactDamage > 0 &&
                craft.Velocity.magnitude < speed && craft.BrakingAcceleration < braking &&
                !craft.HitDebris(craft.Position, Vector3.back, 12f, 4.1f);
        }

        private static bool CheckDebrisWarnings()
        {
            const float radius = 18f;
            Vector2 Warning(float speed, float distance, float lateral, out bool intercept)
            {
                Vector3 relative = new(lateral, 0f, -distance);
                Vector3 velocity = Vector3.forward * speed;
                Vector3 near = relative + velocity * 2.25f;
                float closing = OrbitalDebris.ClosingSpeed(relative, near);
                float lead = OrbitalDebris.WarningLead(closing);
                var forecast = OrbitalDebris.WarningAppearance(relative, near, relative + velocity * lead,
                    radius, closing, lead);
                intercept = forecast.Intercept;
                return forecast.Appearance;
            }

            Vector2 fast = Warning(100f, 325f, 0f, out bool fastClose);
            Vector2 slow = Warning(30f, 325f, 0f, out _);
            Vector2 urgent = Warning(100f, 100f, 0f, out bool urgentClose);
            Vector2 offPath = Warning(100f, 100f, 56f, out bool offPathClose);
            Vector2 grazing = Warning(100f, 100f, 24f, out bool grazingClose);
            Vector2 receding = Warning(-100f, 100f, 0f, out bool recedingClose);
            return fast.x > .20f && slow.x == 0f && !fastClose &&
                urgentClose && urgent.x > fast.x && urgent.y > fast.y &&
                !offPathClose && offPath.x <= .17f && offPath.y == 0f &&
                !grazingClose && grazing.x < .28f &&
                !recedingClose && receding.x <= .17f && receding.y == 0f;
        }

        private static bool CheckManeuverRumble()
        {
            Vector3 drive = Vector3.forward * ShuttleFlight.ForwardAcceleration;
            Vector3 strafe = Vector3.right * ShuttleFlight.TranslationAcceleration;
            return Mathf.Approximately(RumbleThrust(drive, Vector2.zero, false), 1f) &&
                Mathf.Approximately(RumbleThrust(drive, Vector2.right, false), .4f) &&
                Mathf.Approximately(RumbleThrust(strafe, Vector2.zero, false), .4f * strafe.magnitude / drive.magnitude) &&
                Mathf.Approximately(RumbleThrust(drive, Vector2.right, true), 1f) &&
                RumbleThrust(Vector3.zero, Vector2.right, false) == 0f;
        }

        private static bool CheckHandlingTuning()
        {
            RaceGate[] Gates = RedMeridianCourse.Gates;
            var tuning = new OrbitalHandling();
            var tuned = new ShuttleFlight(tuning);
            var stock = new ShuttleFlight();
            const float dt = .5f;
            Vector3 input = new(.5f, .5f, .5f);

            tuning.SideThrusterPower = .65f;
            tuned.Reset(Gates[0]);
            stock.Reset(Gates[0]);
            tuned.Step(Vector2.zero, input, false, dt);
            stock.Step(Vector2.zero, input, false, dt);
            if (!Mathf.Approximately(tuned.LocalThrust.x, stock.LocalThrust.x * .65f) ||
                !Mathf.Approximately(tuned.LocalThrust.y, stock.LocalThrust.y) ||
                !Mathf.Approximately(tuned.LocalThrust.z, stock.LocalThrust.z))
                return false;

            tuning.BrakeStrength = 1.35f;
            tuned.Reset(Gates[0]);
            stock.Reset(Gates[0]);
            tuned.Step(Vector2.zero, Vector3.forward, false, 3f);
            stock.Step(Vector2.zero, Vector3.forward, false, 3f);
            tuned.Step(Vector2.zero, Vector3.zero, true, dt);
            stock.Step(Vector2.zero, Vector3.zero, true, dt);
            return tuned.Velocity.sqrMagnitude > 0f &&
                Mathf.Approximately(tuned.LocalThrust.magnitude, stock.LocalThrust.magnitude * 1.35f);
        }

        private static bool CheckPropellantTuning()
        {
            var tuning = new ControllerTuning();
            tuning.Fuel.Set(FuelChannel.OrbitalCapacity, .75f);
            tuning.Fuel.Set(FuelChannel.OrbitalThrustUse, 1.5f);
            tuning.Fuel.Set(FuelChannel.OrbitalCorrectionUse, .5f);
            var stock = new ShuttleFlight();
            var tuned = new ShuttleFlight(tuning: tuning);
            RaceGate start = RedMeridianCourse.Gates[0];
            stock.Reset(start);
            tuned.Reset(start);
            if (!Mathf.Approximately(tuned.Budget, stock.Budget * .75f))
                return false;

            float stockFuel = stock.Budget;
            float tunedFuel = tuned.Budget;
            stock.Step(Vector2.zero, Vector3.forward, false, 1f);
            tuned.Step(Vector2.zero, Vector3.forward, false, 1f);
            if (stock.Velocity != tuned.Velocity ||
                Mathf.Abs((tunedFuel - tuned.Budget) - 1.5f * (stockFuel - stock.Budget)) > .001f)
                return false;

            stockFuel = stock.Budget;
            tunedFuel = tuned.Budget;
            stock.Step(Vector2.zero, Vector3.right, false, 1f);
            tuned.Step(Vector2.zero, Vector3.right, false, 1f);
            return stock.Velocity == tuned.Velocity &&
                   Mathf.Abs((tunedFuel - tuned.Budget) - .5f * (stockFuel - stock.Budget)) < .001f;
        }

        private static bool CheckFlightAndGates()
        {
            RaceGate[] Gates = RedMeridianCourse.Gates;
            var ship = new ShuttleFlight();
            ship.Reset(Gates[0]);
            ship.Step(Vector2.zero, Vector3.forward, false, 1f);
            Vector3 velocity = ship.Velocity;
            Quaternion nose = ship.Attitude;
            float budget = ship.Budget;
            ship.Step(Vector2.right, Vector3.zero, false, 1f);
            if (ship.Velocity != velocity || ship.Budget != budget ||
                Quaternion.Angle(ship.Attitude, nose) < 60f)
                return false;

            ship.Step(Vector2.zero, Vector3.forward, false, 1f);
            if (Vector3.Dot(ship.Velocity - velocity, ship.Attitude * Vector3.forward) < 14.9f || ship.Budget >= budget)
                return false;

            budget = ship.Budget;
            float speed = ship.Velocity.magnitude;
            ship.Step(Vector2.zero, Vector3.zero, true, .5f);
            if (ship.Velocity.magnitude >= speed || ship.Budget >= budget)
                return false;

            // Even using all ordinary thrust must leave enough authority to stop in three dimensions.
            ship.Reset(Gates[0]);
            for (int i = 0; i < 350; i++)
                ship.Step(Vector2.zero, new Vector3(1f, .5f, 1f), false, .25f);
            if (!ship.OnBrakeReserve || ship.Budget < ship.Velocity.magnitude - .01f)
                return false;
            Vector3 drift = ship.Velocity;
            Vector3 brakeStart = ship.Position;
            ship.Step(Vector2.right, Vector3.forward, true, .25f);
            if (Vector3.Dot(drift - ship.Velocity, drift.normalized) < 3.24f || ship.Velocity == Vector3.zero ||
                Vector3.Distance(brakeStart, ship.Position) < 1f)
                return false;
            for (int i = 0; i < 400 && ship.Velocity != Vector3.zero; i++)
                ship.Step(Vector2.right, Vector3.zero, true, .25f);
            if (ship.Velocity != Vector3.zero || Vector3.Cross(ship.Position - brakeStart, drift.normalized).magnitude > .25f)
                return false;

            var clock = new TimedGates(Gates);
            RaceGate start = Gates[0];
            RaceGate next = Gates[1];
            Vector3 approach = start.Center - 115f * start.Normal;
            Vector3 exit = start.Center + 40f * start.Normal;
            Vector3 outside = start.Orientation * Vector3.right * start.Width;
            bool started = clock.Step(approach, exit, .02f);
            bool repeat = clock.Step(approach, exit, .02f);
            bool skipped = clock.Step(Gates[2].Center - Gates[2].Normal, Gates[2].Center + Gates[2].Normal, .02f);
            return started && !repeat && !skipped && clock.Next == 1 && clock.Elapsed > 0f &&
                   !start.Crosses(exit, approach) && !start.Crosses(approach + outside, exit + outside) &&
                   clock.Step(next.Center - next.Normal, next.Center + next.Normal, .02f);
        }
    }
}
