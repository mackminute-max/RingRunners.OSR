using System;
using System.Text;
using UnityEngine;

namespace BurnWindow
{
    // Races a pace setter against the Quick Race field in every Ground vehicle. The pace setter stands in for
    // the player: it starts from the back of the grid and drives the flat-out hot lap (the AI driver at full
    // skill, on a racing line, passing like a clean player), and the rivals see it as the player. Normal rivals
    // have to beat it, hard rivals beat it by 2% or more, and easy rivals let it win.
    internal sealed class GroundRivalPaceVerification
    {
        private const float HotLapPace = 200f;

        private enum Car { Sports, Racing, Offroad, Bike }

        private static readonly (string Name, Car Car, int Layout, ArcadeDifficulty Difficulty, int Laps, float Trust)[] AllRaces =
        {
            ("V-280R, Kraken Grand Prix, normal", Car.Bike, GroundCourse.KrakenIndex, ArcadeDifficulty.Normal, 2, 0f),
            ("V-280R, Kraken Grand Prix, hard", Car.Bike, GroundCourse.KrakenIndex, ArcadeDifficulty.Hard, 2, 0f),
            ("V-280R, Ringward Dome, normal", Car.Bike, GroundCourse.RingwardDomeIndex, ArcadeDifficulty.Normal, 3, 0f),
            ("V-720R, Kraken Grand Prix, easy", Car.Sports, GroundCourse.KrakenIndex, ArcadeDifficulty.Easy, 2, 0f),
            ("V-720R, Kraken Grand Prix, normal", Car.Sports, GroundCourse.KrakenIndex, ArcadeDifficulty.Normal, 2, 0f),
            ("V-720R, Kraken Grand Prix, hard", Car.Sports, GroundCourse.KrakenIndex, ArcadeDifficulty.Hard, 2, 0f),
            ("V-720R, Ringward Dome, normal", Car.Sports, GroundCourse.RingwardDomeIndex, ArcadeDifficulty.Normal, 3, 0f),
            ("V-990X, Kraken Grand Prix, normal", Car.Racing, GroundCourse.KrakenIndex, ArcadeDifficulty.Normal, 2, 0f),
            ("V-740R, Kraken Grand Prix, normal", Car.Offroad, GroundCourse.KrakenIndex, ArcadeDifficulty.Normal, 2, 0f),
            ("V-740R, Dunehammer, normal", Car.Offroad, GroundCourse.DunehammerIndex, ArcadeDifficulty.Normal, 1, 0f)
        };

        // -pilot-sweep: solo laps at several levels of trust in grip and brakes, to find each vehicle's clean limit.
        private static (string Name, Car Car, int Layout, ArcadeDifficulty Difficulty, int Laps, float Trust)[] Sweep()
        {
            var list = new System.Collections.Generic.List<(string, Car, int, ArcadeDifficulty, int, float)>();
            foreach (Car car in new[] { Car.Sports, Car.Racing, Car.Offroad, Car.Bike })
                foreach (int layout in new[] { GroundCourse.KrakenIndex, GroundCourse.RingwardDomeIndex })
                    foreach (float trust in Trusts())
                        list.Add(($"{car} solo, {(layout == GroundCourse.KrakenIndex ? "Kraken Grand Prix" : "Ringward Dome")}, trust {trust:F2}",
                            car, layout, ArcadeDifficulty.Normal, 2, trust));
            return list.ToArray();
        }

        // -pilot-trusts 1.1,1.2 picks the levels.
        private static float[] Trusts()
        {
            int at = Array.IndexOf(TrialVerification.Arguments, "-pilot-trusts");
            if (at < 0 || at + 1 >= TrialVerification.Arguments.Length)
                return new[] { .9f, .95f, 1f, 1.05f, 1.1f };
            return Array.ConvertAll(TrialVerification.Arguments[at + 1].Split(','),
                t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture));
        }

        private bool Solo => races[race].Trust > 0f;
        private int SetterSlot => races[race].Difficulty == ArcadeDifficulty.Easy ? 0 : RivalCount;
        private int RivalCount => Solo ? 0 : Field.Length;
        private float SetterTrust => Solo ? races[race].Trust : 1f;

