using System.IO;
using UnityEngine;

namespace BurnWindow
{
    internal static class OrbitalVerification
    {
        internal static void Begin()
        {
            var store = new TitanSeasonStore(orbital: true);
            TitanSeason season = store.Read();
            if (!season.committed)
            {
                bool saved = store.Change(entry =>
                {
                    if (entry.Closed)
                        return false;
                    if (entry.round == 1)
                    {
                        if (entry.wear == 0 || entry.credits < TitanSeason.ServicePrice)
                            return false;
                        entry.credits -= TitanSeason.ServicePrice;
                        entry.wear = 0;
                    }
                    if (entry.round == 2 && entry.WingLicensed && entry.ControllerLicensed && entry.credits >= TitanSeason.ControllerPrice)
                    {
                        entry.wing = entry.controllerOwned = entry.controllerFitted = true;
                        entry.credits -= TitanSeason.ControllerPrice;
                    }
                    if (!entry.HasSchedule)
                        entry.schedule = ChampionshipSchedule.Legacy(ChampionshipKind.Orbital);
                    if (!entry.HasLineup)
                        entry.rivalIds = ArcadeRace.DrawRivals(new System.Random(17));
                    entry.route = entry.round;
                    entry.committed = true;
                    return true;
                });
                if (!saved)
                {
                    Fail("Could not commit the next round or service the damaged chassis.");
                    return;
                }
                season = store.Read();
            }

            new OrbitalSeasonEvent(season).Launch();
        }

        internal static void RaceFinished(OrbitalSeasonEvent entry, ArcadeRace race, bool saved)
        {
            var store = new TitanSeasonStore(orbital: true);
            TitanSeason season = store.Read();
            string track = OrbitalSeasonCourses.ForRoute(entry.Route).Name;
            foreach (ArcadeRace.Entry pilot in race.Standings)
                Debug.Log($"ORBITAL {track}: {ArcadeRace.Names[pilot.Index]} gate {pilot.Timing.Next}/{pilot.Timing.Gates.Length} in {pilot.Timing.Elapsed:F2}s, contacts {pilot.Timing.Collisions}");
            int classified = 0;
            foreach (ArcadeRace.Entry pilot in race.Standings)
                classified += pilot.Timing.Finished ? 1 : 0;
            if (!saved || classified != race.Standings.Length || season.round != entry.Round + 1 || season.committed ||
                (season.Closed && season.round != 5) || File.Exists(Path.Combine(TrialVerification.Folder, "titan-championship.json")))
            {
                Fail($"{track} failed to finish, settle, or keep its own standings.");
                return;
            }

            TitanResult result = season.results[entry.Round];
            if (entry.Settle(result) || (entry.Round == 0 && (result.hullDamage <= 0 || season.wear <= 7 || result.Player.collisions <= 0)) ||
                (entry.Round == 4 && result.order.Length != 3))
            {
                Fail($"{track} did not preserve damage, reject a duplicate payout, or use the correct starting grid.");
                return;
            }
            Debug.Log($"ORBITAL SEASON GRID {season.round}: {string.Join(", ", System.Array.ConvertAll(entry.RivalIds, id => ArcadeRace.Names[id]))}");
            Debug.Log($"ORBITAL CHAMPIONSHIP {entry.Round + 1}: {track}, P{result.Place + 1}, " +
                $"{result.Player.time:F2}s, wear {season.wear}%, impact damage {result.hullDamage}%");
            if (season.Closed)
            {
                if (!season.wing || !season.controllerFitted || season.reputation < 4)
                {
                    Fail("Orbital workshop upgrades were not earned and carried forward.");
                    return;
                }
                Debug.Log("ORBITAL CHAMPIONSHIP SMOKE PASS: all events, debris damage, garage repair, workshop and settlement verified.");
                Application.Quit(0);
                return;
            }

            Time.timeScale = 1f;
            TrialInput.OpenMenu();
        }

        private static void Fail(string text)
        {
            Debug.LogError($"ORBITAL SMOKE FAILED: {text}");
            Application.Quit(1);
        }
    }
}
