using UnityEngine;

namespace BurnWindow
{
    internal readonly struct RivalTraffic
    {
        internal readonly int Pilot;
        internal readonly Vector3 Position;
        internal readonly Vector3 Velocity;
        internal readonly bool Active;
        internal readonly int NextGate;

        internal RivalTraffic(int pilot, RaceMotion motion, bool active, float dt, int nextGate = 0)
        {
            Pilot = pilot;
            Position = motion.From;
            Velocity = (motion.To - motion.From) / dt;
            Active = active;
            NextGate = nextGate;
        }
    }

    internal enum RivalAttack { Pressure, CornerExit, ClearStraight }
    internal enum RivalDefense { Cover, HoldInside, Yield }
    internal enum RivalCounter { Immediate, CornerExit, Patient }

    internal readonly struct RivalTemperament
    {
        internal readonly Vector2 Lane;
        internal readonly float InsideLine;
        internal readonly float TrafficGap;
        internal readonly float TitanPower;
        internal readonly float OrbitalPace;
        internal readonly float BurstHeat;
        internal readonly float BurstDuration;
        internal readonly float BurstRest;
        internal readonly float BurstTurn;
        internal readonly RivalAttack Attack;
        internal readonly RivalDefense Defense;
        internal readonly RivalCounter Counter;
        internal readonly float PassingGap;
        internal readonly float CounterGap;
        internal readonly float RecoveryCaution;

        private RivalTemperament(Vector2 lane, float inside, float gap, float power, float pace,
            float heat, float duration, float rest, float turn, RivalAttack attack, RivalDefense defense,
            RivalCounter counter, float passingGap, float counterGap, float recoveryCaution)
        {
            Lane = lane;
            InsideLine = inside;
            TrafficGap = gap;
            TitanPower = power;
            OrbitalPace = pace;
            BurstHeat = heat;
            BurstDuration = duration;
            BurstRest = rest;
            BurstTurn = turn;
            Attack = attack;
            Defense = defense;
            Counter = counter;
            PassingGap = passingGap;
            CounterGap = counterGap;
            RecoveryCaution = recoveryCaution;
        }

        internal static RivalTemperament For(int index) => index switch
        {
            1 => new(new(-10f, -2f), .74f, 11f, .88f, 37f, .83f, 1.85f, 3f, 21f,
                RivalAttack.Pressure, RivalDefense.Cover, RivalCounter.Immediate, 9f, 9f, 0f), // Rook
            2 => new(new(11f, 1.5f), .49f, 16f, .94f, 40f, .65f, 1.05f, 4.8f, 13f,
                RivalAttack.CornerExit, RivalDefense.HoldInside, RivalCounter.CornerExit, 14f, 13f, .50f), // Vale
            3 => new(new(1.5f, 8f), -.38f, 21f, .79f, 34f, .49f, .60f, 6.6f, 8f,
                RivalAttack.ClearStraight, RivalDefense.Yield, RivalCounter.Patient, 17f, 17f, 1f), // Kite
            4 => new(new(-6f, .5f), .57f, 13f, .92f, 39f, .77f, .72f, 2.8f, 18f,
                RivalAttack.Pressure, RivalDefense.Cover, RivalCounter.CornerExit, 10f, 12f, .18f), // Flint
            5 => new(new(6f, 2f), .63f, 19f, .89f, 38f, .55f, 1.24f, 5.1f, 9f,
                RivalAttack.ClearStraight, RivalDefense.HoldInside, RivalCounter.Patient, 16f, 16f, .63f), // Sable
            6 => new(new(8f, -3f), .51f, 14f, .91f, 40f, .74f, .95f, 3.6f, 16f,
                RivalAttack.CornerExit, RivalDefense.Cover, RivalCounter.Immediate, 13f, 11f, .34f), // Ion
            7 => new(new(-4f, 6f), -.26f, 22f, .83f, 36f, .50f, .68f, 5.7f, 10f,
                RivalAttack.ClearStraight, RivalDefense.Yield, RivalCounter.CornerExit, 18f, 15f, .84f), // Moth
            8 => new(new(4f, -1f), .69f, 14f, .95f, 39f, .81f, 1.45f, 4.2f, 19f,
                RivalAttack.Pressure, RivalDefense.HoldInside, RivalCounter.Patient, 11f, 14f, .43f), // Vex
            _ => throw new System.ArgumentOutOfRangeException(nameof(index))
        };
    }

