using UnityEngine;

namespace BurnWindow
{
    internal sealed class GroundRival : IArcadeRival
    {
        internal const float LeadArcadePace = 74f;
        private readonly GroundCourse course;
        private readonly GroundDriving car;
        private readonly Transform[] wheels;
        private readonly int id;
        private readonly float pace, preferredLane;
        private float station, lane, offTrackTime, impactAt;
        private bool contact;
        private Vector3 before;

        internal GroundRival(Transform parent, GroundCourse course, int id, ArcadeDifficulty difficulty, GroundHandlingProfile profile)
        {
            this.course = course;
            this.id = id;
            (IGroundVehicle vehicle, _, Transform[] models) =
                GroundTimeTrial.CreateVehicle(parent, course, false, Contact, ArcadeRace.Colors[id], profile);
            car = (GroundDriving)vehicle;
            wheels = models;
            car.Body.name = ArcadeRace.Names[id] + " / " + GroundCourse.Car;
            pace = (car.Arcade ? (id == 1 ? LeadArcadePace : id == 2 ? 68f : 63f) : id == 1 ? 46f : id == 2 ? 42f : 39f) *
                (difficulty == ArcadeDifficulty.Easy ? .87f : difficulty == ArcadeDifficulty.Hard ? 1.06f : 1f);
            preferredLane = id == 1 ? -GroundTimeTrial.GridLane : id == 2 ? GroundTimeTrial.GridLane : 0f;
        }

        public float BoostSeconds => 0f;

        public void Reset(Vector3 gridOffset)
        {
            Vector3 local = Quaternion.Inverse(course.Gates[0].Orientation) * gridOffset;
            impactAt = float.NegativeInfinity;
            Reposition(GroundTimeTrial.GridStation + local.z, GroundTimeTrial.GridLane + local.x);
        }

        private void Reposition(float at, float offset)
        {
            station = at;
            lane = offset;
            offTrackTime = 0f;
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
            bool crashed = Vector3.Dot(car.Body.rotation * Vector3.up, Vector3.up) < .26f || offTrackTime > 1.25f;
            int gate = timing.NextPhysicalGate;
            // How far the car is beyond the pending marker. On a circuit this wraps at the end of the lap.
            float past = station - course.GateStations[gate];
            if (course.Closed)
                past = Mathf.Repeat(past, course.Length);
            bool missedGate = past > 5f && (!course.Closed || past < 60f) && timing.Gates[timing.Next].IsPast(position);
            if (crashed || missedGate)
            {
                Reposition(GroundTimeTrial.RejoinStation(course, station, gate), preferredLane);
                car.Step(new GroundInput { Brake = 1f }, dt);
                return new RaceMotion(before, before, crashed: crashed, routeProgress: course.LegProgress(station, gate), rejoining: true);
            }

            float targetSpeed = pace;
            foreach (RivalTraffic rival in traffic)
            {
                if (!rival.Active || rival.Pilot == id)
                    continue;
                Vector3 separation = rival.Position + rival.Velocity * dt - position;
                float ahead = Vector3.Dot(separation, frame.Forward);
                float across = Vector3.Dot(separation, frame.Right);
                if (ahead <= 0f || ahead > 22f || Mathf.Abs(across) > 2.3f)
                    continue;

                float leadSpeed = Mathf.Max(0f, Vector3.Dot(rival.Velocity, frame.Forward));
                targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(0f, leadSpeed + (ahead - 6f) * 1.25f));
            }

            lane = Mathf.MoveTowards(lane, preferredLane, dt);
            car.Step(GroundTimeTrial.Guide(course, car, station, false, targetSpeed, lane,
                // Slower rivals and easier settings also brake earlier and corner slower.
                pace / LeadArcadePace), dt);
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
        }

        internal void Hold(float dt)
        {
            car.Step(new GroundInput { Brake = 1f }, dt);
            before = car.Body.position;
            contact = false;
        }

        public void OnIncident(RivalIncident incident, float raceTime) { }
        public void Render(bool active) => car.DrawWheels(wheels);
    }
}
