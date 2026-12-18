using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BurnWindow
{
    internal enum RaceMode { TimeTrial, Arcade }

    internal enum ArcadeDifficulty { Easy, Normal, Hard }

    internal static class RaceLaunch
    {
        private const string DifficultyPrefix = "burnwindow.arcade.difficulty.";
        private static readonly Dictionary<string, ArcadeDifficulty> DifficultyByCourse = new();
        private static ArcadeDifficulty? pendingArcade;

        internal static void Reset()
        {
            DifficultyByCourse.Clear();
            pendingArcade = null;
            if (TrialVerification.Folder == null)
            {
                PlayerPrefs.DeleteKey(DifficultyPrefix + TrialCourses.Blackshore);
                PlayerPrefs.DeleteKey(DifficultyPrefix + TrialCourses.RedMeridian);
                PlayerPrefs.DeleteKey(DifficultyPrefix + TrialCourses.Breakwater);
                PlayerPrefs.DeleteKey(DifficultyPrefix + TrialCourses.Kestrel);
                PlayerPrefs.DeleteKey(DifficultyPrefix + TrialCourses.Switchyard);
                PlayerPrefs.Save();
            }
        }

        internal static ArcadeDifficulty DifficultyFor(string course)
        {
            if (DifficultyByCourse.TryGetValue(course, out ArcadeDifficulty difficulty))
                return difficulty;
            if (TrialVerification.Folder != null)
                return ArcadeDifficulty.Normal;

            int saved = GameProfile.ReadArcadeDifficulty(DifficultyPrefix + course, (int)ArcadeDifficulty.Normal);
            return Enum.IsDefined(typeof(ArcadeDifficulty), saved) ? (ArcadeDifficulty)saved : ArcadeDifficulty.Normal;
        }

        internal static void SetDifficulty(string course, ArcadeDifficulty difficulty)
        {
            if (DifficultyFor(course) == difficulty)
                return;

            DifficultyByCourse[course] = difficulty;
            if (TrialVerification.Folder == null)
            {
                PlayerPrefs.SetInt(DifficultyPrefix + course, (int)difficulty);
                PlayerPrefs.Save();
            }
        }

        internal static void Load(string scene, RaceMode mode, ArcadeDifficulty? difficulty = null)
        {
            pendingArcade = mode == RaceMode.Arcade ? difficulty ?? DifficultyFor(scene) : null;
            SceneManager.LoadScene(scene);
        }

        internal static ArcadeDifficulty? TakeArcadeDifficulty()
        {
            ArcadeDifficulty? difficulty = pendingArcade;
            pendingArcade = null;
            return difficulty;
        }
    }

    internal readonly struct RaceMotion
    {
        internal readonly Vector3 From;
        internal readonly Vector3 To;
        internal readonly bool TerrainContact;
        internal readonly bool DebrisContact;
        internal readonly bool GateContact;
        internal readonly bool Crashed;
        internal readonly bool Rejoining;
        internal readonly float RouteProgress;

        internal RaceMotion(Vector3 from, Vector3 to, bool terrainContact = false, bool debrisContact = false,
            bool gateContact = false, bool crashed = false, float routeProgress = float.NaN, bool rejoining = false)
        {
            From = from;
            To = to;
            TerrainContact = terrainContact;
            DebrisContact = debrisContact;
            GateContact = gateContact;
            Crashed = crashed;
            Rejoining = rejoining;
            RouteProgress = routeProgress;
        }
    }

    internal interface IArcadeRival
    {
        void Reset(Vector3 gridOffset);
        RaceMotion Fly(TimedGates timing, RivalTraffic[] traffic, float raceTime, float dt);
        float BoostSeconds { get; }
        void OnIncident(RivalIncident incident, float raceTime);
        void Render(bool active);
    }

    internal sealed class ArcadeRace
    {
        internal static readonly int[] DefaultRivals = { 1, 2, 3 };
        private static readonly System.Random LineupRandom = new();
        private const float DefaultTimeLimit = 150f;
        private const float CountdownDuration = 3f;
        private const float ContactDistance = 6f;
        private const float SeparationDistance = 8.5f;

        internal static readonly string[] Names = { "YOU", "ROOK", "VALE", "KITE", "FLINT", "SABLE", "ION", "MOTH", "VEX" };
        internal static readonly Color[] Colors =
        {
            new(.62f, .96f, .86f), new(1f, .61f, .35f), new(.58f, .79f, 1f), new(.86f, .64f, .97f),
            new(.94f, .38f, .36f), new(.47f, .74f, .47f), new(.38f, .86f, .95f), new(.95f, .83f, .41f), new(.95f, .49f, .69f)
        };

        internal static int[] DrawRivals(System.Random random = null)
        {
            random ??= LineupRandom;
            var pool = new int[Names.Length - 1];
            for (int i = 0; i < pool.Length; i++)
                pool[i] = i + 1;

            var lineup = new int[DefaultRivals.Length];
            for (int slot = 0; slot < lineup.Length; slot++)
            {
                int pick = random.Next(slot, pool.Length);
                (pool[slot], pool[pick]) = (pool[pick], pool[slot]);
                lineup[slot] = pool[slot];
            }

            return lineup;
        }

        internal sealed class Entry
        {
            internal readonly int Index;
            internal readonly TimedGates Timing;
            internal RaceMotion Motion;
            internal bool Retired;
            internal bool Impact;
            internal bool Active => !Timing.Finished && !Retired;

            internal Entry(int index, TimedGates timing)
            {
                Index = index;
                Timing = timing;
            }
        }

        private readonly IArcadeRival[] rivals;
        private readonly Entry[] entries;
        private readonly Entry[] standings;
        private readonly bool[,] contacts;
        private readonly RivalTraffic[] traffic;
        private readonly RaceGate start;
        private readonly float timeLimit;
        private readonly Func<int, Vector3> gridOffset;
        private readonly bool simulateContacts;

        internal bool Armed { get; private set; }
        internal bool Over { get; private set; }
        /// <summary>Set by the race mode so a finished race pays into the career profile; null skips payout.</summary>
        internal Discipline? CareerDiscipline { get; set; }
        internal RaceEvent CareerEvent { get; set; }
        private bool paid;
        internal float Countdown { get; private set; }
        internal float RaceTime { get; private set; }
        internal ArcadeDifficulty Difficulty { get; }
        internal Entry Player => entries[0];
        internal Entry[] Standings => standings;
        internal bool RivalActive(int slot) => entries[slot + 1].Active;

        internal ArcadeRace(TimedGates playerTiming, IArcadeRival[] rivals, ArcadeDifficulty difficulty,
            float timeLimit = DefaultTimeLimit, int[] rivalIds = null, Func<int, Vector3> gridOffset = null, bool simulateContacts = true)
        {
            this.rivals = rivals;
            this.timeLimit = timeLimit;
            this.gridOffset = gridOffset ?? GridOffset;
            this.simulateContacts = simulateContacts;
            Difficulty = difficulty;
            start = playerTiming.Gates[0];
            rivalIds ??= DefaultRivals;
            int count = rivalIds.Length + 1;
            entries = new Entry[count];
            standings = new Entry[count];
            contacts = new bool[count, count];
            traffic = new RivalTraffic[count];
            entries[0] = new Entry(0, playerTiming);
            for (int i = 1; i < entries.Length; i++)
                entries[i] = new Entry(rivalIds[i - 1], new TimedGates(playerTiming.Layout, playerTiming.LapCount, playerTiming.AllowLapSkip, playerTiming.AlternateGates,
                    playerTiming.MissRadius));
        }

        internal void Reset(bool arm, Vector3 playerPosition)
        {
            Armed = arm;
            Over = false;
            paid = false;
            Countdown = CountdownDuration;
            RaceTime = 0f;
            Array.Clear(contacts, 0, contacts.Length);
            bool classicFinalGrid = entries.Length == 3 &&
                entries[1].Index <= DefaultRivals.Length && entries[2].Index <= DefaultRivals.Length;
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                entry.Timing.Reset();
                entry.Retired = entry.Impact = false;
                Vector3 position = playerPosition;
                if (i > 0)
                {
                    Vector3 grid = gridOffset(classicFinalGrid ? entry.Index : i);
                    rivals[i - 1].Reset(grid);
                    position += grid;
                }
                entry.Motion = new RaceMotion(position, position);
                standings[i] = entry;
            }
        }

        private Vector3 GridOffset(int index)
        {
            Vector3 local = index == 3 ? new Vector3(0f, 12f, 0f) : Vector3.right * (index == 1 ? -14f : 14f);
            return start.Orientation * local;
        }

        internal void Arm() => Armed = true;

        internal bool BeginStep(float dt)
        {
            if (!Armed || Over)
                return false;

            if (Countdown > 0f)
            {
                Countdown = Mathf.Max(0f, Countdown - dt);
                if (Countdown > 0f)
                    return false;

                foreach (Entry entry in entries)
                    entry.Timing.StartClock();
            }

            RaceTime += dt;
            return true;
        }

        internal bool Step(RaceMotion playerMotion, float dt)
        {
            Player.Motion = playerMotion;
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                traffic[i] = new RivalTraffic(entry.Index, entry.Motion, entry.Active, dt, entry.Timing.Next);
            }
            for (int i = 1; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (entry.Active)
                    entry.Motion = rivals[i - 1].Fly(entry.Timing, traffic, RaceTime, dt);
            }

            foreach (Entry entry in entries)
                entry.Impact = false;
            if (simulateContacts)
                ResolveContacts();

            bool playerCrossed = false;
            Over = true;
            for (int i = 0; i < entries.Length; i++)
            {
                Entry entry = entries[i];
                if (!entry.Active)
                    continue;

                int priorCollisions = entry.Timing.Collisions;
                int priorMisses = entry.Timing.MissedGates;
                entry.Timing.ObserveTerrain(entry.Motion.TerrainContact);
                if (entry.Motion.DebrisContact)
                    entry.Timing.AddCollision(debris: true);
                if (entry.Motion.GateContact || (entry.Motion.Crashed && entry.Motion.Rejoining))
                    entry.Timing.AddCollision();
                bool wrecked = entry.Motion.Crashed && !entry.Motion.Rejoining;
                Vector3 from = entry.Motion.Rejoining ? entry.Motion.To : entry.Motion.From;
                bool crossed = !wrecked && entry.Timing.Step(from, entry.Motion.To, dt);
                if (entry.Index == 0)
                    playerCrossed = crossed;
                else
                {
                    RivalIncident incident = entry.Impact ? RivalIncident.CraftContact : RivalIncident.None;
                    if (entry.Timing.Collisions > priorCollisions)
                        incident |= RivalIncident.EnvironmentContact;
                    if (entry.Timing.MissedGates > priorMisses)
                        incident |= RivalIncident.MissedGate;
                    if (incident != RivalIncident.None)
                        rivals[i - 1].OnIncident(incident, RaceTime);
                }

                entry.Retired = wrecked || (!entry.Timing.Finished && RaceTime >= timeLimit);
                Over &= !entry.Active;
            }

            Array.Sort(standings, Compare);
            if (Over && !paid && Countdown <= 0f)
                PayCareer();
            return playerCrossed;
        }

        private void PayCareer()
        {
            paid = true;
            if (CareerDiscipline == null || entries.Length < 2)
                return;
            int position = Array.FindIndex(standings, entry => entry.Index == 0) + 1;
            CareerProfile.Current.RecordRace(CareerDiscipline.Value, position,
                Player.Timing.Finished && !Player.Retired, entries.Length, CareerEvent);
        }

        private void ResolveContacts()
        {
            for (int i = 0; i < entries.Length; i++)
            {
                Entry a = entries[i];
                if (!a.Active || a.Motion.Crashed)
                    continue;

                for (int j = i + 1; j < entries.Length; j++)
                {
                    Entry b = entries[j];
                    if (!b.Active || b.Motion.Crashed)
                        continue;

                    if (contacts[i, j])
                    {
                        if ((a.Motion.To - b.Motion.To).sqrMagnitude > SeparationDistance * SeparationDistance)
                            contacts[i, j] = false;
                        continue;
                    }
                    if (!ContactDuringStep(a.Motion, b.Motion))
                        continue;

                    contacts[i, j] = true;
                    a.Timing.AddCollision();
                    b.Timing.AddCollision();
                    a.Impact = b.Impact = true;
                }
            }
        }

        private static bool ContactDuringStep(RaceMotion a, RaceMotion b)
        {
            Vector3 start = a.From - b.From;
            Vector3 travel = (a.To - b.To) - start;
            float fraction = travel.sqrMagnitude > .000001f ? Mathf.Clamp01(-Vector3.Dot(start, travel) / travel.sqrMagnitude) : 0f;
            return (start + travel * fraction).sqrMagnitude <= ContactDistance * ContactDistance;
        }

        private static int Compare(Entry a, Entry b)
        {
            int status = ResultOrder(a).CompareTo(ResultOrder(b));
            if (status != 0)
                return status;
            if (a.Timing.Finished)
            {
                int finish = a.Timing.AdjustedTime.CompareTo(b.Timing.AdjustedTime);
                return finish != 0 ? finish : a.Index.CompareTo(b.Index);
            }

            int gate = b.Timing.Next.CompareTo(a.Timing.Next);
            if (gate != 0)
                return gate;

            if (!float.IsNaN(a.Motion.RouteProgress) && !float.IsNaN(b.Motion.RouteProgress))
            {
                int progress = b.Motion.RouteProgress.CompareTo(a.Motion.RouteProgress);
                return progress != 0 ? progress : a.Index.CompareTo(b.Index);
            }

            float distanceA = (a.Timing.Gates[a.Timing.Next].Center - a.Motion.To).sqrMagnitude;
            float distanceB = (b.Timing.Gates[b.Timing.Next].Center - b.Motion.To).sqrMagnitude;
            int distance = distanceA.CompareTo(distanceB);
            return distance != 0 ? distance : a.Index.CompareTo(b.Index);
        }

        private static int ResultOrder(Entry entry) => entry.Timing.Finished ? 0 : entry.Retired ? 2 : 1;

        internal void Render()
        {
            for (int i = 0; i < rivals.Length; i++)
                rivals[i].Render(entries[i + 1].Active);
        }

        internal bool VerifyFinish(string course)
        {
            if (!Over)
                return false;

            int finished = 0;
            if (Player.Timing.LapCount > 1)
            {
                TimedGates timing = Player.Timing;
                var laps = new string[timing.CompletedLaps];
                for (int lap = 0; lap < laps.Length; lap++)
                    laps[lap] = TrialHud.TimeText(timing.LapTime(lap));
                Debug.Log($"{course} LAP RESULTS: {string.Join(" / ", laps)}; best lap {timing.BestLapIndex + 1}.");
            }
            Debug.Log($"{course} ARCADE DIFFICULTY: {Difficulty}");
            foreach (Entry entry in standings)
            {
                if (entry.Timing.Finished)
                    finished++;
                Debug.Log($"{course} ARCADE {Names[entry.Index]}: {entry.Timing.Elapsed:F2}s + {entry.Timing.Penalty:F0}s; " +
                          $"gate {entry.Timing.Next}/{entry.Timing.Gates.Length}; sectors {entry.Timing.CompletedSectors}/3");
            }

            for (int i = 0; i < rivals.Length; i++)
                Debug.Log($"{course} {Names[entries[i + 1].Index]} BOOST: {rivals[i].BoostSeconds:F2}s");

            bool passed = finished == entries.Length && VerifyRules() && VerifyRivalDecisions() && VerifyRivalRecovery() &&
                (Player.Timing.LapCount == 1 || VerifyLapTiming(Player.Timing));
            if (passed)
                Debug.Log($"{course} ARCADE SMOKE PASS: all four pilots finished; sectors, penalty scoring, and adjusted standings verified.");
            else
                Debug.LogError($"{course} ARCADE SMOKE FAILED: {finished}/{entries.Length} finished or a race rule or rival decision check failed.");
            Application.Quit(passed ? 0 : 1);
            return true;
        }

        private static bool VerifyRivalDecisions()
        {
            var course = RaceGate.Layout(new[]
            {
                Vector3.zero, new Vector3(0f, 0f, 180f), new Vector3(120f, 0f, 260f)
            }, 74f, 48f, true);
            var timing = new TimedGates(course);
            timing.Step(Vector3.back, Vector3.forward, .02f);
            RaceGate bend = course[1];
            Vector3 position = bend.Center - bend.Normal * 104f;
            Vector3 velocity = bend.Normal * 90f;
            RivalTemperament rook = RivalTemperament.For(1);
            RivalTemperament vale = RivalTemperament.For(2);
            RivalTemperament kite = RivalTemperament.For(3);
            var novice = new RivalNavigator(1, rook, RivalSkill.For(ArcadeDifficulty.Easy));
            var experienced = new RivalNavigator(1, rook, RivalSkill.For(ArcadeDifficulty.Hard));
            var cautious = new RivalNavigator(3, kite, RivalSkill.For(ArcadeDifficulty.Hard));
            RivalTraffic[] empty = Array.Empty<RivalTraffic>();
            float noviceLine = novice.Plan(timing, empty, position, velocity, 0f, out _, out _).x;
            float experiencedLine = experienced.Plan(timing, empty, position, velocity, 0f, out _, out _).x;
            float outsideLine = cautious.Plan(timing, empty, position, velocity, 0f, out _, out _).x;
            Vector3 neighbor = position + bend.Orientation * new Vector3(6f, 0f, 12f);
            var traffic = new[] { new RivalTraffic(2, new RaceMotion(neighbor, neighbor), true, .02f) };
            experienced.Reset();
            float yieldingLine = experienced.Plan(timing, traffic, position, velocity, 0f, out _, out _).x;
            if (experiencedLine <= noviceLine + 1f || outsideLine >= kite.Lane.x - .5f ||
                yieldingLine >= experiencedLine - 1f)
                return false;

            foreach (float speed in new[] { 122f, 43f })
            {
                for (int opponent = 0; opponent < Names.Length; opponent++)
                {
                    if (!VerifyOvertaking(course, timing, speed, opponent) ||
                        !VerifyPassingDefense(course, timing, speed, opponent) ||
                        !VerifyCounterpasses(course, speed, opponent))
                        return false;
                }

                if (!VerifyOpponentHistory(timing, bend, speed))
                    return false;
            }

            var rookBurst = new RivalBurst();
            var valeBurst = new RivalBurst();
            var kiteBurst = new RivalBurst();
            rookBurst.Reset(0f);
            valeBurst.Reset(0f);
            kiteBurst.Reset(0f);
            return rookBurst.Request(0f, true, rook) && valeBurst.Request(0f, true, vale) &&
                kiteBurst.Request(0f, true, kite) && rookBurst.Request(.8f, true, rook) &&
                valeBurst.Request(.8f, true, vale) && !kiteBurst.Request(.8f, true, kite) &&
                !valeBurst.Request(1.4f, true, vale) && rookBurst.Request(1.4f, true, rook) &&
                !rookBurst.Request(1.45f, false, rook) && !rookBurst.Request(1.6f, true, rook);
        }

        private static bool VerifyOvertaking(RaceGate[] course, TimedGates timing, float speed, int opponent)
        {
            const float dt = .02f;
            RaceGate bend = course[1];
            Vector3 position = bend.Center - bend.Normal * (speed * .65f);
            Vector3 velocity = bend.Normal * speed;
            Vector3 player = position + bend.Orientation * new Vector3(1.5f, 8f, speed * .15f);
            var traffic = new[]
            {
                new RivalTraffic(opponent, new RaceMotion(player, player + velocity * (.79f * dt)), true, dt, 1)
            };
            RivalSkill skill = RivalSkill.For(ArcadeDifficulty.Normal);
            var rook = new RivalNavigator(1, RivalTemperament.For(1), skill);
            var vale = new RivalNavigator(2, RivalTemperament.For(2), skill);
            var kite = new RivalNavigator(3, RivalTemperament.For(3), skill);
            rook.Reset();
            vale.Reset();
            kite.Reset();

            Vector2 passing = rook.Plan(timing, traffic, position, velocity, 0f, out _, out _);
            vale.Plan(timing, traffic, position, velocity, 0f, out _, out _);
            kite.Plan(timing, traffic, position, velocity, 0f, out _, out _);
            if ((opponent != 1 && (rook.TrafficAction != RivalTrafficAction.Passing || Mathf.Abs(passing.x - 1.5f) > 12f)) ||
                (opponent != 2 && vale.TrafficAction != RivalTrafficAction.SettingUpPass) ||
                (opponent != 3 && kite.TrafficAction != RivalTrafficAction.Yielding))
                return false;

            var afterBend = new TimedGates(course);
            afterBend.Step(Vector3.back, Vector3.forward, dt);
            afterBend.Step(bend.Center - bend.Normal, bend.Center + bend.Normal, dt);
            RaceGate exit = course[2];
            position = bend.Center + exit.Normal * 16f;
            velocity = exit.Normal * speed;
            player = position + exit.Normal * 16f;
            traffic[0] = new RivalTraffic(opponent, new RaceMotion(player, player + velocity * (.78f * dt)), true, dt, 2);
            vale.Plan(afterBend, traffic, position, velocity, .8f, out _, out _);
            kite.Plan(afterBend, traffic, position, velocity, .8f, out _, out _);
            return (opponent == 2 || vale.TrafficAction == RivalTrafficAction.Passing) &&
                (opponent == 3 || kite.TrafficAction == RivalTrafficAction.Passing);
        }

        private static bool VerifyPassingDefense(RaceGate[] course, TimedGates bendTiming, float speed, int opponent)
        {
            const float dt = .02f;
            RaceGate bend = course[1];
            Vector3 approach = bend.Normal * speed;
            Vector3 position = bend.Center - approach * .85f;
            Vector3 player = position + bend.Orientation * new Vector3(21f, 0f, -speed * .30f);
            var traffic = new[] { new RivalTraffic(opponent, new RaceMotion(player, player + approach * (1.45f * dt)), true, dt, 1) };
            RivalSkill skill = RivalSkill.For(ArcadeDifficulty.Normal);
            var rook = new RivalNavigator(1, RivalTemperament.For(1), skill);
            var vale = new RivalNavigator(2, RivalTemperament.For(2), skill);
            var kite = new RivalNavigator(3, RivalTemperament.For(3), skill);
            rook.Reset();
            vale.Reset();
            kite.Reset();

            float cover = rook.Plan(bendTiming, traffic, position, approach, 0f, out _, out _).x;
            vale.Plan(bendTiming, traffic, position, approach, 0f, out _, out _);
            float room = kite.Plan(bendTiming, traffic, position, approach, 0f, out _, out _).x;
            if ((opponent != 1 && (rook.TrafficAction != RivalTrafficAction.Covering || cover < 3f)) ||
                (opponent != 2 && vale.TrafficAction != RivalTrafficAction.HoldingInside) ||
                (opponent != 3 && (kite.TrafficAction != RivalTrafficAction.GivingRoom || room >= 0f)))
            {
                Debug.LogError($"Rival defense approach at {speed:F0} m/s: Rook {rook.TrafficAction} ({cover:F1}), Vale {vale.TrafficAction}, Kite {kite.TrafficAction} ({room:F1}).");
                return false;
            }

            player = position + bend.Orientation * new Vector3(6f, 0f, -3f);
            traffic[0] = new RivalTraffic(opponent, new RaceMotion(player, player + approach * dt), true, dt, 1);
            float alongside = rook.Plan(bendTiming, traffic, position, approach, .2f, out _, out _).x;
            kite.Plan(bendTiming, traffic, position, approach, .2f, out _, out _);
            if ((opponent != 1 && alongside > .1f) ||
                (opponent != 3 && kite.TrafficAction != RivalTrafficAction.Yielding))
            {
                Debug.LogError($"Rival defense alongside at {speed:F0} m/s: Rook line {alongside:F1}, Kite {kite.TrafficAction}.");
                return false;
            }

            var straightTiming = new TimedGates(course);
            straightTiming.Step(Vector3.back, Vector3.forward, dt);
            straightTiming.Step(bend.Center - bend.Normal, bend.Center + bend.Normal, dt);
            RaceGate exit = course[2];
            approach = exit.Normal * speed;
            position = exit.Center - approach * .95f;
            player = position + exit.Orientation * new Vector3(-16f, 0f, -speed * .30f);
            traffic[0] = new RivalTraffic(opponent, new RaceMotion(player, player + approach * (1.45f * dt)), true, dt, 2);
            vale.Plan(straightTiming, traffic, position, approach, 2f, out _, out _);
            return opponent == 2 || vale.TrafficAction == RivalTrafficAction.AnsweringPass;
        }

        private static bool VerifyCounterpasses(RaceGate[] course, float speed, int opponent)
        {
            const float dt = .02f;
            var timing = new TimedGates(course);
            timing.Step(Vector3.back, Vector3.forward, dt);
            RaceGate bend = course[1];
            Vector3 approach = bend.Normal * speed;
            Vector3 position = bend.Center - approach * .85f;
            Vector3 player = position + bend.Orientation * new Vector3(13f, 0f, -speed * .24f);
            var traffic = new[] { new RivalTraffic(opponent, new RaceMotion(player, player + approach * (1.4f * dt)), true, dt, 1) };
            RivalSkill skill = RivalSkill.For(ArcadeDifficulty.Normal);
            var rook = new RivalNavigator(1, RivalTemperament.For(1), skill);
            var vale = new RivalNavigator(2, RivalTemperament.For(2), skill);
            var kite = new RivalNavigator(3, RivalTemperament.For(3), skill);
            rook.Reset();
            vale.Reset();
            kite.Reset();

            rook.Plan(timing, traffic, position, approach, 0f, out _, out _);
            vale.Plan(timing, traffic, position, approach, 0f, out _, out _);
            kite.Plan(timing, traffic, position, approach, 0f, out _, out _);
            if (rook.TrafficAction == RivalTrafficAction.Counterpassing || vale.TrafficAction == RivalTrafficAction.Counterpassing ||
                kite.TrafficAction == RivalTrafficAction.Counterpassing)
                return false;

            player = position + bend.Orientation * new Vector3(-15f, 0f, 14f);
            traffic[0] = new RivalTraffic(opponent, new RaceMotion(player, player + approach * dt), true, dt, 1);
            rook.Plan(timing, traffic, position, approach, .3f, out _, out _);
            vale.Plan(timing, traffic, position, approach, .3f, out _, out _);
            kite.Plan(timing, traffic, position, approach, .3f, out _, out _);
            if ((opponent != 1 && rook.TrafficAction != RivalTrafficAction.Counterpassing) ||
                (opponent != 2 && vale.TrafficAction != RivalTrafficAction.StagingCounterpass) ||
                (opponent != 3 && kite.TrafficAction != RivalTrafficAction.StagingCounterpass))
            {
                Debug.LogError($"Counterpass entry at {speed:F0} m/s: Rook {rook.TrafficAction}, Vale {vale.TrafficAction}, Kite {kite.TrafficAction}.");
                return false;
            }

            timing.Step(bend.Center - bend.Normal, bend.Center + bend.Normal, dt);
            RaceGate exit = course[2];
            approach = exit.Normal * speed;
            position = exit.Center - approach;
            player = position + exit.Orientation * new Vector3(-16f, 0f, 16f);
            traffic[0] = new RivalTraffic(opponent, new RaceMotion(player, player + approach * (.90f * dt)), true, dt, 2);
            vale.Plan(timing, traffic, position, approach, 1.1f, out _, out _);
            kite.Plan(timing, traffic, position, approach, 1.1f, out _, out _);
            if ((opponent != 2 && vale.TrafficAction != RivalTrafficAction.Counterpassing) ||
                (opponent != 3 && kite.TrafficAction != RivalTrafficAction.Counterpassing))
            {
                Debug.LogError($"Counterpass exit at {speed:F0} m/s: Vale {vale.TrafficAction}, Kite {kite.TrafficAction}.");
                return false;
            }

            kite.Reset();
            kite.Plan(timing, traffic, position, approach, 1.1f, out _, out _);
            return kite.TrafficAction != RivalTrafficAction.Counterpassing;
        }

        private static bool VerifyOpponentHistory(TimedGates timing, RaceGate bend, float speed)
        {
            const float dt = .02f;
            Vector3 velocity = bend.Normal * speed;
            Vector3 position = bend.Center - velocity * .85f;
            Vector3 ahead = position + bend.Orientation * new Vector3(-15f, 0f, 15f);
            Vector3 behind = position + bend.Orientation * new Vector3(19f, 0f, -speed * .30f);
            var traffic = new[]
            {
                new RivalTraffic(0, new RaceMotion(bend.Center, bend.Center + velocity * dt), true, dt, 5),
                new RivalTraffic(2, new RaceMotion(behind, behind + velocity * (1.4f * dt)), true, dt, 1)
            };
            var rook = new RivalNavigator(1, RivalTemperament.For(1), RivalSkill.For(ArcadeDifficulty.Normal));
            rook.Plan(timing, traffic, position, velocity, 0f, out _, out _);
            traffic[1] = new RivalTraffic(3, new RaceMotion(ahead, ahead + velocity * dt), true, dt, 1);
            rook.Plan(timing, traffic, position, velocity, .3f, out _, out _);
            if (rook.TrafficAction != RivalTrafficAction.Passing)
                return false;

            traffic[1] = new RivalTraffic(2, new RaceMotion(ahead, ahead + velocity * dt), true, dt, 1);
            rook.Plan(timing, traffic, position, velocity, .6f, out _, out _);
            return rook.TrafficAction == RivalTrafficAction.Counterpassing;
        }

        private static bool VerifyRivalRecovery()
        {
            var gate = new RaceGate(Vector3.zero, Vector3.forward, 72f, 48f);
            Vector2 line = new(14f, 4f);
            var rook = new RivalRecovery(1, 69f);
            var vale = new RivalRecovery(2, 69f);
            var kite = new RivalRecovery(3, 69f);
            Vector3 missed = new(38f, 0f, 2f);
            Vector3 rookReturn = rook.Target(gate, 2, line, missed, 13f);
            Vector3 valeReturn = vale.Target(gate, 2, line, missed, 13f);
            Vector3 kiteReturn = kite.Target(gate, 2, line, missed, 20f);
            if (!(rookReturn.x < valeReturn.x && valeReturn.x < kiteReturn.x &&
                rook.TitanPower(1f, 0f, 0f, 0f) > vale.TitanPower(1f, 0f, 0f, 0f) &&
                vale.OrbitalPace(40f, 0f, 0f) > kite.OrbitalPace(40f, 0f, 0f)))
                return false;

            Vector3 entrySide = Vector3.back * 50f;
            Vector3 rookRetry = rook.Target(gate, 2, line, entrySide, 13f);
            Vector3 valeRetry = vale.Target(gate, 2, line, entrySide, 13f);
            kite.Target(gate, 2, line, entrySide, 20f);
            if (rook.Returning || vale.Returning || kite.Returning || !vale.IsRetrying || valeRetry.x >= rookRetry.x)
                return false;

            rook.Target(gate, 3, line, entrySide, 13f);
            vale.Target(gate, 3, line, entrySide, 20f);
            kite.Target(gate, 3, line, entrySide, 20f);
            rook.OnIncident(RivalIncident.CraftContact, 1f);
            vale.OnIncident(RivalIncident.EnvironmentContact, 1f);
            kite.OnIncident(RivalIncident.CraftContact | RivalIncident.EnvironmentContact, 1f);
            Vector3 drift = Vector3.right * 16f;
            if (rook.IsRetrying || vale.IsRetrying || kite.IsRetrying ||
                rook.UseRetroBrake(drift, Vector3.forward, 1.25f) ||
                !vale.UseRetroBrake(drift, Vector3.forward, 1.25f) ||
                !kite.UseRetroBrake(drift, Vector3.forward, 1.25f) ||
                rook.IsSettling(1.6f) || !vale.IsSettling(1.6f) || !kite.IsSettling(2f))
                return false;

            kite.Reset();
            return !kite.IsSettling(0f) && !kite.IsRetrying && !kite.Returning;
        }

        private static bool VerifyLapTiming(TimedGates race)
        {
            var trial = new TimedGates(race.Layout, race.LapCount);
            for (int i = 0; i < trial.Gates.Length; i++)
            {
                RaceGate gate = trial.Gates[i];
                Vector3 from = gate.Center - gate.Normal;
                Vector3 to = gate.Center + gate.Normal;
                if (trial.ActiveGateIndex != i % race.Layout.Length || !trial.Step(from, to, .1f) ||
                    trial.Finished != (i == trial.Gates.Length - 1))
                    return false;
                if (i > 0 && i % race.Layout.Length == 0 && trial.CompletedSectors != i / race.Layout.Length)
                    return false;
            }

            if (trial.ActiveGateIndex != -1 || trial.CompletedLaps != trial.LapCount ||
                Mathf.Abs(trial.LapTime(0) - .1f * race.Layout.Length) > .01f)
                return false;

            trial.Reset();
            int last = race.Layout.Length - 1;
            for (int i = 0; i < last; i++)
            {
                RaceGate gate = race.Layout[i];
                trial.Step(gate.Center - gate.Normal, gate.Center + gate.Normal, .1f);
            }

            RaceGate missed = race.Layout[last];
            Vector3 wide = missed.Center + missed.Orientation * Vector3.right * missed.Width;
            trial.Step(wide - missed.Normal, wide + missed.Normal, .1f);
            RaceGate line = race.Layout[0];
            Vector3 outside = line.Center + line.Orientation * Vector3.right * (line.InnerHalfWidth + .25f);
            Vector3 inside = line.Center + line.Orientation * Vector3.right * (line.InnerHalfWidth - .25f);
            if (trial.CurrentLap != 1 || trial.MissedGates != 1 ||
                trial.Step(inside + line.Normal, inside - line.Normal, .1f) ||
                trial.Step(outside - line.Normal, outside + line.Normal, .1f) ||
                !trial.Step(inside - line.Normal, inside + line.Normal, .1f) ||
                trial.CurrentLap != 2 || trial.CompletedSectors != 1 || trial.ActiveGateIndex != 1 ||
                trial.MissedGates != 1 || trial.SkippedGates != 1)
                return false;

            trial.Reset();
            if (trial.CompletedLaps != 0 || trial.BestLapIndex != -1 || trial.CurrentLap != 1 ||
                trial.ActiveGateIndex != 0 || trial.Finished || trial.CompletedSectors != 0 || trial.SkippedGates != 0)
                return false;

            trial.StartClock();
            for (int i = 0; i < trial.Gates.Length; i++)
            {
                RaceGate gate = trial.Gates[i];
                float dt = i == 0 ? 2f : i <= race.Layout.Length ? .2f : .1f;
                trial.Step(gate.Center - gate.Normal, gate.Center + gate.Normal, dt);
            }

            return trial.BestLapIndex > 0 && Mathf.Abs(trial.LapTime(0) - .2f * race.Layout.Length) < .01f &&
                Mathf.Abs(trial.LapTime(trial.BestLapIndex) - .1f * race.Layout.Length) < .01f;
        }

        private static bool VerifyRules()
        {
            var gates = RaceGate.Layout(new[] { Vector3.zero, Vector3.forward * 100f, Vector3.forward * 200f,
                Vector3.forward * 300f }, 30f, 30f, true);
            var timing = new TimedGates(gates);
            timing.StartClock();
            var before = new Vector3(20f, 0f, -5f);
            var after = new Vector3(20f, 0f, 5f);
            if (timing.Step(before, after, 1f) || timing.Step(before, after, 1f) || timing.MissedGates != 1)
                return false;

            timing.ObserveTerrain(true);
            timing.ObserveTerrain(true);
            timing.ObserveTerrain(false);
            timing.ObserveTerrain(true);
            if (timing.Collisions != 2 || timing.Penalty != TimedGates.MissSeconds + 2f * TimedGates.CollisionSeconds)
                return false;

            foreach (RaceGate gate in gates)
            {
                if (!timing.Step(gate.Center - gate.Normal, gate.Center + gate.Normal, 1f))
                    return false;
            }

            var clean = new TimedGates(gates);
            clean.StartClock();
            foreach (RaceGate gate in gates)
                clean.Step(gate.Center - gate.Normal, gate.Center + gate.Normal, 2f);

            var penalized = new Entry(0, timing);
            var other = new Entry(1, clean);
            return timing.Finished && timing.CompletedSectors == 3 && timing.Elapsed < clean.Elapsed &&
                   Compare(penalized, other) > 0 && VerifyContactPenalties(gates);
        }

        private static bool VerifyContactPenalties(RaceGate[] gates)
        {
            var race = new ArcadeRace(new TimedGates(gates), Array.Empty<IArcadeRival>(), ArcadeDifficulty.Normal);
            Entry first = race.entries[0];
            Entry second = race.entries[1];
            first.Motion = new RaceMotion(Vector3.left * 12f, Vector3.right * 12f);
            second.Motion = new RaceMotion(Vector3.right * 12f, Vector3.left * 12f);

            for (int i = 2; i < race.entries.Length; i++)
            {
                Vector3 away = Vector3.up * 40f * i;
                race.entries[i].Motion = new RaceMotion(away, away);
            }

            race.ResolveContacts();
            if (!first.Impact || !second.Impact || first.Timing.Collisions != 1 || second.Timing.Collisions != 1)
                return false;

            first.Motion = new RaceMotion(Vector3.zero, Vector3.zero);
            second.Motion = new RaceMotion(Vector3.right, Vector3.right);
            race.ResolveContacts();
            if (first.Timing.Collisions != 1 || second.Timing.Collisions != 1)
                return false;

            second.Motion = new RaceMotion(Vector3.right * 12f, Vector3.right * 12f);
            race.ResolveContacts();
            second.Motion = new RaceMotion(Vector3.right * 12f, Vector3.zero);
            race.ResolveContacts();
            return first.Timing.Collisions == 2 && second.Timing.Collisions == 2 &&
                   race.entries[2].Timing.Collisions == 0 && race.entries[3].Timing.Collisions == 0;
        }
    }
}