    internal readonly struct RivalSkill
    {
        internal readonly float Reaction;
        internal readonly float Preview;
        internal readonly float LinePrecision;
        internal readonly float Pace;
        internal readonly float RecoveryDepth;
        internal readonly float HazardMargin;

        private RivalSkill(float reaction, float preview, float linePrecision, float pace, float recovery, float hazardMargin)
        {
            Reaction = reaction;
            Preview = preview;
            LinePrecision = linePrecision;
            Pace = pace;
            RecoveryDepth = recovery;
            HazardMargin = hazardMargin;
        }

        internal static RivalSkill For(ArcadeDifficulty difficulty) => difficulty switch
        {
            ArcadeDifficulty.Easy => new(.24f, .62f, .31f, .72f, 88f, 25f),
            ArcadeDifficulty.Hard => new(.05f, 1.58f, .96f, 1.19f, 56f, 20f),
            _ => new(.12f, 1.05f, .67f, 1f, 69f, 23f)
        };
    }

    internal enum RivalTrafficAction
    {
        None, Following, SettingUpPass, Passing, Yielding, Covering, HoldingInside, AnsweringPass, GivingRoom,
        StagingCounterpass, Counterpassing
    }

    internal sealed class RivalNavigator
    {
        private readonly int pilot;
        private readonly RivalTemperament temperament;
        private readonly RivalSkill skill;
        private float nextDecision;
        private int plannedGate;
        private Vector2 line;
        private readonly OpponentHistory[] history = new OpponentHistory[ArcadeRace.Names.Length];
        private int targetPilot;
        private int defensePilot;
        private int defenseGate;
        private float defenseLane;
        private float defenseEnds;
        private float defenseReady;
        private RivalTrafficAction defenseAction;
        private struct OpponentHistory
        {
            internal int ExitPassGate;
            internal float ExitPassUntil;
            internal float ObservedBehindUntil;
            internal float CounterStarted;
            internal int CounterExitGate;
        }

        internal bool PressingOn => TrafficAction == RivalTrafficAction.Passing ||
            TrafficAction == RivalTrafficAction.AnsweringPass || TrafficAction == RivalTrafficAction.Counterpassing;

        internal RivalTrafficAction TrafficAction { get; private set; }
        internal bool HoldingBack => TrafficAction == RivalTrafficAction.Following ||
            TrafficAction == RivalTrafficAction.SettingUpPass || TrafficAction == RivalTrafficAction.Yielding;

        internal RivalNavigator(int pilot, RivalTemperament temperament, RivalSkill skill)
        {
            this.pilot = pilot;
            this.temperament = temperament;
            this.skill = skill;
            Reset();
        }

        internal void Reset()
        {
            nextDecision = 0f;
            plannedGate = -1;
            line = temperament.Lane;
            for (int i = 0; i < history.Length; i++)
            {
                history[i] = new OpponentHistory
                {
                    ExitPassGate = -1,
                    ObservedBehindUntil = float.NegativeInfinity,
                    CounterStarted = float.NegativeInfinity,
                    CounterExitGate = -1
                };
            }
            targetPilot = defensePilot = defenseGate = -1;
            defenseEnds = defenseReady = 0f;
            defenseAction = RivalTrafficAction.None;
            TrafficAction = RivalTrafficAction.None;
        }