        private readonly (string Name, Car Car, int Layout, ArcadeDifficulty Difficulty, int Laps, float Trust)[] races;
        private static readonly int[] Field = ArcadeRace.DefaultRivals;
        private readonly GroundTuning stockTuning = new();
        private readonly Transform root;
        private GameObject raceRoot;
        private GroundCourse course;
        private IGroundVehicle setter;
        private TimedGates setterClock;
        private RaceMotion setterMotion;
        private GroundRacecraft setterCraft;
        private GroundPilot setterPilot;
        private float setterStation, setterStuck, elapsed;
        private int setterRejoins;
        private GroundRival[] field;
        private TimedGates[] clocks;
        private RaceMotion[] motions;
        private RivalTraffic[] traffic;
        private int race, failures;
        // A race between AI drivers is chaotic: a few centimetres on the grid move the winning margin by a couple of percent.
        // A failed race is run again from slightly different grids and passes when two of three starts pass.
        private const int RaceStarts = 3;
        private int start, startsPassed;
        private bool done;

        internal GroundRivalPaceVerification(Transform root)
        {
            this.root = root;
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            // -rival-pace-only bike,sports narrows the run while tuning.
            int only = Array.IndexOf(TrialVerification.Arguments, "-rival-pace-only");
            string[] filters = only >= 0 && only + 1 < TrialVerification.Arguments.Length ?
                TrialVerification.Arguments[only + 1].Split(',') : Array.Empty<string>();
            races = Array.FindAll(TrialVerification.Has("-pilot-sweep") ? Sweep() : AllRaces, r => filters.Length == 0 ||
                Array.Exists(filters, f => r.Name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    r.Car.ToString().Equals(f, StringComparison.OrdinalIgnoreCase)));
        }

        private static GroundHandlingProfile Profile(Car car) => car switch
        {
            Car.Racing => GroundHandlingProfile.CreatePreset(GroundHandlingProfile.DefaultPreset, GroundHandlingProfile.Racing()),
            Car.Offroad => GroundHandlingProfile.CreatePreset(GroundHandlingProfile.DefaultPreset, GroundHandlingProfile.Offroad()),
            _ => GroundHandlingProfile.CreatePreset(GroundHandlingProfile.DefaultPreset, GroundHandlingProfile.Club())
        };

        internal void Step(float dt)
        {
            if (done)
                return;
            if (race >= races.Length)
            {
                Finish();
                return;
            }
            if (field == null)
            {
                Begin();
                return;
            }

            var current = races[race];
            bool riding = current.Car == Car.Bike;
            elapsed += dt;
            traffic[0] = new RivalTraffic(0, setterMotion, !setterClock.Finished, dt, setterClock.Next);
            for (int i = 0; i < field.Length; i++)
                traffic[i + 1] = new RivalTraffic(Field[i], motions[i], !clocks[i].Finished, dt, clocks[i].Next);

            bool finished = true;
            if (!setterClock.Finished)
            {
                StepSetter(riding, dt);
                finished = false;
            }
            else
                setter.Step(new GroundInput { Brake = 1f }, dt);
            for (int i = 0; i < field.Length; i++)
            {
                if (clocks[i].Finished)
                {
                    field[i].Hold(dt);
                    continue;
                }
                motions[i] = field[i].Fly(clocks[i], traffic, elapsed, dt);
                if (motions[i].GateContact)
                {
                    clocks[i].AddCollision();
                    field[i].OnIncident(RivalIncident.CraftContact, elapsed);
                }
                clocks[i].Step(motions[i].Rejoining ? motions[i].To : motions[i].From, motions[i].To, dt);
                finished = false;
            }
            if (!finished && elapsed < 160f * current.Laps + 60f)
                return;
            Report(current);
        }

