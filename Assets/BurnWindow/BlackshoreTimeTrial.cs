using UnityEngine;

namespace BurnWindow
{
    public sealed class BlackshoreTimeTrial : MonoBehaviour, IRacePauseActions
    {
        private RotorcraftFlight craft;
        private TimedGates timing;
        private TitanEvent titanEvent;
        private TitanRoute route;
        private TitanBuild build;
        private bool settlementAttempted;
        private bool settled;
        private string settlementError;
        private BlackshoreGraybox view;
        private BlackshoreAudio audioRig;
        private ArcadeRace arcade;
        private bool arcadeSmoke;
        private bool titanSmoke;
        private bool smokeRecovering;
        private bool launched;
        private bool focused = true;
        private readonly FlightHaptics haptics = new();
        private RotorcraftControls controls;

        private bool smoke;
        private TrialGhost ghost;
        private bool smokeGhostSeen;
        private bool smokeRestarted;
        private float smokeTime;

        private bool Finished => timing.Finished;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Time.fixedDeltaTime = 1f / 60f;
            titanEvent = TitanEvent.Pending;
            TitanEvent.Pending = null;
            int courseIndex = titanEvent?.Route ?? 0;
            route = TitanRoutes.All[courseIndex];
            build = titanEvent?.Build ?? default;
            timing = new TimedGates(route.Layout(titanEvent?.Branch ?? false), route.Laps);
            craft = new RotorcraftFlight(build, route.Terrain, DevPanel.Settings);
            view = new BlackshoreGraybox(transform, route, timing.Layout, build);
            craft.Obstacles = view.Obstacles;
            audioRig = new BlackshoreAudio(view.Camera.transform, DevPanel.Settings.BlackshoreAudio);
            audioRig.SetFocused(focused);
            if (RaceLaunch.TakeArcadeDifficulty() is ArcadeDifficulty difficulty)
            {
                RaceGate start = timing.Gates[0];
                int[] ids = titanEvent?.RivalIds ?? ArcadeRace.DefaultRivals;
                var rivals = new IArcadeRival[ids.Length];
                for (int i = 0; i < ids.Length; i++)
                    rivals[i] = view.CreateRival(ids[i], difficulty, start);
                arcade = new ArcadeRace(timing, rivals, difficulty, rivalIds: ids)
                {
                    CareerDiscipline = Discipline.Atmospheric,
                    CareerEvent = RaceEvent.Find(Discipline.Atmospheric, courseIndex)
                };
            }
            else
                ghost = new TrialGhost(titanEvent?.ModifiedRecord ?? TrialCourses.BlackshoreRecord,
                    timing, view.CreateGhost(), TrialVerification.Folder);
            ResetTrial(false);
            if (TrialVerification.Has("-titan-impact-smoke"))
                StartCoroutine(TrialVerification.CheckGateImpact(timing.Layout[0], view.Obstacles, craft.Impact,
                    view.ImpactEffects, () => ResetTrial(false), orbital: false));

            titanSmoke = titanEvent != null && arcade != null && (TitanVerification.Active || CombinedVerification.Active);
            arcadeSmoke = arcade != null && (TrialVerification.Has("-blackshore-arcade-smoke") || TrialVerification.Has("-titan-circuit-smoke"));
            if (arcadeSmoke || titanSmoke)
            {
                Time.timeScale = 8f;
                ResetTrial(true);
                return;
            }

            smoke = TrialVerification.Has("-blackshore-smoke") || TrialVerification.Has("-titan-modified-smoke") || TrialVerification.Has("-titan-solo-smoke");
            if (!smoke)
                return;

            if (!CheckGateRules() || !CheckFlightPace() || !CheckAttitudeControls() || !CheckSoundMix())
            {
                Debug.LogError("Blackshore smoke test failed gate, flight, or sound mix checks.");
                Application.Quit(1);
                return;
            }
            Time.timeScale = 8f;
            ResetTrial(true);
        }

        private void ResetTrial(bool launch)
        {
            craft.Reset(timing.Gates[0]);
            timing.Reset();
            ghost?.Reset();
            arcade?.Reset(launch, craft.Position);
            launched = launch;
            smokeRecovering = false;
            controls = default;
            audioRig.Reset();
            view.SetPose(craft, true);
            UpdateTargetGate();
        }

        private bool CanReturnFromTrial => arcade == null && (timing.Finished || craft.Impact.Crashed) && TrialInput.HasMenu && !DevPanel.BlocksControls;