        internal Vector2 Plan(TimedGates timing, RivalTraffic[] traffic, Vector3 position, Vector3 velocity, float time,
            out float turn, out float cornerDistance)
        {
            RaceGate gate = timing.Gates[timing.Next];
            Vector3 departure = Vector3.zero;
            turn = 0f;
            if (timing.Next + 1 < timing.Gates.Length)
            {
                Vector3 approach = timing.Next > 0 ? gate.Center - timing.Gates[timing.Next - 1].Center : gate.Normal;
                departure = (timing.Gates[timing.Next + 1].Center - gate.Center).normalized;
                turn = Vector3.Angle(approach, departure);
            }
            cornerDistance = Mathf.Max(0f, Vector3.Dot(gate.Center - position, gate.Normal));

            if (plannedGate != timing.Next || time >= nextDecision)
            {
                bool changedGate = plannedGate != timing.Next;
                plannedGate = timing.Next;
                nextDecision = time + skill.Reaction;
                Vector3 exit = Quaternion.Inverse(gate.Orientation) * departure;
                float preview = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(25f, 125f * skill.Preview, cornerDistance));
                float apex = gate.Width * .38f * temperament.InsideLine * skill.LinePrecision * preview;
                float trafficShift = TrafficShift(gate, traffic, position, velocity);
                Vector2 wanted = temperament.Lane + new Vector2(apex * exit.x + trafficShift, apex * exit.y * .46f);
                wanted.x = Mathf.Clamp(wanted.x, -gate.Width * .29f, gate.Width * .29f);
                wanted.y = Mathf.Clamp(wanted.y, -gate.Height * .27f, gate.Height * .27f);
                if (changedGate)
                {
                    for (int i = 0; i < history.Length; i++)
                    {
                        if (timing.Next == history[i].ExitPassGate)
                            history[i].ExitPassUntil = time + 1.6f;
                    }
                }
                TrafficAction = timing.Next > 0 && cornerDistance > 0f ?
                    PlanTraffic(timing.Next, gate, traffic, position, velocity, turn, exit.x, time, ref wanted) :
                    RivalTrafficAction.None;
                line = changedGate ? wanted : Vector2.Lerp(line, wanted, .48f);
            }

            return line;
        }

        private RivalTrafficAction PlanTraffic(int gateIndex, RaceGate gate, RivalTraffic[] traffic, Vector3 position,
            Vector3 velocity, float turn, float exitSide, float time, ref Vector2 wanted)
        {
            Quaternion inverse = Quaternion.Inverse(gate.Orientation);
            Vector3 local = inverse * (position - gate.Center);
            float forwardSpeed = (inverse * velocity).z;
            if (forwardSpeed < 8f)
                return RivalTrafficAction.None;

            float timeToGate = -local.z / forwardSpeed;
            int selected = FindOpponent(gateIndex, traffic, inverse, position, forwardSpeed, time);
            targetPilot = selected < 0 ? -1 : traffic[selected].Pilot;
            if (selected >= 0)
            {
                RivalTraffic opponent = traffic[selected];
                Vector3 separation = inverse * (opponent.Position - position);
                Vector3 opponentVelocity = inverse * opponent.Velocity;
                float closing = forwardSpeed - opponentVelocity.z;
                RivalTrafficAction action = PlanCounterpass(gateIndex, gate, traffic, opponent.Pilot, inverse, local,
                    separation, opponentVelocity.x, forwardSpeed, closing, timeToGate, turn, exitSide, time, ref wanted);
                if (action != RivalTrafficAction.None)
                    return action;

                if (separation.z <= 2f)
                {
                    action = Defend(gateIndex, gate, traffic, opponent.Pilot, inverse, local, separation,
                        opponentVelocity, forwardSpeed, timeToGate, turn, exitSide, time, ref wanted);
                    if (action != RivalTrafficAction.None)
                        return action;
                }

                action = PlanPass(gateIndex, gate, traffic, opponent.Pilot, inverse, local, separation, opponentVelocity,
                    forwardSpeed, closing, timeToGate, turn, exitSide, time, ref wanted);
                if (action != RivalTrafficAction.None)
                    return action;
            }

            return temperament.Defense == RivalDefense.Yield && GateCrowded(gate, traffic, inverse, wanted, timeToGate) ?
                RivalTrafficAction.Yielding : RivalTrafficAction.None;
        }

