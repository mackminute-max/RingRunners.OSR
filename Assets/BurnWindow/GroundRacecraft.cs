using UnityEngine;

namespace BurnWindow
{
    // How a Ground rival thinks about the road and the cars around it. It shares the Titan rivals'
    // temperaments and difficulty skill, and works in metres along and across the track.
    internal sealed class GroundRacecraft
    {
        private const float PassClearance = 2.7f;
        private const float EdgeMargin = 1.6f;
        private const float CommitSeconds = 1.9f;

        private readonly GroundCourse course;
        private readonly int id;
        private readonly RivalTemperament temperament;
        private readonly RivalSkill skill;
        private readonly float lineWidth, precision;
        private readonly Opponent[] opponents = new Opponent[ArcadeRace.Names.Length];
        private float nextDecision, actionUntil, offset;
        private float? target;
        private int opponent = -1, cornerCount;
        private bool inCorner;

        private struct Opponent
        {
            internal bool Seen, WasBehind;
            internal float Station, PassedMeAt;
        }

        internal RivalTrafficAction Action { get; private set; }
        internal int Passes { get; private set; }

        // trafficId is who this driver is in the traffic list, when that differs from the temperament it races with
        // (the rival pace test's pace setter is the player, 0, driving with a rival's temperament).
        internal GroundRacecraft(GroundCourse course, int id, RivalSkill skill, float lineWidth, int trafficId = -1)
        {
            this.lineWidth = lineWidth;
            this.course = course;
            this.id = trafficId >= 0 ? trafficId : id;
            this.skill = skill;
            // Ground rivals hold their line more tightly than the shared Titan skill levels suggest.
            precision = Mathf.Min(1f, skill.LinePrecision + .2f);
            temperament = RivalTemperament.For(id);
        }

        internal void Reset()
        {
            for (int i = 0; i < opponents.Length; i++)
                opponents[i] = new Opponent { PassedMeAt = float.NegativeInfinity };
            nextDecision = actionUntil = offset = 0f;
            target = null;
            opponent = -1;
            cornerCount = Passes = 0;
            inCorner = false;
            Action = RivalTrafficAction.None;
        }

        // Signed curvature around a station: -1 is a tight left, +1 a tight right.
        private float Bend(float station)
        {
            Vector3 a = course.Sample(station - 14f).Forward;
            Vector3 b = course.Sample(station + 14f).Forward;
            return Mathf.Clamp(Vector3.SignedAngle(a, b, Vector3.up) / 24f, -1f, 1f);
        }

        // A narrow line width marks a motorcycle, which keeps further in and changes lanes gently.
        private bool Gentle => lineWidth < 1f;
        private float HalfRoom => raceLine != null ? raceLine.Limit + .3f : course.RoadHalf - (Gentle ? 2.4f : EdgeMargin);
        private GroundRaceLine raceLine;

        // The planned racing line this driver follows; Plan then answers in metres off that line.
        internal void Follow(GroundRaceLine line) => raceLine = line;

        // Outside on the way in, across to the apex, and out wide on the exit.
        internal float RacingLine(float station)
        {
            if (raceLine != null)
                return raceLine.Offset(station);
            float reach = 30f + 30f * skill.Preview;
            float line = Bend(station) * 1.1f - Bend(station + reach) * .75f - Bend(station - reach) * .5f;
            return Mathf.Clamp(line, -1f, 1f) * HalfRoom * lineWidth * Mathf.Clamp01(precision + .1f) *
                Mathf.Lerp(.65f, 1f, Mathf.Abs(temperament.InsideLine));
        }

        // The side of the next corner, or zero on a long straight.
        private float NextInside(float station)
        {
            for (float ahead = 0f; ahead <= 120f; ahead += 12f)
            {
                float bend = Bend(station + ahead);
                if (Mathf.Abs(bend) > .3f)
                    return Mathf.Sign(bend);
            }
            return 0f;
        }