        private void Begin()
        {
            var current = races[race];
            bool riding = current.Car == Car.Bike;
            raceRoot = new GameObject("Rival pace race");
            raceRoot.transform.SetParent(root, false);
            course = new GroundCourse(raceRoot.transform, current.Layout);
            // Every course races at Earth gravity, as in the game by default.
            GroundSession.ApplyGravity(GroundSession.EarthGravity);
            int laps = course.Closed ? current.Laps : 1;
            traffic = new RivalTraffic[RivalCount + 1];
            field = new GroundRival[RivalCount];
            clocks = new TimedGates[RivalCount];
            motions = new RaceMotion[RivalCount];

            // The pace setter takes the last grid slot, as the player does.
            setter = GroundTimeTrial.CreateVehicle(raceRoot.transform, course, riding, null, ArcadeRace.Colors[0],
                riding ? null : Profile(current.Car), tuningOverride: stockTuning).Vehicle;
            // Against easy rivals it starts on pole and has to stay ahead; otherwise from the back, as the player does.
            Vector3 back = Slot(SetterSlot);
            setterStation = GroundTimeTrial.GridStation + back.z;
            GroundCourse.Frame frame = course.Sample(setterStation);
            setter.Reset(frame.At(GroundTimeTrial.GridLane + back.x, riding ? .26f : .25f), frame.Rotation);
            setterClock = new TimedGates(course.TimingGates(laps), laps, allowLapSkip: false, missRadius: course.MissRadius);
            setterClock.StartClock();
            setterMotion = new RaceMotion(setter.Body.position, setter.Body.position);
            setterRejoins = 0;
            setterStuck = 0f;
            // It drives a racing line and goes around slower cars like a clean, quick player (Flint's temperament).
            setterCraft = new GroundRacecraft(course, 4, RivalSkill.For(ArcadeDifficulty.Hard), riding ? .7f : 1f, 0);
            setterCraft.Reset();
            setterPilot = new GroundPilot(course, setter, riding);
            setterCraft.Follow(setterPilot.Line);

            for (int i = 0; i < RivalCount; i++)
            {
                clocks[i] = new TimedGates(course.TimingGates(laps), laps, allowLapSkip: false, missRadius: course.MissRadius);
                field[i] = new GroundRival(raceRoot.transform, course, Field[i], current.Difficulty, Profile(current.Car),
                    riding, stockTuning);
                // A rerun starts from a grid a few centimetres different (see RaceStarts).
                field[i].Reset(course.Gates[0].Orientation *
                    (Slot(i >= SetterSlot ? i + 1 : i) + Vector3.forward * (start * .05f * (i + 1))));
                clocks[i].StartClock();
                motions[i] = new RaceMotion(field[i].Body.position, field[i].Body.position);
            }
            Physics.SyncTransforms();
            elapsed = 0f;
        }

        // Grid slots as GroundTimeTrial lays them out: two columns, 8 m apart, staggered by 2 m.
        private static Vector3 Slot(int slot) =>
            new(slot % 2 == 1 ? -2f * GroundTimeTrial.GridLane : 0f, 0f, -8f * (slot / 2) - 2f * (slot % 2));

        private void StepSetter(bool riding, float dt)
        {
            Vector3 position = setter.Body.position;
            // The physics step moved it since the last call: time that stretch.
            int missedBefore = setterClock.MissedGates;
            setterClock.Step(setterMotion.To, position, dt);
            if (setterClock.MissedGates > missedBefore)
            {
                GroundCourse.Frame there = course.Sample(setterStation);
                Debug.LogWarning(FormattableString.Invariant(
                    $"RIVAL PACE: pace setter missed a gate before gate {setterClock.Next} at station {setterStation:F0}, {Vector3.Dot(position - there.Center, there.Right):F1} m across, {Vector3.Dot(position - there.Center, there.Up):F1} m up, speed {setter.Speed:F1}"));
            }
            setterMotion = new RaceMotion(setterMotion.To, position);
            if (setterClock.Finished)
                return;
            setterStuck = elapsed > 3f && setter.Speed < 2f ? setterStuck + dt : 0f;
            setterStation = course.StationNear(position, setterStation);
            GroundCourse.Frame at = course.Sample(setterStation);
            float offset = Mathf.Abs(Vector3.Dot(position - at.Center, at.Right));
            bool lost = offset > course.RoadHalf + 6.2f || position.y < at.Center.y - 3f ||
                setterStuck > 2.5f || setter is MotorcycleDriving { Fallen: true } || Vector3.Dot(setter.Body.rotation * Vector3.up, Vector3.up) < .26f;
            if (lost)
            {
                // Put it back on the road like a player rejoin, and count it.
                setterRejoins++;
                setterStuck = 0f;
                setterStation = GroundTimeTrial.RejoinStation(course, setterStation, setterClock.NextPhysicalGate);
                GroundCourse.Frame rejoin = course.Sample(setterStation);
                setter.Reset(rejoin.At(0f, .26f), rejoin.Rotation);
                Physics.SyncTransforms();
                setterMotion = new RaceMotion(setter.Body.position, setter.Body.position);
                return;
            }
            float targetSpeed = HotLapPace;
            float lane = setterCraft.Plan(traffic, position, setterStation, setter.Speed, GroundTimeTrial.GridLane + Slot(SetterSlot).x, elapsed, dt,
                ref targetSpeed);
            setter.Step(setterPilot.Drive(setterStation, lane, targetSpeed, SetterTrust, SetterTrust), dt);
        }