        private int FindOpponent(int gateIndex, RivalTraffic[] traffic, Quaternion inverse, Vector3 position,
            float forwardSpeed, float time)
        {
            int selected = -1;
            float best = float.PositiveInfinity;
            for (int i = 0; i < traffic.Length; i++)
            {
                RivalTraffic other = traffic[i];
                if (!other.Active || other.Pilot == pilot || Mathf.Abs(other.NextGate - gateIndex) > 1)
                    continue;
                Vector3 separation = inverse * (other.Position - position);
                float speed = (inverse * other.Velocity).z;
                float closing = forwardSpeed - speed;
                float ahead = separation.z;
                if (speed < 8f || Mathf.Abs(separation.x) > 32f || Mathf.Abs(separation.y) > 17f ||
                    ahead < -85f || ahead > Mathf.Clamp(forwardSpeed * .53f + Mathf.Max(0f, closing) * .60f, 28f, 105f))
                    continue;

                ref OpponentHistory duel = ref history[other.Pilot];
                if (Mathf.Abs(separation.y) <= 14f)
                {
                    if (ahead < -6f && ahead > -Mathf.Clamp(forwardSpeed * .6f, 23f, 76f) && closing < 1f)
                        duel.ObservedBehindUntil = time + 1.45f;
                    if (ahead >= 6f && time <= duel.ObservedBehindUntil)
                    {
                        duel.ObservedBehindUntil = float.NegativeInfinity;
                        duel.CounterStarted = time;
                        duel.CounterExitGate = -1;
                    }
                    else if (ahead <= -7f)
                    {
                        duel.CounterStarted = float.NegativeInfinity;
                    }
                }

                float approachRate = ahead < 0f ? -closing : closing;
                if (ahead < -11f && approachRate < 3f)
                    continue;
                float score = Mathf.Abs(ahead) + Mathf.Abs(separation.x) * .30f + Mathf.Abs(separation.y) * .5f -
                    Mathf.Clamp(approachRate, 0f, 32f) * .52f;
                if (other.Pilot == targetPilot)
                    score -= 5f;
                if (ahead > 4f && time - duel.CounterStarted <= CounterWindow)
                    score -= 9f;
                if (selected < 0 || score < best || (score == best && other.Pilot < traffic[selected].Pilot))
                {
                    best = score;
                    selected = i;
                }
            }

            return selected;
        }

        private RivalTrafficAction PlanPass(int gateIndex, RaceGate gate, RivalTraffic[] traffic,
            int opponent, Quaternion inverse, Vector3 local, Vector3 separation, Vector3 opponentVelocity,
            float speed, float closing, float timeToGate, float turn, float exitSide, float time, ref Vector2 wanted)
        {
            float ahead = separation.z;
            if (ahead < -5f || (temperament.Attack == RivalAttack.Pressure && closing < -4f))
                return RivalTrafficAction.None;
            if (temperament.Attack == RivalAttack.ClearStraight && (closing < 4f || turn > 19f || gate.Width < 48f ||
                GateCrowded(gate, traffic, inverse, wanted, timeToGate)))
                return RivalTrafficAction.None;

            ref OpponentHistory duel = ref history[opponent];
            float intercept = Mathf.Clamp(ahead / Mathf.Max(8f, closing), .20f, 1.15f);
            float opponentLane = local.x + separation.x + opponentVelocity.x * intercept;
            if (temperament.Attack == RivalAttack.CornerExit)
            {
                if (turn >= 20f && timeToGate <= 1.25f && ahead >= 0f && duel.ExitPassGate != gateIndex)
                    duel.ExitPassGate = gateIndex + 1;
                if (duel.ExitPassGate == gateIndex + 1)
                {
                    float side = Mathf.Abs(exitSide) > .12f ? -Mathf.Sign(exitSide) : Mathf.Sign(temperament.Lane.x);
                    float outside = Mathf.Clamp(opponentLane + side * 12f, -gate.Width * .30f, gate.Width * .30f);
                    if (LaneClear(gate, traffic, opponent, inverse, intercept, local.z + speed * intercept,
                        new Vector2(outside, wanted.y), 12f))
                        wanted.x = outside;
                    return RivalTrafficAction.SettingUpPass;
                }

                if (gateIndex != duel.ExitPassGate || time >= duel.ExitPassUntil)
                    return RivalTrafficAction.None;
            }

            float gap = temperament.PassingGap + Mathf.Lerp(3f, 0f, skill.LinePrecision);
            if (TryPassingLane(gate, traffic, opponent, inverse, local.x, local.z + speed * intercept,
                opponentLane, intercept, gap, ahead < 12f, ref wanted))
                return RivalTrafficAction.Passing;
            return ahead > 0f && closing > 3f && Mathf.Abs(separation.x) < gap ?
                RivalTrafficAction.Following : RivalTrafficAction.None;
        }

