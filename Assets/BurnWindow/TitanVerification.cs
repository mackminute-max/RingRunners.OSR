using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace BurnWindow
{
    internal static class TitanVerification
    {
        internal static bool Active => TrialVerification.Has("-titan-championship-smoke") || TrialVerification.Has("-titan-cup-smoke");
        internal static bool AntigravityActive => TrialVerification.Has("-antigrav-championship-smoke");

        internal static bool VerifyAntigravityRound(HoverSeasonEvent entry, ArcadeRace race, bool settled)
        {
            const ChampionshipKind kind = ChampionshipKind.Antigravity;
            var store = new TitanSeasonStore(kind);
            TitanSeason season = store.Read();
            TitanResult result = season.results[entry.Round];
            TimedGates timing = race.Player.Timing;
            if (!settled || !timing.Finished || timing.SkippedGates != 0 || season.round != entry.Round + 1 ||
                season.committed || result?.route != entry.Route || !result.MatchesField(ArcadeRace.DefaultRivals) ||
                !season.schedule.SequenceEqual(ChampionshipSchedule.Draw(kind, seasonId: entry.Season)) ||
                entry.Settle(result) ||
                SceneManager.GetActiveScene().name != HoverCourse.Tracks[entry.Route].Scene)
                return FailAntigravity($"Round {entry.Round + 1} did not finish or settle correctly.");

            if (!VerifySeasonPoints(season))
                return FailAntigravity("Points did not match race results.");

            (int credits, int xp) = season.Closed ? SeasonRewards.ForPlace(season.Place(), season.WonTitle) : (0, 0);
            CareerProfile career = CareerProfile.Load();
            if (career.credits != credits || career.careerXp != xp || career.races != 0 ||
                career.disciplineXp[(int)Discipline.AntiGrav] != xp || career.disciplineXp[(int)Discipline.Orbital] != 0 ||
                career.disciplineXp[(int)Discipline.Atmospheric] != 0 || career.SeasonTitles(kind) != (season.WonTitle ? 1 : 0) ||
                !File.Exists(Path.Combine(TrialVerification.Folder, HoverSeasonEvent.SaveFile)))
                return FailAntigravity("The season save or career payout was incorrect.");

            Debug.Log($"ANTIGRAV ROUND {season.round}: {HoverCourse.Tracks[entry.Route].Scene}, P{result.Place + 1}, {result.Player.time:F2}s.");
            return true;
        }

        internal static bool FailAntigravity(string message)
        {
            Debug.LogError("ANTIGRAV CHAMPIONSHIP SMOKE FAILED: " + message);
            Application.Quit(1);
            return false;
        }

        internal static bool VerifyGroundRound(GroundSeasonEvent entry, ArcadeRace race, bool settled)
        {
            const ChampionshipKind kind = ChampionshipKind.Ground;
            TitanSeason season = new TitanSeasonStore(kind).Read();
            TitanResult result = season.results[entry.Round];
            if (!settled || race.Standings.Any(racer => !racer.Timing.Finished || racer.Retired || racer.Timing.SkippedGates != 0) ||
                season.round != entry.Round + 1 || season.committed || result?.route != entry.Route ||
                !result.MatchesField(ArcadeRace.DefaultRivals) ||
                !season.schedule.SequenceEqual(ChampionshipSchedule.Draw(kind, seasonId: entry.Season, rounds: season.seasonLength)) ||
                entry.Settle(result) || season.SelectLength(SeasonLengths.Standard) ||
                SceneManager.GetActiveScene().name != GroundSeasonEvent.Courses[entry.Route].Scene)
                return FailGround($"Round {entry.Round + 1} did not finish or settle correctly.");

            int offerReputation = season.round > 1
                ? SeasonOffers.Draw(entry.Season, 1, kind).Single(offer => offer.FinishReputation > 0).FinishReputation : 0;
            if (season.AcceptedOffer != null || season.reputation != season.round * 2 + offerReputation + (season.WonTitle ? 3 : 0))
                return FailGround("The between-race offer did not settle correctly.");
            if (!VerifySeasonPoints(season))
                return FailGround("Points did not match race results.");

            (int credits, int xp) = season.Closed ? SeasonRewards.ForPlace(season.Place(), season.WonTitle) : (0, 0);
            CareerProfile career = CareerProfile.Load();
            if (season.payoutCredits != credits || season.payoutXp != xp ||
                career.credits != credits || career.careerXp != xp || career.races != 0 ||
                career.disciplineXp[(int)Discipline.Ground] != xp || career.disciplineXp.Sum() != xp ||
                career.SeasonTitles(kind) != (season.WonTitle ? 1 : 0) ||
                !File.Exists(Path.Combine(TrialVerification.Folder, GroundSeasonEvent.SaveFile)))
                return FailGround("The Ground season save or career payout was incorrect.");

            Debug.Log($"GROUND ROUND {season.round}: P{result.Place + 1}, {result.Player.time:F2}s.");
            return true;
        }

        internal static bool FailGround(string message)
        {
            Debug.LogError("GROUND CHAMPIONSHIP SMOKE FAILED: " + message);
            Application.Quit(1);
            return false;
        }

        private static bool VerifySeasonPoints(TitanSeason season)
        {
            int[] points = { 10, 7, 5, 3 };
            var standings = TitanResult.Standings(season.results, rivalIds: season.Lineup);
            foreach (var standing in standings)
            {
                int expected = season.results.Take(season.round).Sum(round =>
                {
                    int place = Array.FindIndex(round.order, pilot => pilot.id == standing.Pilot && pilot.finished);
                    return place >= 0 ? points[place] : 0;
                });
                if (standing.Points != expected)
                    return false;
            }
            return true;
        }

        internal static void Begin()
        {
            var store = new TitanSeasonStore();
            if (TrialVerification.Has("-titan-cup-smoke"))
            {
                TitanCup cup = TitanEvent.Cup;
                if (!cup.Started)
                {
                    cup.Build = new TitanBuild(true, true);
                    cup.Routes[0] = 2;
                    cup.Routes[1] = 4;
                    cup.Routes[2] = 5;
                    cup.Start(new System.Random(7));
                }
                new TitanEvent(TitanMode.Cup, cup.Routes[cup.Round], cup.Build, round: cup.Round).Launch(ArcadeDifficulty.Easy);
                return;
            }

            TitanSeason season = store.Read();
            if (season.round == 0)
            {
                if (!VerifySettlementRecovery())
                {
                    Fail("A stock entry did not recover from a DNF or settlement was duplicated.");
                    return;
                }
                if (!VerifyLegacySchedule())
                {
                    Fail("A legacy championship save did not migrate correctly.");
                    return;
                }
                if (!VerifyScheduleDraw())
                {
                    Fail("A championship schedule did not match its course rules.");
                    return;
                }
            }

            if (!season.committed)
            {
                store.Change(save =>
                {
                    if (!save.HasSchedule)
                        save.schedule = TrialVerification.Has("-mixed-schedule-smoke") ?
                            ChampionshipSchedule.Draw(ChampionshipKind.Titan, new System.Random(11)) :
                            ChampionshipSchedule.Legacy(ChampionshipKind.Titan);
                    int route = save.schedule[save.round];
                    if (!save.HasLineup)
                        save.rivalIds = ArcadeRace.DrawRivals(new System.Random(2));
                    save.route = route;
                    save.branch = TrialVerification.Has("-titan-alt-lines") && TitanRoutes.All[route].BranchGates != null;
                    save.committed = true;
                    return true;
                });
                season = store.Read();
            }
            bool final = season.round == 4;
            new TitanEvent(season).Launch(final ? ArcadeDifficulty.Hard : ArcadeDifficulty.Normal);
        }

        internal static void RaceFinished(TitanEvent entry, ArcadeRace race, bool settled)
        {
            TitanResult result = TitanResult.FromRace(entry.Route, race);
            bool repeated = settled && entry.Settle(result);
            if (!settled || !result.Player.finished || repeated)
            {
                Fail($"{TitanRoutes.All[entry.Route].Name}, settled={settled}, gate " +
                    $"{race.Player.Timing.Next}/{race.Player.Timing.Gates.Length}, duplicates={repeated}.");
                return;
            }

            Debug.Log($"TITAN {entry.Mode} {entry.Round + 1}: {TitanRoutes.All[entry.Route].Name}, " +
                $"P{result.Place + 1}, {result.Player.time:F2}s.");
            bool finished;
            if (entry.Mode == TitanMode.Championship)
            {
                TitanSeason season = new TitanSeasonStore().Read();
                if (season.round != entry.Round + 1 || season.committed || (season.Closed && season.round != 5) ||
                    (entry.Round == 4 && result.order.Length != 3))
                {
                    Fail("The completed round did not restore or the entry failed to reach the final.");
                    return;
                }
                Debug.Log($"TITAN SEASON GRID {season.round}: {string.Join(", ", Array.ConvertAll(entry.RivalIds, id => ArcadeRace.Names[id]))}");
                finished = season.Closed;
            }
            else
            {
                TitanCup cup = TitanEvent.Cup;
                Debug.Log($"TITAN CUP GRID {cup.Round}: {string.Join(", ", Array.ConvertAll(cup.RivalIds, id => ArcadeRace.Names[id]))}");
                finished = cup.Round == cup.Results.Length;
                if (finished && !VerifyCupStandings(cup))
                {
                    Fail("Cup points did not match the selected roster and race results.");
                    return;
                }
            }

            if (finished)
            {
                Debug.Log($"TITAN {entry.Mode.ToString().ToUpperInvariant()} SMOKE PASS");
                Application.Quit(0);
            }
            else
            {
                Time.timeScale = 1f;
                TrialInput.OpenMenu();
            }
        }

        internal static bool VerifyCupStandings(TitanCup cup)
        {
            var standings = TitanResult.Standings(cup.Results, rivalIds: cup.RivalIds);
            int[] points = { 10, 7, 5, 3 };
            if (standings.Length != points.Length)
                return false;

            foreach (var entry in standings)
            {
                if (entry.Pilot != 0 && Array.IndexOf(cup.RivalIds, entry.Pilot) < 0)
                    return false;
                int expected = 0;
                foreach (TitanResult round in cup.Results)
                {
                    int place = Array.FindIndex(round.order, pilot => pilot.id == entry.Pilot);
                    if (place < 0)
                        return false;
                    if (round.order[place].finished)
                        expected += points[place];
                }
                if (entry.Points != expected)
                    return false;
            }
            return true;
        }

        private static bool VerifySettlementRecovery()
        {
            string folder = Path.Combine(TrialVerification.Folder, "settlement-fixture");
            var store = new TitanSeasonStore(folder);
            if (store.Read().HasLineup)
                return false;
            store.Change(save =>
            {
                save.schedule = ChampionshipSchedule.Legacy(ChampionshipKind.Titan);
                save.credits = 0;
                save.wear = 55;
                save.route = 1;
                save.committed = true;
                return true;
            });
            TitanSeason committed = store.Read();
            int[] lineup = committed.Lineup;
            if (!committed.HasLineup || lineup.Length != ArcadeRace.DefaultRivals.Length ||
                lineup.Distinct().Count() != lineup.Length || lineup.Any(id => id <= 0 || id >= ArcadeRace.Names.Length))
                return false;

            var lost = new TitanResult
            {
                route = 1,
                order = lineup.Select(id => new TitanResult.Pilot { id = id, finished = true })
                    .Append(new TitanResult.Pilot { id = 0, finished = false }).ToArray()
            };
            var entry = new TitanEvent(committed);
            int outsider = Enumerable.Range(1, ArcadeRace.Names.Length - 1).First(id => !lineup.Contains(id));
            lost.order[0].id = outsider;
            if (entry.Settle(lost, store))
                return false;
            lost.order[0].id = lineup[0];
            if (!entry.Settle(lost, store) || entry.Settle(lost, store))
                return false;
            TitanSeason restored = store.Read();
            if (restored.round != 1 || restored.credits != 110 || restored.reputation != 1 || restored.committed)
                return false;

            // A damaged primary falls back to the pre-settlement committed entry, with the matching balance.
            string path = Path.Combine(folder, "titan-championship.json");
            File.WriteAllText(path, "invalid save");
            restored = store.Read();
            if (!restored.committed || restored.round != 0 || restored.credits != 0 ||
                !restored.Lineup.SequenceEqual(lineup) || !entry.Settle(lost, store))
                return false;
            if (!store.Change(save =>
            {
                save.credits -= TitanSeason.ServicePrice;
                save.wear = 0;
                return save.credits >= 0;
            }))
                return false;
            restored = store.Read();
            if (restored.credits != 20 || restored.wear != 0 || restored.Place() != 3)
                return false;

            for (int round = 1; round < 4; round++)
            {
                int route = TitanRoutes.ChampionshipRoute(round);
                if (!store.Change(save =>
                {
                    save.route = route;
                    save.committed = true;
                    return true;
                }))
                    return false;
                var won = new TitanResult
                {
                    route = route,
                    order = lineup.Prepend(0).Select(id => new TitanResult.Pilot { id = id, finished = true }).ToArray()
                };
                if (!new TitanEvent(store.Read()).Settle(won, store))
                    return false;
            }
            restored = store.Read();
            if (restored.round != 4 || restored.Closed || restored.wing || restored.controllerOwned ||
                restored.credits <= 20 || restored.results[3].sponsorPurse != 85 ||
                !restored.Lineup.SequenceEqual(lineup) || !restored.QualifiedRivals().SequenceEqual(lineup.Take(2)))
                return false;

            if (!store.Change(save =>
            {
                save.route = TitanRoutes.ChampionshipRoute(save.round);
                save.committed = true;
                return true;
            }))
                return false;

            var final = new TitanEvent(store.Read());
            var finalResult = new TitanResult
            {
                route = final.Route,
                order = final.RivalIds.Prepend(0).Select(id => new TitanResult.Pilot { id = id, finished = true }).ToArray()
            };
            if (!final.Settle(finalResult, store) || !store.Read().Closed)
                return false;
            if (!store.Change(save =>
            {
                save.StartNext();
                return true;
            }))
                return false;
            restored = store.Read();
            return restored.id == 2 && restored.round == 0 && restored.HasLineup && restored.HasSchedule &&
                restored.schedule.Count(route => TitanRoutes.All[route].Laps > 1) == 2;
        }

        private static bool VerifyScheduleDraw()
        {
            const int seed = 25;
            foreach (ChampionshipKind kind in Enum.GetValues(typeof(ChampionshipKind)))
            foreach (int length in new[] { SeasonLengths.Short, SeasonLengths.Sprint, SeasonLengths.Standard })
            {
                int[] rounds = ChampionshipSchedule.Draw(kind, new System.Random(seed), rounds: length);
                if (rounds.Length != length)
                    return false;

                for (int round = 0; round < rounds.Length; round++)
                {
                    if (!ChampionshipSchedule.IsRoute(kind, round, rounds[round]))
                        return false;
                }

                if (TitanSeason.UsesStockRules(kind))
                {
                    if (!rounds.SequenceEqual(ChampionshipSchedule.Draw(kind, seasonId: seed, rounds: length)))
                        return false;
                    continue;
                }

                foreach (bool orbital in new[] { false, true })
                {
                    int[] routes = rounds.Where((route, round) => ChampionshipSchedule.OrbitalLeg(kind, round) == orbital).ToArray();
                    int circuits = routes.Count(route => orbital ? OrbitalSeasonCourses.ForRoute(route).Laps > 1 : TitanRoutes.All[route].Laps > 1);
                    int available = orbital ? OrbitalSeasonCourses.All.Length + 1 : TitanRoutes.All.Length;
                    if (routes.Length > 0 && (routes.Distinct().Count() != Math.Min(routes.Length, available) ||
                        circuits == 0 || circuits == routes.Length))
                        return false;
                }
            }
            return true;
        }

        private static bool VerifyLegacySchedule()
        {
            string folder = Path.Combine(TrialVerification.Folder, "schedule-fixture");
            Directory.CreateDirectory(folder);
            var prior = new TitanSeason { version = 1, round = 1, credits = 410, wear = 17, reputation = 1,
                committed = true, route = 3 };
            prior.results[0] = new TitanResult
            {
                route = 1, basePurse = 110,
                order = new TitanResult.Pilot[] { new() { id = 1, finished = true }, new() { id = 2, finished = true },
                    new() { id = 3, finished = true }, new() { id = 0 } }
            };
            string path = Path.Combine(folder, "titan-championship.json");
            var store = new TitanSeasonStore(folder);
            for (int version = 1; version < TitanSeason.CurrentVersion; version++)
            {
                prior.version = version;
                prior.rivalIds = version >= 3 ? new[] { 1, 2, 3 } : null;
                prior.route = version == 1 ? 3 : 2;
                prior.schedule = version >= 4 ? ChampionshipSchedule.Legacy(ChampionshipKind.Titan) : null;
                File.WriteAllText(path, JsonUtility.ToJson(prior).Replace($"\"seasonLength\":{SeasonLengths.Short},", ""));
                TitanSeason updated = store.Read();
                if (updated.version != TitanSeason.CurrentVersion || !updated.HasLineup ||
                    !updated.Lineup.SequenceEqual(ArcadeRace.DefaultRivals) || !updated.committed ||
                    updated.seasonLength != SeasonLengths.Short || updated.round != 1 || updated.route != 2 || updated.credits != 410 ||
                    updated.wear != 17 || updated.results[0].basePurse != 110)
                    return false;
            }

            return true;
        }

        private static void Fail(string reason)
        {
            Debug.LogError($"TITAN SMOKE FAILED: {reason}");
            Application.Quit(1);
        }
    }
}