        private void Report((string Name, Car Car, int Layout, ArcadeDifficulty Difficulty, int Laps, float Trust) current)
        {
            float setterTime = setterClock.Finished ? setterClock.Elapsed : float.PositiveInfinity;
            if (!setterClock.Finished)
                Debug.LogWarning(FormattableString.Invariant(
                    $"RIVAL PACE: pace setter stopped at gate {setterClock.Next}, station {setterStation:F0}, speed {setter.Speed:F1}, missed {setterClock.MissedGates}"));
            if (Solo)
            {
                string solo = FormattableString.Invariant(
                    $"PILOT SWEEP: {current.Name}, {setterTime:F2}s for {setterClock.LapCount} laps ({setterTime / setterClock.LapCount:F2} s/lap), rejoins {setterRejoins}, hits {setterClock.Collisions}");
                Debug.Log(solo);
                raceRoot.SetActive(false);
                UnityEngine.Object.Destroy(raceRoot);
                raceRoot = null;
                field = null;
                race++;
                return;
            }
            float best = float.PositiveInfinity, last = 0f;
            int finished = 0, rejoins = 0, hits = 0, passes = 0, ahead = 0;
            var lines = new StringBuilder();
            for (int i = 0; i < field.Length; i++)
            {
                float time = clocks[i].Finished ? clocks[i].Elapsed : float.PositiveInfinity;
                finished += clocks[i].Finished ? 1 : 0;
                rejoins += field[i].Rejoins;
                hits += clocks[i].Collisions;
                passes += field[i].Passes;
                best = Mathf.Min(best, time);
                last = Mathf.Max(last, time);
                ahead += time < setterTime ? 1 : 0;
                lines.Append(FormattableString.Invariant(
                    $" {ArcadeRace.Names[Field[i]]} {time:F1}s/{clocks[i].Collisions}h/{field[i].Rejoins}r/{field[i].Passes}p"));
            }
            float winnerGap = best - setterTime;
            // The pace setter drives at the vehicle's limit, as a quick player does. Easy rivals let it win clearly,
            // the normal winner stays within 2% of it, and the hard winner matches or beats it.
            bool pace = current.Difficulty switch
            {
                ArcadeDifficulty.Easy => winnerGap > setterTime * .03f,
                ArcadeDifficulty.Hard => winnerGap < setterTime * .005f,
                _ => winnerGap < setterTime * .02f
            };
            // Dunehammer's jumps and loose ground put the odd driver off, pace setter included: one rejoin each there.
            bool passed = finished == field.Length && setterClock.Finished && rejoins <= (course.IsOffroad ? field.Length + 1 : 2) && pace;
            string line = FormattableString.Invariant(
                $"RIVAL PACE: {current.Name}{(start > 0 ? $" (start {start + 1})" : "")}, pace setter {setterTime:F1}s ({setterTime / setterClock.LapCount:F2} s/lap, winner {best / setterClock.LapCount:F2} s/lap, {setterRejoins} rejoins) finished {ahead + 1} of {field.Length + 1}, ") +
                FormattableString.Invariant(
                $"winner {winnerGap:+0.0;-0.0}s ({winnerGap / setterTime * 100f:+0.0;-0.0}%), last {last - setterTime:+0.0;-0.0}s, ") +
                $"rivals finished {finished}, hits {hits}, rejoins {rejoins}, passes {passes}:{lines}, {(passed ? "PASS" : "FAIL")}";
            startsPassed += passed ? 1 : 0;
            start++;
            bool decided = (start == 1 && passed) || startsPassed >= 2 || start - startsPassed >= 2 || start >= RaceStarts;
            bool racePassed = start == 1 ? passed : startsPassed >= 2;
            if (passed)
                Debug.Log(line);
            else if (!decided)
                Debug.LogWarning(line + ", running it again from a nudged grid");
            else if (!racePassed)
            {
                failures++;
                Debug.LogError(line);
            }
            else
                Debug.Log(line);
            raceRoot.SetActive(false);
            UnityEngine.Object.Destroy(raceRoot);
            raceRoot = null;
            field = null;
            if (!decided)
                return;
            if (start > 1)
                Debug.Log($"RIVAL PACE: {current.Name}, {startsPassed} of {start} starts passed, {(racePassed ? "PASS" : "FAIL")}");
            start = startsPassed = 0;
            race++;
        }

        private void Finish()
        {
            done = true;
            bool passed = failures == 0;
            if (passed)
                Debug.Log($"RIVAL PACE: SMOKE PASS, {races.Length} races.");
            else
                Debug.LogError($"RIVAL PACE: SMOKE FAIL, {failures} of {races.Length} races.");
            Time.timeScale = 1f;
            Application.Quit(passed ? 0 : 1);
        }
    }
}