        private float CounterWindow => temperament.Counter == RivalCounter.Immediate ? 2.7f : 6f;

        private RivalTrafficAction PlanCounterpass(int gateIndex, RaceGate gate, RivalTraffic[] traffic,
            int opponent, Quaternion inverse, Vector3 local, Vector3 separation, float lateralSpeed, float speed, float closing,
            float timeToGate, float turn, float exitSide, float time, ref Vector2 wanted)
        {
            float ahead = separation.z;
            ref OpponentHistory duel = ref history[opponent];
            float elapsed = time - duel.CounterStarted;
            if (elapsed > CounterWindow || ahead < 4f || ahead > Mathf.Clamp(speed * .62f, 26f, 85f) ||
                Mathf.Abs(separation.y) > 14f)
                return RivalTrafficAction.None;

            float intercept = Mathf.Clamp(ahead / Mathf.Max(12f, closing + 8f), .24f, 1.05f);
            float opponentLane = local.x + separation.x + lateralSpeed * intercept;
            bool congested = GateCrowded(gate, traffic, inverse, wanted, timeToGate);
            bool nearTurn = turn > 19f && timeToGate < 1.35f;
            float clearance = temperament.CounterGap + Mathf.Lerp(2.5f, 0f, skill.LinePrecision);

            if (temperament.Counter == RivalCounter.CornerExit && nearTurn && duel.CounterExitGate < 0)
                duel.CounterExitGate = gateIndex + 1;

            bool release = temperament.Counter switch
            {
                RivalCounter.Immediate => true,
                RivalCounter.CornerExit => gateIndex == duel.CounterExitGate,
                _ => !nearTurn && elapsed >= .50f && gate.Width >= 48f && closing >= -6f
            };
            bool clear = temperament.Counter == RivalCounter.Immediate || !congested;
            if (release && clear && TryPassingLane(gate, traffic, opponent, inverse, local.x, local.z + speed * intercept,
                opponentLane, intercept, clearance, ahead < 12f, ref wanted))
                return RivalTrafficAction.Counterpassing;

            if (temperament.Defense == RivalDefense.Yield && congested)
                return RivalTrafficAction.Yielding;
            if (temperament.Counter == RivalCounter.Immediate)
                return RivalTrafficAction.Following;

            // Set up outside the bend or shadow the leader until the straight opens.
            float side = temperament.Counter == RivalCounter.CornerExit && nearTurn && Mathf.Abs(exitSide) > .12f ?
                -Mathf.Sign(exitSide) : Mathf.Sign(local.x - opponentLane);
            float stage = Mathf.Clamp(opponentLane + side * (temperament.Counter == RivalCounter.CornerExit ? 11f : 9f), -gate.Width * .32f, gate.Width * .32f);
            if (ahead >= 12f && LaneClear(gate, traffic, opponent, inverse, intercept, local.z + speed * intercept,
                new Vector2(stage, wanted.y), clearance))
                wanted.x = stage;
            return RivalTrafficAction.StagingCounterpass;
        }

