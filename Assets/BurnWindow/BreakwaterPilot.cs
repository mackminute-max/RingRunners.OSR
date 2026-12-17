using UnityEngine;

namespace BurnWindow
{
    internal sealed class BreakwaterPilot : IArcadeRival
    {
        private readonly HoverCourse course;
        private readonly HoverFlight craft;
        private readonly HoverPresentation presentation;
        private readonly int id;
        private readonly float pace;
        private readonly float preview;
        private readonly float heatLimit;
        private float lane;

        internal BreakwaterPilot(HoverCourse course, BreakwaterView view, int id, ArcadeDifficulty difficulty)
        {
            this.course = course;
            this.id = id;
            craft = new HoverFlight(course);
            presentation = new HoverPresentation(view.CreateCraft(id));
            pace = (id == 1 ? 92f : id == 2 ? 87f : 83f) * (difficulty == ArcadeDifficulty.Easy ? .87f :
                difficulty == ArcadeDifficulty.Hard ? 1.06f : 1f);
            preview = difficulty == ArcadeDifficulty.Hard ? 1.16f : difficulty == ArcadeDifficulty.Easy ? .88f : 1f;
            heatLimit = id == 1 ? .90f : id == 2 ? .77f : .62f;
        }

        private int PreferredRoute => id == 1 ? SwitchyardTrack.Service : SwitchyardTrack.Bypass;
        internal int Route => craft.Route;
        public float BoostSeconds => craft.BoostSeconds;
        internal int Landings => craft.Landings;
        internal int MissedLandings => craft.MissedLandings;

        public void Reset(Vector3 gridOffset)
        {
            Quaternion gateSpace = Quaternion.Inverse(course.Gates[0].Orientation);
            Vector3 local = gateSpace * gridOffset;
            craft.Reset(BreakwaterRace.GridStation + local.z, BreakwaterRace.GridLane + local.x);
            lane = craft.Lateral;
            presentation.Draw(craft, snap: true);
        }

        public RaceMotion Fly(TimedGates timing, RivalTraffic[] traffic, float raceTime, float dt)
        {
            HoverCourse.Frame road = course.Sample(craft.Station, craft.Route);
            float desiredLane = id == 1 ? -4.7f : id == 2 ? 3.9f : 6.5f;
            bool serviceCut = course.IsSprint && craft.RouteLocked && craft.Route == SwitchyardTrack.Service &&
                SwitchyardTrack.HasDivider(craft.Station);
            if (serviceCut)
                desiredLane = 0f;
            float trafficBrake = 0f;
            foreach (RivalTraffic rival in traffic)
            {
                if (!rival.Active || rival.Pilot == id)
                    continue;
                Vector3 separation = rival.Position - craft.Position;
                float ahead = Vector3.Dot(separation, road.Forward);
                float across = Vector3.Dot(separation, road.Right);
                if (ahead < 1f || ahead > 22f || Mathf.Abs(across) > 4.5f)
                    continue;

                if (id == 3 || serviceCut)
                    trafficBrake = .22f;
                else
                    desiredLane = Mathf.Clamp(craft.Lateral + (across > 0f ? -7f : 7f), -10f, 10f);
            }

            lane = Mathf.MoveTowards(lane, desiredLane, 8f * dt);
            HoverControls input = Guide(course, craft, lane, pace, preview, serviceCut ? Mathf.Min(heatLimit, .74f) : heatLimit, PreferredRoute);
            input.Brake = Mathf.Max(input.Brake, trafficBrake);
            return craft.Step(input, timing, dt);
        }