        private void Update()
        {
            if (DevPanel.BlocksControls)
            {
                controls = default;
                return;
            }
            if (smoke || arcadeSmoke || titanSmoke || !focused)
                return;

            var pad = TrialInput.Pad;
            if (CanReturnFromTrial && (Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true))
            {
                ReturnToMenu();
                return;
            }
            controls = TrialInput.ReadRotorcraft(pad);
            if (!launched && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) ||
                              Input.GetKeyDown(KeyCode.UpArrow) || controls.Power > .2f ||
                              pad?.buttonSouth.wasPressedThisFrame == true))
            {
                launched = true;
                arcade?.Arm();
            }

            controls.Bank = TrialInput.Blend(Axis(KeyCode.A, KeyCode.D, KeyCode.LeftArrow, KeyCode.RightArrow), controls.Bank);
            controls.Climb = TrialInput.Blend(Axis(KeyCode.LeftControl, KeyCode.Space, KeyCode.Q, KeyCode.E), controls.Climb);
            controls.Power = TrialInput.Blend(Axis(KeyCode.S, KeyCode.W, KeyCode.DownArrow, KeyCode.UpArrow), controls.Power);
            controls.Boost |= TrialInput.KeyboardBoost;
        }

        private static float Axis(KeyCode negative, KeyCode positive, KeyCode alternateNegative, KeyCode alternatePositive)
        {
            int up = Input.GetKey(positive) || Input.GetKey(alternatePositive) ? 1 : 0;
            int down = Input.GetKey(negative) || Input.GetKey(alternateNegative) ? 1 : 0;
            return up - down;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            focused = hasFocus;
            audioRig?.SetFocused(hasFocus);
            if (!focused)
                controls = default;
        }

        private void FixedUpdate()
        {
            if (DevPanel.BlocksControls || !launched || (!focused && !smoke && !arcadeSmoke && !titanSmoke))
                return;

            float dt = Time.fixedDeltaTime;
            if (arcade != null)
            {
                StepArcade(dt);
                return;
            }
            if (Finished || craft.Impact.Crashed)
                return;
            if (smoke)
                SetSmokeControls(dt);

            craft.Step(controls, dt);
            timing.ObserveTerrain(craft.TerrainContact);
            if (craft.GateContact)
                timing.AddCollision();
            if (craft.Impact.Crashed)
            {
                UpdateTargetGate();
                if (smoke)
                {
                    Debug.LogError($"BLACKSHORE SMOKE FAILED: crashed at gate {timing.Next}.");
                    Application.Quit(1);
                }
                return;
            }
            int before = timing.Next;
            bool crossed = timing.Step(craft.PreviousPosition, craft.Position, dt);
            ghost.RecordStep(before, craft.Position, craft.Attitude);
            if (crossed)
                OnGateCrossed();
        }

        private void StepArcade(float dt)
        {
            if (!arcade.BeginStep(dt))
                return;
            if (arcade.Player.Active)
            {
                if (arcadeSmoke && route.Laps == 1)
                {
                    RaceGate gate = timing.Gates[timing.Next];
                    controls = RotorcraftRival.Guide(craft, gate.Center + gate.Normal * 9f, 1f);
                }
                else if (titanSmoke || arcadeSmoke)
                {
                    RaceGate gate = timing.Gates[timing.Next];
                    bool circuitSeason = titanSmoke && route.Laps > 1;
                    Vector2 line = Vector2.zero;
                    if (circuitSeason)
                    {
                        RaceGate next = timing.Gates[Mathf.Min(timing.Next + 1, timing.Gates.Length - 1)];
                        line.x = Mathf.Clamp(Vector3.Cross(gate.Normal, next.Normal).y * 16f + 7f, -12f, 15f);
                        line.y = 2f;
                    }
                    Vector3 target = RivalGuidance.Target(gate, line, craft.Position, 13f, ref smokeRecovering);
                    float power = route.Terrain.IsCanyon ? .42f : route.Laps > 1 ? .55f : 1f;
                    bool boost = false;
                    if (circuitSeason)
                    {
                        Vector3 offset = target - craft.Position;
                        float heading = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
                        Vector3 local = Quaternion.Inverse(gate.Orientation) * (craft.Position - gate.Center);
                        // Use the available power on a lined-up circuit approach and ease off while lining up.
                        if (Mathf.Abs(Mathf.DeltaAngle(craft.Heading, heading)) < 17f &&
                            Mathf.Abs(local.y) < gate.InnerHalfHeight - 4f)
                        {
                            power = 1f;
                            boost = -local.z > 80f && timing.Next > 3 && craft.Heat < .4f;
                        }
                    }
                    controls = RotorcraftRival.Guide(craft, target, smokeRecovering ? -.30f : power);
                    controls.Boost = boost && !smokeRecovering;
                }
                craft.Step(controls, dt);
            }

            bool crossed = arcade.Step(new RaceMotion(craft.PreviousPosition, craft.Position, craft.TerrainContact,
                gateContact: craft.GateContact, crashed: craft.Impact.Crashed), dt);
            if (crossed || arcade.Over || craft.Impact.Crashed)
                UpdateTargetGate(playChime: crossed);
            if (arcade.Player.Impact)
                craft.SlowForContact();
            if (arcadeSmoke && arcade.Over)
            {
                if (arcade.Player.Timing.Finished && !CheckGateChimes())
                    return;
                arcade.VerifyFinish(route.Laps > 1 ? route.Name : "BLACKSHORE");
            }
            if (titanEvent != null && titanEvent.Mode != TitanMode.OpenRace && arcade.Over && !settlementAttempted)
            {
                SettleEvent();
                if (titanSmoke && titanEvent.Combined)
                    CombinedVerification.RaceFinished(titanEvent.Round, arcade, settled);
                else if (titanSmoke)
                    TitanVerification.RaceFinished(titanEvent, arcade, settled);
            }
        }

        private void SettleEvent()
        {
            settlementAttempted = true;
            try
            {
                TitanResult result = TitanResult.FromRace(titanEvent.Route, arcade);
                result.hullDamage = craft.Impact.Damage;
                settled = titanEvent.Settle(result);
                settlementError = settled ? null : "Entry already settled or changed. Return to the Titan hub.";
            }
            catch (System.Exception error) when (error is System.IO.IOException || error is System.UnauthorizedAccessException)
            {
                settlementError = "Results could not be saved. Select Return to racing hub to retry.";
                Debug.LogWarning(error.Message);
            }
        }

        bool IRacePauseActions.CanRestart => titanEvent == null || titanEvent.Mode == TitanMode.OpenRace || arcade?.Over != true;
        string IRacePauseActions.ResultMessage => settlementError;
        void IRacePauseActions.RestartRace() => ResetTrial(true);
        void IRacePauseActions.ReturnToRacingHub() => ReturnToMenu();

        private void ReturnToMenu()
        {
            if (titanEvent == null)
            {
                if (arcade == null)
                    TitanHub.ReturnFromRace(TitanMode.ModifiedTrial, ChampionshipKind.Titan);
                else
                    TrialInput.OpenMenu();
                return;
            }

            if (titanEvent.Mode != TitanMode.OpenRace && arcade?.Over == true && !settled &&
                (settlementError == null || settlementError.StartsWith("Results")))
            {
                SettleEvent();
                if (!settled && settlementError.StartsWith("Results"))
                    return;
            }
            TitanHub.ReturnFromRace(titanEvent.Mode, titanEvent.Combined ? ChampionshipKind.Combined : ChampionshipKind.Titan);
        }

        private void OnGateCrossed()
        {
            UpdateTargetGate(playChime: true);

            if (!Finished || !smoke)
                return;

            if (!CheckGateChimes())
                return;
            for (int i = 1; i < timing.Splits.Length; i++)
            {
                if (timing.Splits[i] <= timing.Splits[i - 1])
                {
                    Debug.LogError("Blackshore smoke test found a non-increasing gate split.");
                    Application.Quit(1);
                    return;
                }
            }
            if (!smokeRestarted)
            {
                if (!ghost.NewBest || !ghost.CheckReload())
                {
                    Debug.LogError("Blackshore could not save and reload its first record.");
                    Application.Quit(1);
                    return;
                }
                Debug.Log($"BLACKSHORE FINISH 1: {timing.Elapsed:F2}s");
                smokeRestarted = true;
                ResetTrial(true);
                smokeTime = 0f;
                if (!ghost.HasPlayback || timing.Next != 0 || timing.Elapsed != 0f || timing.Splits[^1] != 0f ||
                    audioRig.GateChimes != 0 ||
                    timing.Gates[0].IsPast(craft.Position))
                {
                    Debug.LogError("Blackshore smoke test found stale restart state.");
                    Application.Quit(1);
                }
                return;
            }
            if (!smokeGhostSeen || ghost.NewBest || ghost.Best.OfficialTime >= timing.AdjustedTime || !ghost.CheckReload())
            {
                Debug.LogError("Blackshore did not preserve and replay the best after a slower effort.");
                Application.Quit(1);
                return;
            }
            Debug.Log($"BLACKSHORE SMOKE PASS: best {ghost.Best.finishTime:F2}s; slower {timing.Elapsed:F2}s; saved ghost replayed.");
            if (TrialVerification.Has("-titan-solo-smoke"))
            {
                smoke = false;
                focused = true;
                StartCoroutine(TrialVerification.CheckSoloReturn(ChampionshipKind.Titan));
                return;
            }
            Application.Quit(0);
        }

        private bool CheckGateChimes()
        {
            if (audioRig.GateChimes == timing.Gates.Length - 1 - timing.SkippedGates)
                return true;

            Debug.LogError("Blackshore smoke test expected one chime for each new target gate.");
            Application.Quit(1);
            return false;
        }

        private static bool CheckSoundMix()
        {
            var idle = new BlackshoreMix(0f, false);
            var full = new BlackshoreMix(RotorcraftFlight.FullPowerSpeed, false);
            var boost = new BlackshoreMix(RotorcraftFlight.BurstSpeed, true);
            return idle.Wind == 0f && full.Rotor > idle.Rotor && full.RotorPitch > idle.RotorPitch &&
                   full.Wind > idle.Wind && full.Boost == 0f && boost.Boost > 0f &&
                   BlackshoreSounds.Gate.length < .3f;
        }

        private void UpdateTargetGate(bool playChime = false)
        {
            int target = craft.Impact.Crashed || arcade?.Player.Retired == true ? -1 : timing.ActiveGateIndex;
            view.SetTargetGate(target);
            if (playChime && target >= 0)
                audioRig.PlayGateChime();
            if ((smoke || arcadeSmoke) && !view.TargetLightsMatch(target))
            {
                Debug.LogError($"Blackshore smoke test found incorrect lighting for target gate {target}.");
                Application.Quit(1);
            }
        }

        private void OnDisable() => haptics.Stop();

        private void LateUpdate()
        {
            bool flying = launched && !Finished && !craft.Impact.Crashed &&
                (arcade == null || (arcade.Countdown <= 0f && arcade.Player.Active));
            haptics.Update(flying && focused && !DevPanel.BlocksControls, craft.IsBoosting ? 1f : 0f);
            view.SetPose(craft, false, flying);
            audioRig.FollowFlight(flying ? craft.Speed : 0f, flying && craft.IsBoosting, Mathf.Min(Time.deltaTime, .05f));
            arcade?.Render();
            ghost?.Draw((craft.RenderFraction - 1f) * Time.fixedDeltaTime, visible: !craft.Impact.Crashed);
            smokeGhostSeen |= smoke && ghost.Visible;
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

            RaceHud.Titan.DrawRaceControl(width, route.Name.ToUpperInvariant(), timing, ghost, arcade);
            float clearance = craft.Position.y - route.Terrain.Surface(craft.Position.x, craft.Position.z);
            RaceHud.Titan.DrawTitanFlight(width, height, craft, clearance);
            RaceHud.Titan.DrawRaceState(width, height, timing, arcade, !launched, craft.Impact.Crashed);
            bool returnToHub = CanReturnFromTrial && RaceHud.Titan.DrawTimeTrialReturn(width, height, timing);

            GUI.matrix = previous;
            if (returnToHub)
                ReturnToMenu();
        }

        private void SetSmokeControls(float dt)
        {
            smokeTime += dt;
            if (smokeTime > 120f)
            {
                Debug.LogError($"Blackshore smoke test timed out at gate {timing.Next} from {craft.Position}.");
                Application.Quit(1);
            }

            RaceGate gate = timing.Gates[timing.Next];
            Vector3 target = titanEvent == null ? gate.Center + gate.Normal * 9f :
                RivalGuidance.Target(gate, Vector2.zero, craft.Position, 13f, ref smokeRecovering);
            float power = route.Laps > 1 ? (smokeRestarted ? .42f : .65f) : (smokeRestarted ? .55f : 1f);
            controls = RotorcraftRival.Guide(craft, target, smokeRecovering ? -.30f : power);
        }

        private static bool CheckFlightPace()
        {
            var sample = new RotorcraftFlight();
            sample.Reset();
            sample.Step(new RotorcraftControls { Power = 1f }, 2f);
            bool fullPower = Mathf.Approximately(sample.Speed, RotorcraftFlight.FullPowerSpeed);
            sample.Step(new RotorcraftControls { Power = 1f, Boost = true }, 1f);
            bool reachedBurst = sample.IsBoosting && Mathf.Approximately(sample.Speed, RotorcraftFlight.BurstSpeed);
            sample.Step(new RotorcraftControls { Power = -1f, Boost = true }, 1f);
            bool brakingCutsBoost = !sample.IsBoosting && sample.Speed < RotorcraftFlight.FullPowerSpeed;

            sample.Reset();
            var boost = new RotorcraftControls { Power = 1f, Boost = true };
            for (int i = 0; i < 220; i++)
                sample.Step(boost, 1f / 60f);
            bool heatCutsBoost = sample.BurstLimited && !sample.IsBoosting;
            float halfTank = sample.BoostFuel;
            if (Mathf.Abs(halfTank - RotorcraftFlight.BoostCapacity * .5f) > .025f)
                return false;
            for (int i = 0; i < 300; i++)
                sample.Step(default, 1f / 60f);
            if (sample.BurstLimited || sample.BoostFuel != halfTank)
                return false;
            for (int i = 0; i < 235; i++)
                sample.Step(boost, 1f / 60f);
            if (sample.IsBoosting || sample.BoostFuel > .001f)
                return false;

            sample.Reset();
            sample.Step(boost, 1f / 60f);
            sample.Step(default, 1f / 60f);
            var tuning = new ControllerTuning();
            tuning.Fuel.Set(FuelChannel.TitanBoostCapacity, .75f);
            tuning.Fuel.Set(FuelChannel.TitanHeatBuildup, 1.5f);
            var tuned = new RotorcraftFlight(tuning: tuning);
            tuned.Reset();
            bool scaledCapacity = Mathf.Approximately(tuned.BoostFuel, RotorcraftFlight.BoostCapacity * .75f);
            tuned.Step(boost, 1f);
            bool scaledHeat = Mathf.Approximately(tuned.Heat, .45f);
            return fullPower && reachedBurst && brakingCutsBoost && heatCutsBoost && !sample.IsBoosting &&
                   scaledCapacity && scaledHeat;
        }

        private static bool CheckAttitudeControls()
        {
            var sample = new RotorcraftFlight();
            sample.Reset();
            float initialHeight = sample.Position.y;
            float initialHeading = sample.Heading;
            sample.Step(new RotorcraftControls { Pitch = 1f }, .2f);
            bool pitchesDown = sample.Pitch > 0f && sample.Position.y < initialHeight;

            sample.Reset();
            sample.Step(new RotorcraftControls { Climb = 1f, Yaw = 1f }, .2f);
            if (!pitchesDown || sample.Pitch != 0f || sample.Bank != 0f ||
                sample.Position.y <= initialHeight || sample.Heading <= initialHeading ||
                sample.Speed != RotorcraftFlight.CruiseSpeed)
                return false;

            sample.Reset();
            const float step = 1f / 60f;
            var input = new RotorcraftControls { Bank = 1f, Pitch = -1f };
            sample.Step(input, step);
            float initialBank = -sample.Bank;
            float initialPitch = -sample.Pitch;
            sample.Step(input, step);
            if (initialBank <= 0f || initialPitch <= 0f ||
                -sample.Bank - initialBank <= initialBank || -sample.Pitch - initialPitch <= initialPitch)
                return false;

            for (int frame = 2; frame < 18; frame++)
                sample.Step(input, step);
            if (sample.Bank > -39f || sample.Pitch > -14f)
                return false;

            input.Bank = -1f;
            input.Pitch = 1f;
            sample.Step(input, step);
            if (sample.Bank >= -36f || sample.Pitch >= -12f)
                return false;
            for (int frame = 1; frame < 30; frame++)
                sample.Step(input, step);
            if (sample.Bank < 40f || sample.Pitch < 15f)
                return false;

            sample.Reset();
            sample.Step(default, step);
            return sample.Bank == 0f && sample.Pitch == 0f;
        }

        private static bool CheckGateRules()
        {
            Vector3 center = BlackshoreCourse.Centers[0];
            Vector3 normal = BlackshoreCourse.Normal(0);
            Vector3 right = Vector3.Cross(Vector3.up, normal);
            Vector3 before = center - normal * 40f;
            Vector3 after = center + normal * 40f;
            Vector3 outside = right * BlackshoreCourse.GateWidth;
            return BlackshoreCourse.Gates[0].Crosses(before, after) &&
                   !BlackshoreCourse.Gates[0].Crosses(after, before) &&
                   !BlackshoreCourse.Gates[0].Crosses(before + outside, after + outside) &&
                   !BlackshoreCourse.Gates[0].Crosses(before, before + normal);
        }
    }
}