        private RivalTrafficAction Defend(int gateIndex, RaceGate gate, RivalTraffic[] traffic, int opponent, Quaternion inverse,
            Vector3 local, Vector3 separation, Vector3 opponentVelocity, float speed, float timeToGate, float turn,
            float exitSide, float time, ref Vector2 wanted)
        {
            float behind = -separation.z;
            float closing = opponentVelocity.z - speed;
            bool alongside = behind <= 11f;
            float intercept = Mathf.Max(0f, behind) / Mathf.Max(4f, closing);
            float preview = Mathf.Lerp(.65f, 1.45f, skill.LinePrecision);
            if (Mathf.Abs(separation.x) > 31f || Mathf.Abs(separation.y) > 13f || opponentVelocity.z < 8f ||
                (!alongside && (closing < 3f || intercept > preview || behind > 85f)))
                return RivalTrafficAction.None;

            float opponentSide = Mathf.Sign(Mathf.Abs(separation.x) > 3f ? separation.x : opponentVelocity.x);
            float opponentLane = local.x + separation.x + opponentVelocity.x * Mathf.Min(intercept, .65f);
            bool corner = turn > 19f && timeToGate < 1.30f;
            float edge = gate.Width * .34f;
            bool squeeze = timeToGate < 1f && (gate.Width < 53f ||
                (alongside && Mathf.Abs(separation.x) < 15f) || Mathf.Abs(opponentLane - wanted.x) < 14f ||
                GateCrowded(gate, traffic, inverse, wanted, timeToGate));

            if (alongside)
            {
                float safeLane = Mathf.Clamp(local.x, -edge, edge);
                if ((wanted.x - safeLane) * opponentSide > 0f)
                    wanted.x = safeLane;
                if ((line.x - safeLane) * opponentSide > 0f)
                    line.x = safeLane;
            }

            if (opponent != defensePilot || gateIndex != defenseGate || time >= defenseEnds)
            {
                if (time < defenseReady)
                    return temperament.Defense == RivalDefense.Yield && squeeze ? RivalTrafficAction.Yielding : RivalTrafficAction.None;

                defensePilot = opponent;
                defenseGate = gateIndex;
                defenseEnds = time + .95f;
                defenseReady = defenseEnds + .70f;
                defenseLane = wanted.x;
                if (temperament.Defense == RivalDefense.Cover)
                {
                    // Commit once while the other craft is still behind, then hold that lane.
                    defenseAction = RivalTrafficAction.AnsweringPass;
                    float cover = Mathf.Clamp(local.x + opponentSide * Mathf.Min(9f, Mathf.Abs(opponentLane - local.x)), -edge, edge);
                    if (!alongside && (corner || timeToGate < 1.5f) && intercept > .40f &&
                        Mathf.Abs(cover - local.x) >= 3f && Mathf.Abs(opponentLane - cover) >= 9f)
                    {
                        defenseAction = RivalTrafficAction.Covering;
                        defenseLane = cover;
                    }
                }
                else if (temperament.Defense == RivalDefense.HoldInside && corner && Mathf.Abs(exitSide) > .12f)
                {
                    defenseAction = RivalTrafficAction.HoldingInside;
                    defenseLane = Mathf.Clamp(exitSide * gate.Width * .48f, -edge, edge);
                }
                else if (temperament.Defense == RivalDefense.HoldInside)
                {
                    defenseAction = RivalTrafficAction.AnsweringPass;
                }
                else
                {
                    defenseAction = RivalTrafficAction.GivingRoom;
                    defenseLane = Mathf.Clamp(local.x - opponentSide * 8f, -edge, edge);
                }
            }

            // Fall in behind through a pinch point, even if a wider line was available earlier.
            if (temperament.Defense == RivalDefense.Yield && squeeze)
                return RivalTrafficAction.Yielding;

            float candidate = defenseLane;
            if (alongside && (candidate - local.x) * opponentSide > 0f)
                candidate = local.x;
            float projectedDepth = local.z + speed * .42f;
            if (LaneClear(gate, traffic, opponent, inverse, .42f, projectedDepth, new Vector2(candidate, wanted.y), 10f))
                wanted.x = Mathf.Clamp(candidate, -edge, edge);
            else if (temperament.Defense == RivalDefense.Yield)
                return RivalTrafficAction.Yielding;
            else if (defenseAction == RivalTrafficAction.Covering)
                return RivalTrafficAction.AnsweringPass;
            return defenseAction;
        }

