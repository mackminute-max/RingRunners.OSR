using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundRival : IArcadeRival
    {
        internal const float LeadArcadePace = 86f;
        private readonly GroundCourse course;
        private readonly IGroundVehicle car;
        private readonly Transform[] wheels;
        private readonly GroundRacecraft racecraft;
        private readonly int id;
        private readonly bool riding;
        private readonly float pace, drive, preferredLane, recoveryCaution;
        private float station, offTrackTime, stuckTime, impactAt, settleUntil, clock;
        private bool contact;
        private Vector3 before;

        internal Rigidbody Body => car.Body;
        internal RivalTrafficAction Action => racecraft.Action;
        internal int Passes => racecraft.Passes;
        internal int Rejoins { get; private set; }

        internal GroundRival(Transform parent, GroundCourse course, int id, ArcadeDifficulty difficulty,
            GroundHandlingProfile profile, bool riding = false, GroundTuning tuningOverride = null)
        {
            this.course = course;
            this.id = id;
            this.riding = riding;
            (IGroundVehicle vehicle, _, Transform[] models) = GroundTimeTrial.CreateVehicle(parent, course, riding, Contact,
                ArcadeRace.Colors[id], riding ? null : profile, tuningOverride: tuningOverride);
            car = vehicle;
            wheels = models;
            car.Body.name = ArcadeRace.Names[id] + " / " + (riding ? MotorcycleDriving.Name : GroundCourse.Car);

            // The pilot's own speed: the boldest come first.
            RivalTemperament temperament = RivalTemperament.For(id);
            float talent = Mathf.Lerp(1.02f, .96f, Mathf.InverseLerp(34f, 40f, 74f - temperament.OrbitalPace));
            bool arcade = vehicle is GroundDriving { Arcade: true };
            pace = riding ? 46f : arcade ? LeadArcadePace * profile.PaceScale : 50f;
            pace *= talent * (difficulty == ArcadeDifficulty.Easy ? .86f : difficulty == ArcadeDifficulty.Hard ? 1.04f : .97f);
            // How hard it corners and how late it brakes.
            drive = talent * (riding ?
                difficulty == ArcadeDifficulty.Easy ? .9f : difficulty == ArcadeDifficulty.Hard ? 1.04f : .98f :
                difficulty == ArcadeDifficulty.Easy ? .86f : difficulty == ArcadeDifficulty.Hard ? 1.07f : .99f);
            // The banked circuits tip a motorcycle further over, so riders take them more calmly.
            if (riding && course.Closed)
            {
                pace *= .9f;
                drive *= .9f;
            }
            racecraft = new GroundRacecraft(course, id, RivalSkill.For(difficulty), riding ? .4f : 1f);
            recoveryCaution = temperament.RecoveryCaution;
            preferredLane = id % 3 == 1 ? -GroundTimeTrial.GridLane : id % 3 == 2 ? GroundTimeTrial.GridLane : 0f;
        }

        public float BoostSeconds => 0f;

        public void Reset(Vector3 gridOffset)
        {
            Vector3 local = Quaternion.Inverse(course.Gates[0].Orientation) * gridOffset;
            impactAt = float.NegativeInfinity;
            settleUntil = clock = 0f;
            Rejoins = 0;
            racecraft.Reset();
            Reposition(GroundTimeTrial.GridStation + local.z, GroundTimeTrial.GridLane + local.x);
        }

        private void Reposition(float at, float offset)
        {
            station = at;
            offTrackTime = stuckTime = 0f;
            contact = false;
            GroundCourse.Frame frame = course.Sample(at);
            car.Reset(frame.At(offset, .25f), frame.Rotation);
            before = car.Body.position;
            Physics.SyncTransforms();
        }

        public RaceMotion Fly(TimedGates timing, RivalTraffic[] traffic, float raceTime, float dt)
        {
            Vector3 position = car.Body.position;
            station = course.StationNear(position, station);
            GroundCourse.Frame frame = course.Sample(station);
            float offset = Mathf.Abs(Vector3.Dot(position - frame.Center, frame.Right));
            bool offTrack = offset > course.RoadHalf + 6.2f || position.y < frame.Center.y - 3f ||
                (offset > course.RoadHalf && car.Speed < 2f);
            offTrackTime = offTrack ? offTrackTime + dt : 0f;
            // Pinned against something: back to the road.
            stuckTime = raceTime > 3f && car.Speed < 2f ? stuckTime + dt : 0f;
            clock = raceTime;
            bool crashed = car is MotorcycleDriving { Fallen: true } || Vector3.Dot(car.Body.rotation * Vector3.up, Vector3.up) < .26f || offTrackTime > 1.25f ||
                stuckTime > 2.5f;
            int gate = timing.NextPhysicalGate;
            // How far the car is beyond the pending marker. On a circuit this wraps at the end of the lap.
            float past = station - course.GateStations[gate];
            if (course.Closed)
                past = Mathf.Repeat(past, course.Length);
            bool missedGate = past > 5f && (!course.Closed || past < 60f) && timing.Gates[timing.Next].IsPast(position);
            if (crashed || missedGate)
            {
                Rejoins++;
                Reposition(GroundTimeTrial.RejoinStation(course, station, gate), preferredLane);
                car.Step(new GroundInput { Brake = 1f }, dt);
                return new RaceMotion(before, before, crashed: crashed, routeProgress: course.LegProgress(station, gate), rejoining: true);
            }

            float targetSpeed = pace;
            float lane = racecraft.Plan(traffic, position, station, car.Speed, preferredLane, raceTime, dt, ref targetSpeed);
            // After a knock, gather it up before pushing again. Careful pilots take longer.
            float corner = drive * (raceTime < settleUntil ? Mathf.Lerp(.95f, .82f, recoveryCaution) : 1f);
            // Wide of the road: ease off and come back.
            if (offset > course.RoadHalf)
                targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(18f, car.Speed * .85f));
            GroundInput input = GroundTimeTrial.Guide(course, car, station, riding, targetSpeed, lane, corner);
            // Full stick lays a motorcycle past its limit, so riders hold some back.
            if (riding)
                input.Steer = Mathf.Clamp(input.Steer, -.74f, .74f);
            car.Step(input, dt);
            var motion = new RaceMotion(before, position, gateContact: contact,
                routeProgress: course.LegProgress(station, timing.NextPhysicalGate));
            before = position;
            contact = false;
            return motion;
        }

        private void Contact(Collision collision)
        {
            if (collision.relativeVelocity.magnitude < 6f || Time.fixedTime - impactAt < 1.4f)
                return;
            contact = true;
            impactAt = Time.fixedTime;
            settleUntil = clock + Mathf.Lerp(.5f, 1.3f, recoveryCaution);
        }

        internal void Hold(float dt)
        {
            car.Step(new GroundInput { Brake = 1f }, dt);
            before = car.Body.position;
            contact = false;
        }

        public void OnIncident(RivalIncident incident, float raceTime)
        {
            if ((incident & (RivalIncident.CraftContact | RivalIncident.EnvironmentContact)) != 0)
                settleUntil = raceTime + Mathf.Lerp(.5f, 1.3f, recoveryCaution);
        }
        public void Render(bool active) => car.DrawWheels(wheels);
    }
}
