using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace BurnWindow
{
    public sealed class GroundTimeTrial : MonoBehaviour, IRacePauseActions
    {
        internal const float GridStation = 14f;
        internal const float GridLane = 2.2f;
        private static readonly GroundHandlingProfile GuideSteeringReference = GroundHandlingProfile.Current();
        private GroundCourse course;
        private IGroundVehicle vehicle;
        private GroundSession groundSession;
        private int laps;
        private MotorcycleDriving motorcycle;
        private TimedGates timing;
        private ArcadeRace arcade;
        private GroundRival[] rivals;
        private TrackMiniMap miniMap;
        private Vector3[] rivalPositions;
        private GroundSeasonEvent seasonEvent;
        private bool retrySettlement;
        private string settlementError;
        private TrialGhost ghost;
        private Transform[] wheels;
        private GroundInput input;
        private float station, previousFixedStep, impactAt, offTrackTime;
        private bool launched, snapCamera;
        private bool smoke, secondRun, ghostSeen;
        private bool arcadeSmoke;
        private bool championshipSmoke;
        private float smokeTime, topSpeed, lastSmokeLog;
        private int maxContacts;
        private bool sawBrake, sawShift, sawLean, sawTuck;
        private bool Riding => motorcycle != null;
        private bool ResultsReady => arcade?.Over ?? timing.Finished;
        private GroundRolloverVerification rollCheck;
        private DunehammerVerification offroadCheck;
        private MotorcycleVerification bikeCheck;
        private GroundHandlingVerification handlingCheck;
        private GroundSlideVerification slideCheck;
        private GroundClassVerification classCheck;
        private MotorcycleArcadeVerification bikeArcadeCheck;
        private WheelContactVerification contactCheck;
        private CircuitVerification circuitCheck;
        private GroundRivalPaceVerification rivalPaceCheck;

        private void Awake()
        {
            groundSession = new GroundSession();
            previousFixedStep = Time.fixedDeltaTime;
            Time.fixedDeltaTime = .01f;
            if (TrialVerification.CircuitSmoke)
            {
                circuitCheck = new CircuitVerification(transform);
                Time.timeScale = 6f;
                return;
            }
            if (TrialVerification.WheelContactSmoke)
            {
                contactCheck = new WheelContactVerification(transform);
                Time.timeScale = 6f;
                return;
            }
            if (TrialVerification.RivalPaceSmoke)
            {
                rivalPaceCheck = new GroundRivalPaceVerification(transform);
                Time.timeScale = 6f;
                return;
            }
            if (TrialVerification.BikeArcadeSmoke)
            {
                bikeArcadeCheck = new MotorcycleArcadeVerification(transform);
                Time.timeScale = 6f;
                return;
            }
            if (TrialVerification.GroundClassSmoke)
            {
                classCheck = new GroundClassVerification(transform);
                Time.timeScale = 6f;
                return;
            }
            if (TrialVerification.GroundSlideSmoke)
            {
                slideCheck = new GroundSlideVerification(transform);
                Time.timeScale = 6f;
                return;
            }
            if (TrialVerification.GroundHandlingSmoke)
            {
                handlingCheck = new GroundHandlingVerification(transform);
                Time.timeScale = 6f;
                return;
            }
            seasonEvent = GroundSeasonEvent.Pending;
            GroundSeasonEvent.Pending = null;
            // Season rounds are run on Ringward Dome.
            course = new GroundCourse(transform, seasonEvent != null ? GroundCourse.RingwardDomeIndex :
                TrialVerification.DomeSmokeCourse >= 0 ? TrialVerification.DomeSmokeCourse :
                TrialVerification.DunehammerDrive ? TrialVerification.OffroadCourse : TitanHub.GroundCourseIndex);
            // The dome smoke races run two laps so the long Kraken lap fits the smoke time limit.
            laps = !course.Closed || TrialVerification.GroundSmoke ? 1 : TrialVerification.DomeSmokeCourse >= 0 ? 2 : TitanHub.GroundLaps;
            if (course.IsOffroad)
            {
                // Dunehammer runs at the chosen Ground gravity like the other circuits (Earth by default); Mack found
                // the lighter Offroad balance gravity too floaty.
                if (TrialVerification.DunehammerDrive && course.Closed)
                    laps = course.Length < 2000f ? 4 : course.Length > 3500f ? 2 : 3;
            }
            timing = new TimedGates(course.TimingGates(laps), laps, allowLapSkip: false, missRadius: course.MissRadius);
            bool useBike = seasonEvent == null && TitanHub.GroundMotorcycle;
            Vehicle selected = CareerProfile.Current.SelectedVehicle(Discipline.Ground);
            // Verification runs can put a given car on the grid: -ground-car vanden-v990x.
            int carArgument = Array.IndexOf(TrialVerification.Arguments, "-ground-car");
            if (TrialVerification.Active && carArgument >= 0 && carArgument + 1 < TrialVerification.Arguments.Length &&
                VehicleCatalog.Find(TrialVerification.Arguments[carArgument + 1]) is { Discipline: Discipline.Ground } forced)
                selected = forced;
            // The Dunehammer checks drive the Offroad class car unless another one was asked for.
            else if (course.IsOffroad && TrialVerification.Active && VehicleCatalog.Find("vanden-v740r") is { } offroadCar)
                selected = offroadCar;
            Transform shell;
            (vehicle, shell, wheels) = CreateVehicle(transform, course, useBike, Contact, selected.Paint,
                useBike ? null : selected.CreateGroundHandlingProfile(), groundSession);
            motorcycle = vehicle as MotorcycleDriving;
            vehicle.Reset(Vector3.zero, Quaternion.identity);
            vehicle.DrawWheels(wheels);
            if (RaceLaunch.TakeArcadeDifficulty() is ArcadeDifficulty difficulty)
            {
                int[] ids = seasonEvent?.RivalIds ?? ArcadeRace.DefaultRivals;
                rivals = new GroundRival[ids.Length];
                // Rivals race in the player's class, in the same car.
                Vehicle stock = useBike ? VehicleCatalog.Stock(Discipline.Ground) : selected;
                for (int i = 0; i < rivals.Length; i++)
                    rivals[i] = new GroundRival(transform, course, ids[i], difficulty,
                        groundSession.VehicleProfile(stock.CreateGroundHandlingProfile()), useBike);
                // Motorcycles lap more slowly, so they get longer, and so do longer laps
                // (Kraken Grand Prix takes well over 100 s).
                float lapLimit = Mathf.Max(useBike ? 180f : 100f, course.Length / (useBike ? 11f : 16f));
                // A point-to-point gets the same allowance as one lap of its length.
                float timeLimit = course.Closed ? lapLimit * laps : Mathf.Max(useBike ? 220f : 150f, lapLimit);
                arcade = new ArcadeRace(timing, rivals, difficulty, timeLimit, ids,
                    GridOffset, simulateContacts: false);
                // Only the season venue pays career rewards; the other circuits are for practice.
                if (seasonEvent == null && course.Layout.Index == GroundCourse.RingwardDomeIndex)
                {
                    arcade.CareerDiscipline = Discipline.Ground;
                    arcade.CareerEvent = RaceEvent.Find(Discipline.Ground, 0);
                }
            }
            else
            {
                Transform replay = TrialGhost.CreateModel(shell);
                replay.SetParent(transform, false);
                ghost = new TrialGhost(course.Layout.RecordId(useBike, laps), timing, replay, TrialVerification.Folder);
            }
            smoke = TrialVerification.GroundSmoke;
            if (course.IsOffroad && (TrialVerification.DunehammerDrive || TrialVerification.DomeSmokeCourse >= 0) &&
                vehicle is GroundDriving offroadDriving)
                offroadCheck = new DunehammerVerification(offroadDriving, course, timing);
            arcadeSmoke = TrialVerification.GroundArcadeSmoke;
            championshipSmoke = TrialVerification.GroundChampionshipSmoke;
            Restart();
            if (arcadeSmoke || championshipSmoke)
            {
                if (championshipSmoke && (seasonEvent == null || arcade == null || Riding))
                {
                    TitanVerification.FailGround("The hub did not start a car championship race.");
                    return;
                }
                if (arcade == null)
                {
                    FailArcade("The hub did not start a car Arcade race.");
                    return;
                }
                if (TrialVerification.DomeSmokeCourse >= 0 && !course.IsOffroad && course.MissingKitAssets > 0)
                {
                    FailArcade($"{course.Title} is missing {course.MissingKitAssets} trackside kit models.");
                    return;
                }
                Time.timeScale = 6f;
                Launch();
                return;
            }
            if (TrialVerification.GroundRollSmoke && vehicle is GroundDriving car)
                rollCheck = new GroundRolloverVerification(car, course);
            if (TrialVerification.MotorcycleDynamicsSmoke && Riding)
                bikeCheck = new MotorcycleVerification(motorcycle, course);
            if (smoke)
            {
                Time.timeScale = 6f;
                launched = true;
            }
            if (TrialVerification.DunehammerDrive)
            {
                if (offroadCheck == null)
                {
                    FailDrive("The Dunehammer drive needs a car on the offroad course.");
                    return;
                }
                // Shots runs keep real time so the review cameras see the course settled.
                Time.timeScale = TrialVerification.Has("-dune-shots") ? 1f : 4f;
                launched = true;
            }
        }

        internal static (IGroundVehicle Vehicle, Transform Shell, Transform[] Wheels) CreateVehicle(
            Transform parent, IGroundSurface surface, bool useBike, System.Action<Collision> contact,
            Color? paint = null, GroundHandlingProfile profile = null, GroundSession playerSession = null,
            GroundTuning tuningOverride = null)
        {
            var body = new GameObject(useBike ? MotorcycleDriving.Name : "Ground car");
            body.transform.SetParent(parent, false);
            var chassis = new PhysicsMaterial("Chassis contact")
            {
                dynamicFriction = .12f, staticFriction = .16f, bounciness = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            BoxCollider collider = null;
            if (useBike)
            {
                // The V-280R's teardrop body, high enough off the road to lean past 60 degrees on the tyres.
                var capsule = body.AddComponent<CapsuleCollider>();
                capsule.direction = 2;
                capsule.center = new Vector3(0f, .5f, 0f);
                capsule.radius = .28f;
                capsule.height = 2.15f;
                capsule.material = chassis;
            }
            else
            {
                collider = body.AddComponent<BoxCollider>();
                collider.center = new Vector3(0f, .63f, 0f);
                collider.size = new Vector3(1.80f, .69f, 4.38f);
                collider.material = chassis;
            }
            body.AddComponent<GroundContact>().Report = contact;
            if (useBike)
            {
                (Transform shell, Transform[] wheels, Transform rider) = MotorcycleView.Create(body.transform);
                return (new MotorcycleDriving(body, surface, rider), shell, wheels);
            }

            profile = playerSession?.PlayerProfile(profile) ?? profile ?? GroundHandlingProfile.Club();
            (Transform model, Transform[] carWheels, GroundCarRig rig) = CreateBody(body.transform, paint, profile);
            if (rig != null)
            {
                // Fit the physics to the model: wheel positions and size, ride height, chassis box, hood seat.
                rig.FitCollider(collider, rig.Apply(profile));
                GroundCarView.Add(body, rig.HoodSeat, GroundCarRig.HoodPitch);
            }
            var car = new GroundDriving(body, surface, profile, carWheels, tuningOverride, rig);
            playerSession?.Register(car);
            if (surface is GroundCourse { IsOffroad: true } offroad)
                offroad.TrackCar(car, playerSession != null, car.CopyProfile().WheelRadius);
            return (car, model, carWheels);
        }

        private void OnDisable() => groundSession?.UpdateHaptics(false);

        private void Start()
        {
            if (TrialVerification.Has("-hud-shots"))
                StartCoroutine(HudShots());
        }

        // -hud-shots: whole-screen captures (HUD included) on the grid and mid-race, for reviewing the HUD layout.
        private IEnumerator HudShots()
        {
            string track = course.Title.ToLowerInvariant().Replace(' ', '-');
            foreach ((string name, float seconds) in new[] { ("grid", 1.5f), ("race", 14f) })
            {
                yield return new WaitForSecondsRealtime(seconds);
                yield return new WaitForEndOfFrame();
                // The screen capture module is left out, so read the back buffer after the frame (IMGUI included).
                RenderTexture.active = null;
                var shot = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
                shot.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
                shot.Apply();
                string path = Path.Combine(TrialVerification.Folder, $"hud-{track}-{name}.bmp");
                File.WriteAllBytes(path, RingwardDomeShots.Bitmap(shot));
                Destroy(shot);
                Debug.Log("HUD review shot " + path);
            }
        }

        private void OnDestroy()
        {
            groundSession?.End();
            miniMap?.Destroy();
            if (previousFixedStep > 0f)
                Time.fixedDeltaTime = previousFixedStep;
        }

        private void Restart()
        {
            timing.Reset();
            ghost?.Reset();
            launched = false;
            input = default;
            impactAt = float.NegativeInfinity;
            smokeTime = lastSmokeLog = 0f;
            ghostSeen = sawBrake = sawShift = sawLean = sawTuck = false;
            topSpeed = 0f;
            maxContacts = 0;
            // In a race the player starts at the back of the grid and has to work through the field.
            Vector3 back = GridSlot(PlayerSlot);
            Reposition(arcade == null ? 8f : GridStation + back.z, arcade == null ? 0f : GridLane + back.x);
            arcade?.Reset(false, vehicle.Body.position);
            haveBefore = false;
            course.SetGate(0);
            course.ResetOffroadEffects();
            offroadCheck?.Reset();
        }

        private int PlayerSlot => rivals?.Length ?? 0;

        private static Vector3 GridSlot(int slot) => new(slot % 2 == 1 ? -2f * GridLane : 0f, 0f, -8f * (slot / 2) - 2f * (slot % 2));

        // Rival grid positions measured from pole (GroundRival.Reset places them from there). The player takes
        // the last slot, so rival n starts in slot n - 1.
        private Vector3 GridOffset(int rival)
        {
            int slot = rival - 1;
            if (slot >= PlayerSlot)
                slot++;
            return course.Gates[0].Orientation * GridSlot(slot);
        }

        private void Reposition(float at, float lane = 0f)
        {
            station = at;
            GroundCourse.Frame frame = course.Sample(at);
            vehicle.Reset(frame.At(lane, Riding ? .26f : .25f), frame.Rotation);
            offTrackTime = 0f;
            snapCamera = true;
            Physics.SyncTransforms();
        }

        internal static float RejoinStation(GroundCourse course, float station, int next)
        {
            // Rejoin before the pending checkpoint and beyond the last one already credited.
            int gates = course.GateStations.Length;
            if (course.Closed)
            {
                float from = course.GateStations[(next + gates - 1) % gates] + 1f;
                float span = Mathf.Repeat(course.GateStations[next % gates] - 23f - from, course.Length);
                float along = Mathf.Repeat(station - 10f - from, course.Length);
                if (along > span)
                    along = along > (span + course.Length) * .5f ? 0f : span;
                return Mathf.Repeat(from + along, course.Length);
            }
            next = Mathf.Min(next, gates - 1);
            float previous = next == 0 ? 0f : course.GateStations[next - 1] + 1f;
            return Mathf.Max(previous, Mathf.Min(station - 10f, course.GateStations[next] - 23f));
        }

        // Where a verification car left the course, for tuning the AI line.
        private void LogRejoin(Vector3 position)
        {
            if (offroadCheck == null)
                return;
            GroundCourse.Frame frame = course.Sample(station);
            Debug.Log(System.FormattableString.Invariant(
                $"DUNEHAMMER REJOIN at {Mathf.Repeat(station, course.Length):F0} m: offset {Vector3.Dot(position - frame.Center, frame.Right):F1} m, height {position.y - frame.Center.y:F1} m, upright {Vector3.Dot(vehicle.Body.rotation * Vector3.up, Vector3.up):F2}, speed {vehicle.Speed:F1} m/s"));
        }

        private bool NeedsRejoin(Vector3 position, float dt)
        {
            GroundCourse.Frame frame = course.Sample(station);
            float offset = Mathf.Abs(Vector3.Dot(position - frame.Center, frame.Right));
            bool unsafePosition = offset > course.RoadHalf + 6.2f || position.y < frame.Center.y - 3f ||
                Vector3.Dot(vehicle.Body.rotation * Vector3.up, Vector3.up) < .26f || motorcycle?.Fallen == true;
            offTrackTime = unsafePosition ? offTrackTime + dt : 0f;
            return offTrackTime > 1.25f;
        }

        private void Launch()
        {
            launched = true;
            arcade?.Arm();
        }

        private void Update()
        {
            if (handlingCheck != null || slideCheck != null || classCheck != null || bikeArcadeCheck != null || contactCheck != null || rivalPaceCheck != null || circuitCheck != null || smoke || arcadeSmoke || championshipSmoke ||
                TrialVerification.DunehammerDrive || DevPanel.BlocksControls)
                return;
            if (DevPanel.GroundEditorCapturesKeyboard)
            {
                input = default;
                return;
            }

            var pad = TrialInput.Pad;
            bool confirm = Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true;
            if (ResultsReady)
            {
                if (confirm)
                    ReturnToHub();
                return;
            }

            input = ReadControls(Riding);
            if (!launched && (confirm || input.Throttle > 0f))
                Launch();
        }

        internal static GroundInput ReadControls(bool riding)
        {
            var pad = TrialInput.Pad;
            float keyboard = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
            float raw = pad?.leftStick.x.ReadUnprocessedValue() ?? 0f;
            GroundTuning tuning = riding ? DevPanel.Settings.MotorcycleHandling : DevPanel.Settings.CarHandling;
            float stick = GroundAxis(raw, tuning.Get(GroundChannel.SteeringDeadzone));
            float pitchKeys = (Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
            return new GroundInput
            {
                Steer = TrialInput.Blend(keyboard, stick),
                Throttle = Input.GetKey(KeyCode.W) ? 1f : pad?.rightTrigger.ReadValue() ?? 0f,
                Brake = Input.GetKey(KeyCode.S) ? 1f : pad?.leftTrigger.ReadValue() ?? 0f,
                Handbrake = Input.GetKey(KeyCode.Space) || pad?.rightShoulder.isPressed == true,
                DirectionPedals = !riding,
                RiderWeight = riding ? TrialInput.Blend(pitchKeys,
                    GroundAxis(pad?.rightStick.y.ReadUnprocessedValue() ?? 0f, tuning.Get(GroundChannel.WeightDeadzone))) : 0f
            };
        }

        private static float GroundAxis(float raw, float deadzone) =>
            Mathf.Sign(raw) * Mathf.InverseLerp(deadzone, 1f, Mathf.Abs(raw));

        private Vector3 before;
        private bool haveBefore;

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (contactCheck != null)
            {
                contactCheck.Step(dt);
                return;
            }
            if (circuitCheck != null)
            {
                circuitCheck.Step(dt);
                return;
            }
            if (rivalPaceCheck != null)
            {
                rivalPaceCheck.Step(dt);
                return;
            }
            if (bikeArcadeCheck != null)
            {
                bikeArcadeCheck.Step(dt);
                return;
            }
            if (classCheck != null)
            {
                classCheck.Step(dt);
                return;
            }
            if (slideCheck != null)
            {
                slideCheck.Step(dt);
                return;
            }
            if (handlingCheck != null)
            {
                handlingCheck.Step(dt);
                return;
            }
            if (DevPanel.BlocksControls)
                return;

            if (rollCheck != null)
            {
                rollCheck.Step(dt);
                return;
            }
            if (bikeCheck != null)
            {
                bikeCheck.Step(dt);
                return;
            }
            if (arcade != null)
            {
                StepArcade(dt);
                return;
            }
            Vector3 position = vehicle.Body.position;
            station = course.StationNear(position, station);
            if (launched && !timing.Finished)
            {
                int was = timing.Next;
                if (haveBefore)
                    timing.Step(before, position, dt);
                ghost.RecordStep(was, position, vehicle.Body.rotation);
                if (!timing.Finished)
                    course.SetGate(timing.ActiveGateIndex);
                else
                {
                    course.SetGate(-1);
                    if (smoke)
                    {
                        VerifyFinish();
                        return;
                    }
                }

                if (!timing.Finished && NeedsRejoin(position, dt))
                {
                    if (!Riding || Time.fixedTime - impactAt > 1.6f)
                        timing.AddCollision();
                    LogRejoin(position);
                    Reposition(RejoinStation(course, station, timing.NextPhysicalGate));
                    position = vehicle.Body.position;
                    if (offroadCheck != null)
                        offroadCheck.Rejoins++;
                }
                if (TrialVerification.DunehammerDrive && offroadCheck != null)
                {
                    if (timing.Finished)
                    {
                        VerifyDrive();
                        return;
                    }
                    offroadCheck.Step(dt, station);
                    input = Guide(course, vehicle, station, false, DriveTarget);
                    // -offroad-debug traces the guide four times a second: how a course's AI line goes wrong.
                    if (TrialVerification.Has("-offroad-debug") && Mathf.Repeat(Time.fixedTime, .25f) < dt)
                    {
                        GroundCourse.Frame f = course.Sample(station);
                        Debug.Log(System.FormattableString.Invariant($"OFFROAD TRACE st {station:F1} off {Vector3.Dot(vehicle.Body.position - f.Center, f.Right):F2} dy {vehicle.Body.position.y - f.Center.y:F2} v {vehicle.Speed:F1} steer {input.Steer:F2} thr {input.Throttle:F2} brk {input.Brake:F2} contacts {vehicle.Contacts} up {Vector3.Dot(vehicle.Body.rotation * Vector3.up, Vector3.up):F2}"));
                    }
                    if (offroadCheck.Time > Mathf.Max(200f, course.Length / 13f) * laps)
                    {
                        offroadCheck.Verify(true, out string report);
                        FailDrive($"Timed out at checkpoint {timing.Next}. {report}");
                        return;
                    }
                }
            }
            before = position;
            haveBefore = true;

            if (smoke && launched && !timing.Finished)
            {
                smokeTime += dt;
                topSpeed = Mathf.Max(topSpeed, vehicle.Speed);
                maxContacts = Mathf.Max(maxContacts, vehicle.Contacts);
                sawShift |= vehicle.Gear != "1";
                sawLean |= Riding && Mathf.Abs(motorcycle.Lean) > 20f;
                sawTuck |= Riding && motorcycle.Tuck > .6f;
                input = DriveForVerification();
                sawBrake |= input.Brake > .35f;
                if (smokeTime > lastSmokeLog + 12f)
                {
                    lastSmokeLog = smokeTime;
                    Debug.Log($"GROUND RUN gate {timing.Next}, station {station:F0}, speed {vehicle.Speed:F1}, gear {vehicle.Gear}, penalties {timing.Penalty:F0}");
                }
                if (smokeTime > 160f)
                    Fail($"Timed out at checkpoint {timing.Next}.");
            }

            GroundInput applied = launched && !timing.Finished ? input :
                new GroundInput { Brake = launched ? .6f : 1f };
            vehicle.Step(applied, dt);
        }

        private void StepArcade(float dt)
        {
            bool running = arcade.BeginStep(dt);
            for (int i = 0; i < rivals.Length; i++)
                if (!running || !arcade.RivalActive(i))
                    rivals[i].Hold(dt);

            Vector3 position = vehicle.Body.position;
            station = course.StationNear(position, station);
            if (running)
            {
                bool rejoin = false;
                if (arcade.Player.Active)
                {
                    rejoin = NeedsRejoin(position, dt);
                    if (rejoin)
                    {
                        LogRejoin(position);
                        Reposition(RejoinStation(course, station, timing.NextPhysicalGate));
                        before = position = vehicle.Body.position;
                        if (offroadCheck != null)
                            offroadCheck.Rejoins++;
                    }
                    offroadCheck?.Step(dt, station);
                    if (arcadeSmoke || championshipSmoke)
                        input = Guide(course, vehicle, station, false, 49f, GridLane);
                }
                arcade.Step(new RaceMotion(haveBefore ? before : position, position,
                    crashed: rejoin, routeProgress: course.LegProgress(station, timing.NextPhysicalGate), rejoining: rejoin), dt);
                course.SetGate(arcade.Player.Retired ? -1 : timing.ActiveGateIndex);
                if (arcade.Over)
                {
                    if (seasonEvent != null)
                    {
                        bool settled = SettleRound();
                        if (championshipSmoke && TitanVerification.VerifyGroundRound(seasonEvent, arcade, settled))
                            ReturnToHub();
                    }
                    else if (arcadeSmoke)
                        VerifyArcadeFinish();
                }
            }

            before = position;
            haveBefore = true;
            vehicle.Step(running && arcade.Player.Active ? input : new GroundInput { Brake = launched ? .6f : 1f }, dt);
        }

        private GroundInput DriveForVerification() => Guide(course, vehicle, station, Riding,
            secondRun ? (Riding ? 23f : 29f) : (Riding ? 45f : 49f));

        internal static GroundInput Guide(GroundCourse course, IGroundVehicle vehicle, float station, bool riding,
            float targetSpeed, float lane = 0f, float skill = 1f)
        {
            Vector3 forward = vehicle.Body.rotation * Vector3.forward;
            Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            float look = riding ? 4.8f + vehicle.Speed * .97f :
                vehicle is GroundDriving { Arcade: true } ? Mathf.Lerp(5f, 26f, Mathf.InverseLerp(0, 80f, vehicle.Speed)) :
                Mathf.Lerp(4.5f, 15f, Mathf.InverseLerp(0, 48f, vehicle.Speed));
            Vector3 to = course.Sample(station + look).At(lane) - vehicle.Body.position;
            float angle = Vector3.SignedAngle(flatForward, Vector3.ProjectOnPlane(to, Vector3.up), Vector3.up);
            // Arcade cars corner and brake much harder, and need to see further ahead at their speeds.
            bool arcadeCar = vehicle is GroundDriving { Arcade: true };
            // Less gravity means less grip to plan with.
            float weight = Mathf.Lerp(1f, -Physics.gravity.y / 9.81f, arcadeCar ? .5f : 1f);
            // Dunehammer's ice, loose corners and jumps were tuned planning at 7 m/s^2: keep that margin at Earth gravity.
            if (course.IsOffroad)
                weight = Mathf.Min(weight, Mathf.Lerp(1f, 7f / 9.81f, arcadeCar ? .5f : 1f));
            // The V-280R plans with most of the 2-4 g it can corner at and the 16 m/s^2 it can stop at.
            float cornering = (riding ? 31f * skill * skill : arcadeCar ? 17f * skill * skill : 8.6f * skill * skill) * weight;
            float braking = (riding ? 12.5f : arcadeCar ? 12f : 6.8f) * skill * weight;
            // A Racing class car corners and stops harder than the Club the numbers above were set for.
            if (arcadeCar && vehicle is GroundDriving planned)
            {
                // Planned with a little margin: the extra grip comes with much higher speeds.
                cornering *= Mathf.Lerp(1f, planned.CorneringScale, .8f);
                braking *= planned.BrakingScale;
            }
            // Rival riders look far enough ahead to brake from their speed; skill 1 is the plain solo guide.
            // Past about 290 km/h the stop to a 20 m hairpin is longer than 260 m, so the horizon grows with speed.
            float horizon = arcadeCar || riding
                ? Mathf.Max(260f, vehicle.Speed * vehicle.Speed / (2f * braking) + 40f) : 105f;
            // On loose ground (Dunehammer) the guide plans with the grip under the line, and arrives at jumps and the
            // ford at their advised speeds.
            float looseGrip = vehicle is GroundDriving tyres ? tyres.LooseSurfaceGrip : 0f;
            for (float ahead = 0f; ahead < horizon; ahead += 8f)
            {
                Vector3 a = course.Sample(station + ahead).Forward;
                Vector3 b = course.Sample(station + ahead + 14f).Forward;
                float change = Mathf.Abs(Vector3.SignedAngle(a, b, Vector3.up)) * Mathf.Deg2Rad;
                float surface = course.IsOffroad ? 1f - (1f - course.CentreGrip(station + ahead)) * (1f - looseGrip) : 1f;
                float curveSpeedSquared = cornering * surface * 14f / Mathf.Max(.005f, change);
                // A bike can't hold its full lean grip through a tight hairpin (it has to stand up to drive out),
                // so below 50 m radius it plans with less, down to 70% at 18 m.
                if (riding)
                    curveSpeedSquared *= Mathf.Lerp(.7f, 1f, Mathf.InverseLerp(18f, 50f, 14f / Mathf.Max(.005f, change)));
                float brakingSpeed = Mathf.Sqrt(curveSpeedSquared + 2f * braking * surface * ahead);
                targetSpeed = Mathf.Min(targetSpeed, brakingSpeed);
                float advised = course.AdvisedSpeed(station + ahead);
                if (!float.IsPositiveInfinity(advised))
                    targetSpeed = Mathf.Min(targetSpeed, Mathf.Sqrt(advised * advised + 2f * braking * surface * ahead));
            }
            float steer = Mathf.Clamp(angle / Mathf.Lerp(22f, 10f, vehicle.Speed / 48f), -1f, 1f);
            if (riding)
            {
                Vector3 toTarget = Vector3.ProjectOnPlane(to, Vector3.up);
                Vector3 motion = Vector3.ProjectOnPlane(vehicle.Body.linearVelocity, Vector3.up);
                Vector3 pathHeading = motion.sqrMagnitude > 16f ? Vector3.Lerp(flatForward, motion.normalized, .62f) : flatForward;
                float pathAngle = Vector3.SignedAngle(pathHeading, toTarget, Vector3.up);
                float curvature = 2f * Mathf.Sin(pathAngle * Mathf.Deg2Rad) / Mathf.Max(2f, toTarget.magnitude);
                steer = MotorcycleDriving.StickForCurvature(curvature, vehicle.Speed);
                GroundCourse.Frame frame = course.Sample(station);
                float offset = Mathf.Abs(Vector3.Dot(vehicle.Body.position - frame.Center, frame.Right));
                // Wide of the line: ease off to get back on it (full stick alone is normal in a hairpin).
                float correction = Mathf.InverseLerp(2.2f, 5.5f, offset);
                targetSpeed = Mathf.Lerp(targetSpeed, Mathf.Min(24f * skill, targetSpeed), .6f * correction);
            }
            else if (vehicle is GroundDriving car && car.UsesSpeedSensitiveSteeringLock)
            {
                // Preserve the guide's wheel-angle request as available lock changes with speed.
                float angleRequest = GuideSteeringReference.SteeringLock(car.Speed) *
                    (Mathf.Sign(steer) * Mathf.Pow(Mathf.Abs(steer), GuideSteeringReference.SteeringInputExponent));
                steer = car.StickForSteeringAngle(angleRequest);
            }
            return new GroundInput
            {
                Steer = steer,
                Throttle = Mathf.Clamp01((targetSpeed - vehicle.Speed) * .49f + .12f),
                Brake = Mathf.Clamp01((vehicle.Speed - targetSpeed) * .45f),
                RiderWeight = riding && vehicle.Speed > 13f && Mathf.Abs(angle) < 4f && targetSpeed >= vehicle.Speed - 1f ? .8f : 0f
            };
        }

        private void VerifyFinish()
        {
            bool validTiming = timing.MissedGates == 0 && timing.Collisions == 0;
            bool validRun = secondRun
                ? ghostSeen && !ghost.NewBest
                : topSpeed >= 24f && sawShift && sawBrake && ghost.NewBest && ghost.CheckReload() &&
                    (!Riding || (sawLean && sawTuck));
            if (!validTiming || !validRun || maxContacts != (Riding ? 2 : 4))
            {
                Fail($"Physics or timing check failed: missed={timing.MissedGates}, contacts={timing.Collisions}, tires={maxContacts}, " +
                    $"speed={topSpeed:F1}, shifted={sawShift}, braked={sawBrake}, lean={sawLean}, tuck={sawTuck}, saved={ghost.NewBest}, playback={ghostSeen}.");
                return;
            }
            if (!secondRun)
            {
                Debug.Log($"GROUND {(Riding ? "BIKE" : "CAR")} FIRST TIME {timing.AdjustedTime:F2}");
                secondRun = true;
                Restart();
                launched = true;
            }
            else
            {
                Debug.Log($"GROUND {(Riding ? "MOTORCYCLE" : "GROUND")} TIME TRIAL SMOKE PASS: {timing.AdjustedTime:F2}; {maxContacts} loaded tires, acceleration, shifting, braking, saved best and ghost playback.");
                Time.timeScale = 1f;
                smoke = false;
                StartCoroutine(TrialVerification.CheckSoloReturn(ChampionshipKind.Ground));
            }
        }

        private static void Fail(string message)
        {
            Debug.LogError($"GROUND GROUND TIME TRIAL SMOKE FAIL: {message}");
            Application.Quit(1);
        }

        private void VerifyArcadeFinish()
        {
            bool allFinished = true;
            foreach (ArcadeRace.Entry entry in arcade.Standings)
            {
                TimedGates result = entry.Timing;
                allFinished &= result.Finished && !entry.Retired;
                Debug.Log($"GROUND ARCADE {ArcadeRace.Names[entry.Index]}: {result.Elapsed:F2}s + {result.Penalty:F0}s; " +
                    $"gate {result.Next}/{result.Gates.Length}.");
            }
            if (!allFinished)
            {
                FailArcade("A racer did not clear every checkpoint.");
                return;
            }
            if (offroadCheck != null)
            {
                bool passed = offroadCheck.Verify(false, out string report);
                Debug.Log("DUNEHAMMER ARCADE PLAYER: " + report);
                if (!passed)
                {
                    FailArcade("Dunehammer checks failed. " + report);
                    return;
                }
            }
            Debug.Log("GROUND ARCADE SMOKE PASS: all four racers finished.");
            Application.Quit(0);
        }

        // The solo Dunehammer laps aim for the V-740R's top end; the guide slows for corners, jumps and the ford.
        private const float DriveTarget = 80f;

        private void VerifyDrive()
        {
            bool passed = offroadCheck.Verify(true, out string report);
            string sky = TrialVerification.Has("-night") ? "night" : "day";
            if (!passed)
            {
                FailDrive(report);
                return;
            }
            Debug.Log($"DUNEHAMMER DRIVE SMOKE PASS ({course.Title}, {sky}, gravity {-Physics.gravity.y:F1}): " + report);
            Application.Quit(0);
        }

        private static void FailDrive(string message)
        {
            Debug.LogError("DUNEHAMMER DRIVE SMOKE FAIL: " + message);
            Application.Quit(1);
        }

        private static void FailArcade(string message)
        {
            Debug.LogError("GROUND ARCADE SMOKE FAILED: " + message);
            Application.Quit(1);
        }

        internal void Contact(Collision collision)
        {
            if (rollCheck != null)
            {
                rollCheck.Contact(collision);
                return;
            }

            if (bikeCheck != null)
            {
                bikeCheck.Contact(collision);
                return;
            }

            if (!launched || timing.Finished || arcade?.Countdown > 0f || arcade?.Player.Retired == true ||
                collision.relativeVelocity.magnitude < 6f ||
                Time.fixedTime - impactAt < 1.4f)
                return;
            // Off road, the chassis touching the ground on a landing or a whoop is not a crash.
            if (course.IsOffroad && course.IsSurface(collision.collider))
                return;
            if (offroadCheck != null)
                Debug.Log($"DUNEHAMMER contact with {collision.collider.name} at station {station:F0}, {collision.relativeVelocity.magnitude:F1} m/s");

            bool wasFallen = motorcycle?.Fallen == true;
            motorcycle?.Hit(collision);
            if (wasFallen)
                return;
            timing.AddCollision();
            impactAt = Time.fixedTime;
        }

        private void LateUpdate()
        {
            if (handlingCheck != null || slideCheck != null || classCheck != null || bikeArcadeCheck != null || contactCheck != null || rivalPaceCheck != null || circuitCheck != null)
                return;

            groundSession.UpdateHaptics(launched && !ResultsReady && (arcade == null || arcade.Player.Active));
            vehicle.DrawWheels(wheels);
            arcade?.Render();
            ghost?.Draw(Mathf.Clamp(Time.time - Time.fixedTime, 0f, Time.fixedDeltaTime));
            ghostSeen |= ghost?.Visible == true;
            Camera camera = course.Camera;
            Transform body = vehicle.Body.transform;
            Vector3 heading = Vector3.ProjectOnPlane(body.forward, Vector3.up).normalized;
            if (heading.sqrMagnitude < .1f)
                heading = course.Sample(station).Forward;
            Vector3 velocity = Vector3.ProjectOnPlane(vehicle.Body.linearVelocity, Vector3.up);
            if (velocity.sqrMagnitude > 36f && Vector3.Dot(velocity, heading) > 0f)
                heading = Vector3.Lerp(heading, velocity.normalized, .28f).normalized;
            // The bike's chase view sits low and close, so the road rushes past; it banks a little with the lean.
            Vector3 aim = body.position + Vector3.up * (Riding ? .95f : 1.32f);
            Vector3 desired = aim - heading * (Riding ? 5.3f : 7.4f) + Vector3.up * (Riding ? 1.5f : 2.8f);
            if (Physics.Linecast(aim, desired, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.attachedRigidbody != vehicle.Body)
                desired = hit.point + hit.normal * .33f;

            float dt = Mathf.Min(Time.unscaledDeltaTime, .05f);
            float blend = snapCamera ? 1f : 1f - Mathf.Exp((Riding ? -12f : -22f) * dt);
            bool switched = GroundCamera.ReadSwitch();
            if (!GroundCamera.Place(camera, vehicle.Body, heading, Riding, snapCamera || switched))
            {
                camera.transform.position = Vector3.Lerp(camera.transform.position, desired, switched ? 1f : blend);
                Vector3 look = aim + heading * 9f - camera.transform.position;
                Vector3 viewUp = Riding ? Quaternion.AngleAxis(-motorcycle.Lean * .3f, look) * Vector3.up : Vector3.up;
                camera.transform.rotation = Quaternion.Slerp(camera.transform.rotation, Quaternion.LookRotation(look, viewUp), blend);
            }
            camera.fieldOfView = Mathf.Lerp(camera.fieldOfView,
                GroundSpeedFx.FieldOfView(vehicle.Speed, Riding), blend);
            GroundSpeedFx.Show(camera, vehicle.Speed);
            if (switched)
                GroundSpeedFx.Announce(camera);
            snapCamera = false;
        }

        private void OnGUI()
        {
            if (timing == null || PauseMenu.FreeLookActive)
                return;
            float scale = Mathf.Min(Screen.width / 1024f, Screen.height / 576f);
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            RaceHud hud = RaceHud.Ground;
            hud.DrawRaceControl(width, course.Title, timing, ghost, arcade);
            hud.DrawGround(width, height, vehicle);
            miniMap ??= hud.CreateMiniMap(course);
            if (rivals != null)
            {
                rivalPositions ??= new Vector3[rivals.Length];
                for (int i = 0; i < rivals.Length; i++)
                    rivalPositions[i] = rivals[i].Body.position;
            }
            hud.DrawMiniMap(hud.GroundMapRect(width, height), miniMap, vehicle.Body.position, rivalPositions);
            hud.DrawRaceState(width, height, timing, arcade, !launched, false, readyText: Riding ? "READY TO RIDE" : "READY TO DRIVE");
            bool exit = ResultsReady && !DevPanel.BlocksControls && hud.DrawTimeTrialReturn(width, height, timing, settlementError);
            GUI.matrix = previous;
            if (exit)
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
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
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
            if (championshipSmoke)
                Time.timeScale = 1f;
            TitanHub.ReturnFromRace(seasonEvent != null ? TitanMode.Championship : TitanMode.ModifiedTrial,
                ChampionshipKind.Ground);
        }

        bool IRacePauseActions.CanRestart => seasonEvent == null || !ResultsReady;
        string IRacePauseActions.ResultMessage => settlementError ?? ghost?.SaveError;
        void IRacePauseActions.RestartRace() => Restart();
        void IRacePauseActions.ReturnToRacingHub() => ReturnToHub();

        private static readonly string[] WheelNames = { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" };

        // Each car's model comes from its profile: the Vanden V-720R (Sports, tools/blender/vanden_v720r.py),
        // the V-990X (Racing, tools/blender/vanden_v990x.py) or the V-740R (Offroad, tools/blender/vanden_v740r.py).
        // The model sets the car's geometry: CreateBody reads its wheel hubs, wheel size and body size into a
        // GroundCarRig, and the physics is fitted to that. Exposed suspension parts move with the wheels
        // (GroundSuspensionLinks). Its origin is 0.23 m above the ground at rest.
        private static (Transform, Transform[], GroundCarRig) CreateBody(Transform root, Color? paint,
            GroundHandlingProfile profile)
        {
            float wheelRadius = profile.WheelRadius;
            var prefab = Resources.Load<GameObject>(profile.Model);
            if (prefab == null)
                return GreyBox(root, paint, wheelRadius);
            // The imported root carries Unity's FBX axis conversion, so it hangs under a clean body transform,
            // through an offset that centres the model between its wheels.
            string modelName = prefab.name;
            var shell = new GameObject(modelName + " body").transform;
            shell.SetParent(root, false);
            var offset = new GameObject(modelName + " centring").transform;
            offset.SetParent(shell, false);
            Instantiate(prefab, offset, false).name = modelName + " model";
            var cache = new System.Collections.Generic.Dictionary<string, Material>();
            foreach (Renderer renderer in shell.GetComponentsInChildren<Renderer>())
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    string key = materials[i] != null ? materials[i].name : "";
                    if (!cache.TryGetValue(key, out Material material))
                        cache[key] = material = CarMaterial(key, paint);
                    materials[i] = material;
                }
                renderer.sharedMaterials = materials;
            }
            foreach (Collider collider in shell.GetComponentsInChildren<Collider>())
                Destroy(collider);

            var meshes = new Transform[WheelNames.Length];
            Vector3 centre = Vector3.zero;
            for (int i = 0; i < WheelNames.Length; i++)
            {
                meshes[i] = FindChild(shell, WheelNames[i]);
                if (meshes[i] == null)
                {
                    Destroy(shell.gameObject);
                    return GreyBox(root, paint, wheelRadius);
                }
                centre += shell.InverseTransformPoint(meshes[i].position) / WheelNames.Length;
            }
            offset.localPosition = new Vector3(-centre.x, 0f, -centre.z);

            // Read the layout before the wheels move: wheel size, body and canopy bounds in body space.
            float radius = 0f;
            Bounds body = default, canopy = default;
            bool haveBody = false;
            foreach (Renderer renderer in shell.GetComponentsInChildren<Renderer>())
            {
                Bounds local = LocalBounds(shell, renderer);
                if (System.Array.Exists(meshes, wheel => renderer.transform.IsChildOf(wheel)))
                {
                    radius = Mathf.Max(radius, local.extents.y);
                    continue;
                }
                if (renderer.name.StartsWith("Canopy"))
                    canopy = local;
                if (haveBody)
                    body.Encapsulate(local);
                else
                {
                    body = local;
                    haveBody = true;
                }
            }

            var wheels = new Transform[WheelNames.Length];
            var hubs = new Vector3[WheelNames.Length];
            for (int i = 0; i < WheelNames.Length; i++)
            {
                // DrawWheels drives the hub's local position and rotation, so the mesh hangs under a clean hub.
                var hub = new GameObject("Wheel hub").transform;
                hub.SetParent(shell, false);
                hub.localPosition = hubs[i] = shell.InverseTransformPoint(meshes[i].position);
                meshes[i].SetParent(hub, true);
                wheels[i] = hub;
            }
            GroundSuspensionLinks.Attach(shell, wheels);
            return (shell, wheels, new GroundCarRig(hubs, radius, body, canopy));
        }

        private static Bounds LocalBounds(Transform space, Renderer renderer)
        {
            Bounds world = renderer.bounds;
            var local = new Bounds(space.InverseTransformPoint(world.center), Vector3.zero);
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = world.center + Vector3.Scale(world.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                local.Encapsulate(space.InverseTransformPoint(corner));
            }
            return local;
        }

        private static (Transform, Transform[], GroundCarRig) GreyBox(Transform root, Color? paint, float wheelRadius)
        {
            (Transform shell, Transform[] wheels) = CreateGreyBox(root, paint, wheelRadius);
            return (shell, wheels, null);
        }

        private static Transform FindChild(Transform parent, string name)
        {
            foreach (Transform child in parent.GetComponentsInChildren<Transform>(true))
                if (child.name == name)
                    return child;
            return null;
        }

        // Car materials are named <model>_<part>, such as V720R_Paint or V990X_Gunmetal.
        internal static Material CarMaterial(string name, Color? paint)
        {
            static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out Color c) ? c : Color.magenta;
            string part = name.Substring(name.IndexOf('_') + 1);
            (Color color, float gloss, float metal, Color emission) = part switch
            {
                _ when part.StartsWith("Paint") => (paint ?? Hex("8C202B"), .55f, 0f, Color.black),
                _ when part.StartsWith("Livery_Ivory") => (Hex("E3D9C2"), .5f, 0f, Color.black),
                _ when part.StartsWith("Livery_Burgundy") => (Hex("8C202B"), .55f, 0f, Color.black),
                _ when part.StartsWith("Vent") => (Hex("1E2024"), .5f, .6f, Color.black),
                _ when part.StartsWith("Glass") => (Hex("16191D"), .9f, .2f, Color.black),
                _ when part.StartsWith("Visor") => (Hex("0B0D10"), .95f, .3f, Color.black),
                _ when part.StartsWith("Suit") => (Hex("3A3E44"), .3f, 0f, Color.black),
                _ when part.StartsWith("Tire") || part.StartsWith("Rubber") => (Hex("141516"), .05f, 0f, Color.black),
                _ when part.StartsWith("WheelDisc") => (Hex("2E3237"), .55f, .6f, Color.black),
                _ when part.StartsWith("Spring") => (Hex("C99A2E"), .6f, .8f, Color.black),
                _ when part.StartsWith("Headlight") => (Hex("F4F6FF"), .7f, 0f, new Color(1.6f, 1.6f, 1.7f)),
                _ when part.StartsWith("TailLight") => (Hex("C0140F"), .7f, 0f, new Color(1.8f, .08f, .04f)),
                _ when part.StartsWith("WheelCover") => (Hex("33373C"), .45f, .35f, Color.black),
                _ when part.StartsWith("Emblem") => (Hex("C9C3B4"), .6f, .3f, Color.black),
                _ when part.StartsWith("Gunmetal") => (Hex("4A4E54"), .55f, .7f, Color.black),
                _ when part.StartsWith("Titanium") => (Hex("6B6F75"), .5f, .8f, Color.black),
                _ when part.StartsWith("Gold") => (Hex("C99A2E"), .6f, .8f, Color.black),
                _ when part.StartsWith("Light_White") => (Hex("F4F6FF"), .7f, 0f, new Color(1.6f, 1.6f, 1.7f)),
                _ when part.StartsWith("Light_Red") => (Hex("C0140F"), .7f, 0f, new Color(1.8f, .08f, .04f)),
                _ => (Hex("292D32"), .2f, 0f, Color.black),
            };
            Material material = GroundCourse.Material(color);
            material.name = name;
            material.SetFloat("_Glossiness", gloss);
            material.SetFloat("_Metallic", metal);
            if (emission != Color.black)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }

        // The CR-04 grey box, kept as a fallback if the model asset is missing.
        private static (Transform, Transform[]) CreateGreyBox(Transform root, Color? paint, float wheelRadius)
        {
            GroundCarView.Add(root.gameObject, new Vector3(0f, 1.2f, .42f), 4f);
            var shell = new GameObject("CR-04 body").transform;
            shell.SetParent(root, false);
            Material bodyPaint = GroundCourse.Material(paint ?? new Color(.035f, .44f, .39f));
            Material trim = GroundCourse.Material(paint.HasValue ? paint.Value * .54f : new Color(.028f, .24f, .22f));
            Material ivory = GroundCourse.Material(new Color(.86f, .77f, .55f));
            Material black = GroundCourse.Material(new Color(.044f, .052f, .056f));
            Material glass = GroundCourse.Material(new Color(.115f, .24f, .265f));
            Material chrome = GroundCourse.Material(new Color(.57f, .64f, .60f));
            Material red = GroundCourse.Material(new Color(.89f, .19f, .08f));
            Material rubber = GroundCourse.Material(new Color(.057f, .062f, .065f));

            void Panel(string name, Vector3 at, Vector3 size, Material material, float pitch = 0f) =>
                GroundCourse.Box(shell, name, at, size, Quaternion.Euler(pitch, 0, 0), material);
            Panel("Floor pan", new Vector3(0, .41f, 0), new Vector3(1.75f, .27f, 4.28f), black);
            Panel("Body", new Vector3(0, .66f, -.04f), new Vector3(1.87f, .45f, 4.08f), bodyPaint);
            Panel("Nose", new Vector3(0, .65f, 1.67f), new Vector3(1.79f, .23f, 1.22f), bodyPaint, 6f);
            Panel("Nose intake", new Vector3(0, .58f, 2.25f), new Vector3(.8f, .16f, .08f), black);
            Panel("Rear valance", new Vector3(0, .55f, -2.05f), new Vector3(1.94f, .18f, .26f), black);
            Panel("Cockpit", new Vector3(0, .99f, -.19f), new Vector3(1.33f, .37f, 1.52f), glass);
            Panel("Windscreen", new Vector3(0, 1.01f, .55f), new Vector3(1.3f, .09f, .56f), glass, 31f);
            Panel("Rear glass", new Vector3(0, 1.02f, -1.01f), new Vector3(1.3f, .09f, .64f), glass, -24f);
            Panel("Roof", new Vector3(0, 1.21f, -.25f), new Vector3(1.4f, .12f, 1.14f), ivory);
            Panel("Tail stripe", new Vector3(0, .895f, -1.64f), new Vector3(.29f, .032f, .65f), ivory);
            Panel("Rear spoiler", new Vector3(0, 1.005f, -1.93f), new Vector3(1.8f, .085f, .31f), trim);

            var wheels = new Transform[4];
            for (int side = 0; side < 2; side++)
            {
                float sign = side == 0 ? -1f : 1f;
                Panel("Sill", new Vector3(.95f * sign, .51f, 0), new Vector3(.1f, .12f, 1.86f), ivory);
                Panel("Tail lamp", new Vector3(.62f * sign, .76f, -2.095f), new Vector3(.45f, .115f, .07f), red);
                Panel("Head lamp", new Vector3(.66f * sign, .686f, 2.209f), new Vector3(.35f, .12f, .08f), ivory, 6f);
                Panel("Quarter panel", new Vector3(.91f * sign, .76f, -1.38f), new Vector3(.27f, .23f, 1.36f), trim);
                Panel("Front fender", new Vector3(.91f * sign, .735f, 1.38f), new Vector3(.24f, .2f, 1.31f), bodyPaint);
                for (int axle = 0; axle < 2; axle++)
                {
                    int index = axle * 2 + side;
                    var hub = new GameObject("Wheel hub").transform;
                    hub.SetParent(shell, false);
                    wheels[index] = hub;
                    Cylinder(hub, "Tire", Vector3.zero, wheelRadius, .30f, rubber);
                    Cylinder(hub, "Alloy", new Vector3(sign * .147f, 0, 0), .233f, .035f, chrome);
                    Cylinder(hub, "Hub cap", new Vector3(sign * .167f, 0, 0), .095f, .023f, black);
                    for (int lug = 0; lug < 5; lug++)
                    {
                        float angle = lug * 2f * Mathf.PI / 5f;
                        Vector3 at = new(sign * .17f, .144f * Mathf.Sin(angle), .144f * Mathf.Cos(angle));
                        Cylinder(hub, "Wheel lug", at, .026f, .022f, black);
                    }
                }
            }
            return (shell, wheels);
        }

        private static void Cylinder(Transform parent, string name, Vector3 at, float radius, float width, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.SetLocalPositionAndRotation(at, Quaternion.Euler(0f, 0f, 90f));
            part.transform.localScale = new Vector3(radius * 2f, width * .5f, radius * 2f);
            part.GetComponent<Renderer>().sharedMaterial = material;
            Collider collider = part.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
        }
    }

    internal sealed class GroundContact : MonoBehaviour
    {
        internal System.Action<Collision> Report;
        private void OnCollisionEnter(Collision collision) => Report?.Invoke(collision);
    }
}