        // Returns where across the road to be, and lowers targetSpeed when stuck behind a car.
        internal float Plan(RivalTraffic[] traffic, Vector3 position, float station, float speed, float grid,
            float raceTime, float dt, ref float targetSpeed)
        {
            GroundCourse.Frame frame = course.Sample(station);
            float lateral = Vector3.Dot(position - frame.Center, frame.Right);
            float look = station + Mathf.Clamp(speed * .3f, 6f, 26f);

            // Less skilled drivers miss their line a little, differently in each corner.
            bool corner = Mathf.Abs(Bend(look)) > .3f;
            if (corner && !inCorner)
                cornerCount++;
            inCorner = corner;
            float miss = (Mathf.PerlinNoise(id * 7.31f, cornerCount * .73f) - .5f) * (1f - precision) * 4f;

            bool decide = raceTime >= nextDecision;
            if (decide)
                nextDecision = raceTime + skill.Reaction * .7f;

            int blocker = -1, attacker = -1, beside = -1;
            float besideAhead = 0f, besideSpeed = 0f;
            float blockerGap = float.PositiveInfinity, attackerGap = float.NegativeInfinity;
            float blockerSide = 0f, blockerSpeed = 0f, attackerSide = 0f, attackerSpeed = 0f, besideSide = 0f;
            foreach (RivalTraffic other in traffic)
            {
                if (!other.Active || other.Pilot == id || other.Pilot < 0 || other.Pilot >= opponents.Length)
                    continue;
                ref Opponent memory = ref opponents[other.Pilot];
                Vector3 separation = other.Position - position;
                if (separation.sqrMagnitude > 90f * 90f)
                {
                    memory.Seen = false;
                    continue;
                }
                memory.Station = course.StationNear(other.Position, memory.Seen ? memory.Station : station);
                memory.Seen = true;
                GroundCourse.Frame theirs = course.Sample(memory.Station);
                float side = Vector3.Dot(other.Position - theirs.Center, theirs.Right);
                float ahead = Vector3.Dot(separation, frame.Forward);
                float otherSpeed = Vector3.Dot(other.Velocity, theirs.Forward);

                if (ahead > 5f && memory.WasBehind)
                    memory.PassedMeAt = raceTime;
                if (ahead < -5f)
                {
                    if (!memory.WasBehind && other.Pilot == opponent && Action != RivalTrafficAction.None)
                        Passes++;
                    memory.WasBehind = true;
                }
                else if (ahead > 5f)
                    memory.WasBehind = false;

                if (Mathf.Abs(ahead) <= 5.5f && Mathf.Abs(side - lateral) < 5f)
                {
                    beside = other.Pilot;
                    besideSide = side;
                    besideAhead = ahead;
                    besideSpeed = otherSpeed;
                }
                else if (ahead > 0f && ahead < 14f + speed * .55f && ahead < blockerGap)
                {
                    blocker = other.Pilot;
                    blockerGap = ahead;
                    blockerSide = side;
                    blockerSpeed = otherSpeed;
                }
                else if (ahead < 0f && ahead > -(10f + speed * .35f) && ahead > attackerGap)
                {
                    attacker = other.Pilot;
                    attackerGap = ahead;
                    attackerSide = side;
                    attackerSpeed = otherSpeed;
                }
            }

            if (decide && raceTime >= actionUntil && raceTime > 2.5f)
                Decide(look, speed, raceTime, lateral, blocker, blockerGap, blockerSide, blockerSpeed,
                    attacker, attackerGap, attackerSide, attackerSpeed);

            float line = RacingLine(look);
            float wanted = target ?? line + miss;
            // Off the start, hold the grid column before joining the racing line.
            wanted = Mathf.Lerp(grid, wanted, Mathf.InverseLerp(1.5f, 5f, raceTime));

            // Never steer into a car that is alongside.
            if (beside >= 0)
            {
                float away = lateral >= besideSide ? 1f : -1f;
                float limit = besideSide + away * PassClearance;
                wanted = away > 0f ? Mathf.Max(wanted, limit) : Mathf.Min(wanted, limit);
                Action = RivalTrafficAction.GivingRoom;
                // Around the outside of a car that is level or ahead in a bend, the line runs out: lift and tuck in
                // behind it rather than be carried off the road at the exit, as a racer does when the door closes.
                float bend = Bend(station);
                if (Mathf.Abs(bend) > .15f && (lateral - besideSide) * bend < 0f && besideAhead > -2.5f)
                    targetSpeed = Mathf.Min(targetSpeed, besideSpeed - 2f);
            }
            wanted = Mathf.Clamp(wanted, -HalfRoom, HalfRoom);
            // With a planned line the answer is how far off it to drive; the line itself sweeps across the road.
            if (raceLine != null)
                wanted -= line;
            // Mid-corner the tyres have no grip to spare for changing lanes: cross the road on the straights and in
            // the braking zones, and only drift across gently while turning.
            float sweep = Mathf.Lerp(1f, .3f, Mathf.Clamp01(Mathf.Abs(Bend(station)) * 2f));
            offset = Mathf.MoveTowards(offset, wanted, (Gentle ? 3f : Mathf.Lerp(4f, 8f, speed / 60f)) * sweep * dt);

            // Slow behind a car only while there is no room beside it.
            if (blocker >= 0 && Mathf.Abs(blockerSide - lateral) < PassClearance - .3f)
            {
                float gap = Action == RivalTrafficAction.Passing || Action == RivalTrafficAction.Counterpassing ?
                    4f : temperament.PassingGap * .4f;
                targetSpeed = Mathf.Min(targetSpeed, Mathf.Max(8f, blockerSpeed + (blockerGap - gap) * 1.4f));
            }
            return offset;
        }