        private bool GateCrowded(RaceGate gate, RivalTraffic[] traffic, Quaternion inverse, Vector2 wanted, float timeToGate)
        {
            if (timeToGate > 1.12f || timeToGate < .08f)
                return false;

            int nearby = 0;
            foreach (RivalTraffic other in traffic)
            {
                if (!other.Active || other.Pilot == pilot)
                    continue;
                Vector3 local = inverse * (other.Position - gate.Center);
                Vector3 speed = inverse * other.Velocity;
                if (local.z > 6f || speed.z < 0f)
                    continue;
                float arrival = -local.z / Mathf.Max(6f, speed.z);
                Vector3 crossing = local + speed * Mathf.Max(0f, arrival);
                if (arrival < timeToGate - .56f || arrival > timeToGate + .46f ||
                    Mathf.Abs(crossing.x) > gate.Width * .44f || Mathf.Abs(crossing.y) > gate.Height * .44f)
                    continue;
                if (++nearby >= 2 || Vector2.Distance(wanted, new Vector2(crossing.x, crossing.y)) < 15f)
                    return true;
            }

            return false;
        }

        private bool TryPassingLane(RaceGate gate, RivalTraffic[] traffic, int opponent, Quaternion inverse, float lateralPosition,
            float interceptDepth, float opponentLane, float intercept, float gap, bool alongside, ref Vector2 wanted)
        {
            float edge = gate.Width * .39f;
            float closest = float.PositiveInfinity;
            float lane = wanted.x;
            for (int side = -1; side <= 1; side += 2)
            {
                float candidate = opponentLane + side * gap;
                float travel = Mathf.Abs(candidate - lateralPosition);
                if (Mathf.Abs(candidate) > edge || travel > 8f + intercept * 24f ||
                    (alongside && (lateralPosition - opponentLane) * side < -3f))
                    continue;
                float cost = travel + Mathf.Abs(candidate - line.x) * .4f;
                if (cost < closest && LaneClear(gate, traffic, opponent, inverse, intercept, interceptDepth, new Vector2(candidate, wanted.y), gap))
                {
                    closest = cost;
                    lane = candidate;
                }
            }

            wanted.x = lane;
            return !float.IsPositiveInfinity(closest);
        }

        private bool LaneClear(RaceGate gate, RivalTraffic[] traffic, int opponent, Quaternion inverse, float horizon, float depth,
            Vector2 lane, float gap)
        {
            foreach (RivalTraffic other in traffic)
            {
                if (!other.Active || other.Pilot == opponent || other.Pilot == pilot)
                    continue;
                Vector3 projected = inverse * (other.Position + other.Velocity * horizon - gate.Center);
                if (Mathf.Abs(projected.z - depth) < 24f && (lane - new Vector2(projected.x, projected.y)).sqrMagnitude < gap * gap)
                    return false;
            }

            return true;
        }

        private float TrafficShift(RaceGate gate, RivalTraffic[] traffic, Vector3 position, Vector3 velocity)
        {
            Quaternion inverse = Quaternion.Inverse(gate.Orientation);
            float shift = 0f;
            float closest = temperament.TrafficGap + 5f;
            foreach (RivalTraffic other in traffic)
            {
                if (!other.Active || other.Pilot == pilot)
                    continue;
                Vector3 separation = inverse * (other.Position - position);
                float closing = Vector3.Dot(velocity - other.Velocity, gate.Normal);
                if (Mathf.Abs(separation.y) > 10f || separation.z < -4f ||
                    separation.z > Mathf.Clamp(13f + Mathf.Max(0f, closing) * skill.Preview, 13f, 58f) ||
                    Mathf.Abs(separation.x) >= closest)
                    continue;

                closest = Mathf.Abs(separation.x);
                float side = closest > 2f ? -Mathf.Sign(separation.x) : Mathf.Sign(temperament.Lane.x);
                shift = side * (1f - Mathf.InverseLerp(3f, temperament.TrafficGap + 5f, closest)) *
                    temperament.TrafficGap * Mathf.Lerp(.51f, .86f, skill.LinePrecision);
            }

            return shift;
        }
    }

    internal sealed class RivalBurst
    {
        private float ends;
        private float ready;

        internal void Reset(float launchDelay)
        {
            ends = -1f;
            ready = launchDelay;
        }

        internal bool Request(float time, bool clear, RivalTemperament temperament)
        {
            if (!clear)
            {
                if (time < ends)
                {
                    ends = time;
                    ready = time + temperament.BurstRest;
                }
                return false;
            }

            if (time < ready)
                return time < ends;

            ends = time + temperament.BurstDuration;
            ready = ends + temperament.BurstRest;
            return true;
        }
    }
}