        internal static HoverControls Guide(HoverCourse course, HoverFlight craft, float lane, float pace, float preview, float heatLimit,
            int preferredRoute = SwitchyardTrack.Service)
        {
            float station = craft.Station;
            float speed = craft.Speed;
            float lapStation = course.LapStation(station);
            if (course.HasJump && lapStation >= course.Lip - 115f && lapStation < course.Landing)
                return GuideJump(course, craft, lane, pace);
            int route = course.IsSprint && !craft.RouteLocked ? preferredRoute : craft.Route;
            float distance = Mathf.Clamp(speed * .32f, 13f, 34f);
            if (course.IsSprint && !craft.RouteLocked && station >= 218f)
                lane = route == SwitchyardTrack.Service ? -6.4f : 6.4f;
            float width = course.WidthAt(station + distance, route);
            lane = Mathf.Clamp(lane, -width + 4.5f, width - 4.5f);
            Vector3 target = course.Sample(station + distance, route).Surface(lane, HoverCourse.HoverHeight);
            Vector3 offset = target - craft.Position;
            float desired = Mathf.Atan2(offset.x, offset.z) * Mathf.Rad2Deg;
            float headingError = Mathf.DeltaAngle(craft.Heading, desired);
            Vector3 forward = course.Sample(station + 4f, route).Forward;
            float turn = Vector3.Angle(forward, course.Sample(station + Mathf.Max(32f, speed * .74f * preview), route).Forward);
            float corner = Mathf.InverseLerp(9f, 72f, turn);
            float targetSpeed = Mathf.Lerp(pace, 35f, corner);
            float brake = Mathf.Clamp01((speed - targetSpeed - 4f) / 22f);
            float airbrake = speed > 24f ? Mathf.InverseLerp(18f, 49f, Mathf.Abs(headingError)) * .68f : 0f;
            return new HoverControls
            {
                Steer = Mathf.Clamp(headingError / 18f, -1f, 1f),
                Throttle = Mathf.Clamp01(targetSpeed / 89f),
                Brake = brake,
                LeftAirbrake = headingError < 0f ? airbrake : 0f,
                RightAirbrake = headingError > 0f ? airbrake : 0f,
                Boost = heatLimit > 0f && corner < .10f && Mathf.Abs(headingError) < 9f && speed > 43f && craft.Heat < heatLimit
            };
        }

        private static HoverControls GuideJump(HoverCourse course, HoverFlight craft, float lane, float pace)
        {
            float lapStation = course.LapStation(craft.Station);
            float targetStation = craft.Station - lapStation + course.Landing + 45f;
            Vector3 approach = course.Sample(targetStation).Surface(lane * .57f) - craft.Position;
            float heading = Mathf.Atan2(approach.x, approach.z) * Mathf.Rad2Deg;
            float error = Mathf.DeltaAngle(craft.Heading, heading);
            float targetSpeed = Mathf.Clamp(pace, 70f, 80f);
            return new HoverControls
            {
                Steer = Mathf.Clamp(error / 15f, -1f, 1f),
                Throttle = targetSpeed / 89f,
                Brake = Mathf.Clamp01((craft.Speed - targetSpeed - 3f) / 20f)
            };
        }

        public void OnIncident(RivalIncident incident, float raceTime)
        {
            if ((incident & RivalIncident.CraftContact) != 0)
                craft.SlowForContact();
        }

        public void Render(bool active) => presentation.Draw(craft, active: active);
    }

    internal sealed class HoverPresentation
    {
        private readonly Transform model;
        private readonly ThrusterPlume exhaust;
        private Quaternion displayed = Quaternion.identity;
        private readonly Transform leftBrake;
        private readonly Transform rightBrake;

        internal HoverPresentation(Transform model)
        {
            this.model = model;
            leftBrake = model.Find("Left airbrake");
            rightBrake = model.Find("Right airbrake");
            exhaust = new ThrusterPlume(model, "Hover boost", new Vector3(0f, -.16f, -2.79f),
                Vector3.back, new Vector3(.76f, .62f, .87f));
        }

        internal Vector3 Draw(HoverFlight flight, bool active = true, bool snap = false)
        {
            float step = Time.fixedDeltaTime;
            float t = !active || snap || step <= 0f ? 1f : Mathf.Clamp01((Time.time - Time.fixedTime) / step);
            float blend = snap ? 1f : 1f - Mathf.Exp(-24f * Mathf.Min(Time.unscaledDeltaTime, .05f));
            Vector3 position = Vector3.Lerp(flight.PreviousPosition, flight.Position, t);
            displayed = Quaternion.Slerp(displayed, flight.Attitude, blend);
            model.SetPositionAndRotation(position, displayed);
            leftBrake.localRotation = Quaternion.Euler(-12f * flight.LeftAirbrake, 0f, -62f * flight.LeftAirbrake);
            rightBrake.localRotation = Quaternion.Euler(-12f * flight.RightAirbrake, 0f, 62f * flight.RightAirbrake);
            exhaust.SetPower(active && flight.Boosting ? .8f : 0f, snap);
            return position;
        }
    }
}