        private void Decide(float look, float speed, float raceTime, float lateral,
            int blocker, float blockerGap, float blockerSide, float blockerSpeed,
            int attacker, float attackerGap, float attackerSide, float attackerSpeed)
        {
            target = null;
            Action = RivalTrafficAction.None;
            opponent = -1;
            float inside = NextInside(look);
            bool straight = Mathf.Abs(Bend(look)) < .2f && Mathf.Abs(Bend(look + 40f)) < .35f;

            if (blocker >= 0)
            {
                opponent = blocker;
                float since = raceTime - opponents[blocker].PassedMeAt;
                bool counter = since < 6f && temperament.Counter switch
                {
                    RivalCounter.Immediate => true,
                    RivalCounter.CornerExit => straight,
                    _ => since > 2.5f
                };
                float closing = speed - blockerSpeed;
                bool attack = counter || temperament.Attack switch
                {
                    RivalAttack.Pressure => closing > -5f,
                    RivalAttack.CornerExit => closing > -1.5f && (straight || blockerGap < 14f),
                    _ => closing > 1f && (straight || blockerGap < 9f)
                };

                // Take the side with room, preferring the inside of the next corner.
                float left = blockerSide - PassClearance, right = blockerSide + PassClearance;
                bool leftFits = left >= -HalfRoom, rightFits = right <= HalfRoom;
                if (attack && (leftFits || rightFits))
                {
                    bool takeRight = !leftFits || (rightFits && (inside != 0f ? inside > 0f : lateral >= blockerSide));
                    target = takeRight ? right : left;
                    Action = counter ? RivalTrafficAction.Counterpassing : RivalTrafficAction.Passing;
                    actionUntil = raceTime + CommitSeconds;
                    return;
                }
                // Wait on the outside, ready to cut back under on the way out.
                if (temperament.Attack == RivalAttack.CornerExit && inside != 0f)
                {
                    target = -inside * HalfRoom * .7f;
                    Action = RivalTrafficAction.SettingUpPass;
                    return;
                }
                Action = RivalTrafficAction.Following;
                return;
            }

            // Novices (easy) watch the road, not their mirrors: they do not defend.
            if (attacker >= 0 && skill.Pace >= .8f && (attackerSpeed - speed > -1f || attackerGap > -10f))
            {
                opponent = attacker;
                switch (temperament.Defense)
                {
                    case RivalDefense.Cover:
                        // One move towards the attacker's side, then hold it.
                        target = Mathf.Clamp(attackerSide, -HalfRoom * .8f, HalfRoom * .8f);
                        Action = RivalTrafficAction.Covering;
                        actionUntil = raceTime + CommitSeconds;
                        break;
                    case RivalDefense.HoldInside when inside != 0f:
                        target = inside * HalfRoom * .75f;
                        Action = RivalTrafficAction.HoldingInside;
                        actionUntil = raceTime + CommitSeconds;
                        break;
                    case RivalDefense.Yield when attackerSpeed - speed > 10f:
                        target = attackerSide > 0f ? -HalfRoom * .6f : HalfRoom * .6f;
                        Action = RivalTrafficAction.Yielding;
                        actionUntil = raceTime + CommitSeconds;
                        break;
                }
            }
        }
    }
}
