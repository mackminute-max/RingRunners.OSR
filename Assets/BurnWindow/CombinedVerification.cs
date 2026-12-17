using System.IO;
using UnityEngine;

namespace BurnWindow
{
    internal static class CombinedVerification
    {
        private static int priorTitanWear;
        private static int priorOrbitalWear;
        private static int priorCredits;
        private static int priorRep;
        internal static bool Active => TrialVerification.Has("-combined-championship-smoke");

        internal static void Begin()
        {
            var store = new TitanSeasonStore(combined: true);
            TitanSeason season = store.Read();
            if (!season.committed)
            {
                if (!store.Change(entry =>
                {
                    if (entry.Closed)
                        return false;
                    if (!entry.HasSchedule)
                    {
                        entry.SelectLength(SeasonLengths.Sprint);
                        entry.schedule = ChampionshipSchedule.Legacy(ChampionshipKind.Combined);
                    }
                    if (!entry.HasLineup)
                        entry.rivalIds = ArcadeRace.DrawRivals(new System.Random(7));
                    entry.route = CombinedCircuit.Route(entry.round);
                    entry.committed = true;
                    return true;
                }))
                {
                    Fail("Could not commit the mixed round.");
                    return;
                }
                season = store.Read();
            }

            priorTitanWear = season.wear;
            priorOrbitalWear = season.orbitalWear;
            priorCredits = season.credits;
            priorRep = season.reputation;
            if (CombinedCircuit.IsOrbital(season.round))
                new OrbitalSeasonEvent(season, combined: true).Launch();
            else
                new TitanEvent(season, combined: true).Launch(ArcadeDifficulty.Normal);
        }

        internal static void RaceFinished(int round, ArcadeRace race, bool settled)
        {
            var store = new TitanSeasonStore(combined: true);
            TitanSeason season = store.Read();
            bool orbit = CombinedCircuit.IsOrbital(round);
            if (!settled || !race.Player.Timing.Finished || season.round != round + 1 || season.committed ||
                season.seasonLength != SeasonLengths.Sprint || (season.Closed && season.round != SeasonLengths.Sprint) ||
                (orbit ? priorTitanWear != season.wear : priorOrbitalWear != season.orbitalWear))
            {
                Fail($"Round {round + 1}: wrong settlement, wrong wear ledger or player did not finish.");
                return;
            }

            TitanResult result = season.results[round];
            if (season.credits != priorCredits + result.basePurse + result.sponsorPurse || season.reputation <= priorRep ||
                (round == 1 && (result.hullDamage <= 0 || season.orbitalWear <= priorOrbitalWear)) ||
                (round == season.FinalRound && result.order.Length != 3) ||
                store.Settle(season.id, round, result.route, false, result) ||
                File.Exists(Path.Combine(TrialVerification.Folder, "titan-championship.json")) ||
                File.Exists(Path.Combine(TrialVerification.Folder, "orbital-championship.json")))
            {
                Fail($"Round {round + 1}: shared budget, workshop, damage, finalist grid or payout check failed.");
                return;
            }

            Debug.Log($"COMBINED SEASON GRID {season.round}: {string.Join(", ", System.Array.ConvertAll(season.GridForRound(round), id => ArcadeRace.Names[id]))}");
            Debug.Log($"COMBINED ROUND {round + 1}: {(orbit ? "SATURN" : "TITAN")} P{result.Place + 1} " +
                $"credits {season.credits}, wear Titan {season.wear} / Saturn {season.orbitalWear}.");
            if (season.Closed)
            {
                Debug.Log("COMBINED SMOKE PASS: all six rounds, shared standings and payouts, separate wear and isolated saves.");
                Application.Quit(0);
                return;
            }
            Time.timeScale = 1f;
            TrialInput.OpenMenu();
        }

        internal static void BeginOrbitalCup()
        {
            TitanCup cup = OrbitalSeasonEvent.Cup;
            if (!cup.Started)
            {
                cup.OrbitalBuild = new OrbitalRaceBuild(true, true, 0);
                cup.Routes[0] = -1;
                cup.Routes[1] = 0;
                cup.Routes[2] = 1;
                cup.Start(new System.Random(17));
            }
            new OrbitalSeasonEvent(TitanMode.Cup, cup.Routes[cup.Round], cup.OrbitalBuild, cup.Round).Launch(ArcadeDifficulty.Easy);
        }

        internal static void OrbitalCupFinished(bool settled, ArcadeRace race)
        {
            if (!settled || !race.Player.Timing.Finished)
            {
                Fail("Orbital cup race did not finish or settle.");
                return;
            }
            TitanCup cup = OrbitalSeasonEvent.Cup;
            Debug.Log($"ORBITAL CUP GRID {cup.Round}: {string.Join(", ", System.Array.ConvertAll(cup.RivalIds, id => ArcadeRace.Names[id]))}");
            if (cup.Round == cup.Results.Length)
            {
                if (!TitanVerification.VerifyCupStandings(cup))
                {
                    Fail("Cup points did not match the selected roster and race results.");
                    return;
                }
                Debug.Log("ORBITAL CUP SMOKE PASS: three races and shared cup standings.");
                Application.Quit(0);
                return;
            }
            Time.timeScale = 1f;
            TrialInput.OpenMenu();
        }

        private static void Fail(string message)
        {
            Debug.LogError("COMBINED SMOKE FAILED: " + message);
            Application.Quit(1);
        }
    }
}
