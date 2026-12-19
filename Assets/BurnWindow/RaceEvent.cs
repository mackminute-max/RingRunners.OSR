using System.Collections.Generic;

namespace BurnWindow
{
    /// <summary>The four racing disciplines (vision terms). Menu labels: Atmospheric, Orbital, Anti-Grav, Ground.</summary>
    internal enum Discipline { Atmospheric, Orbital, AntiGrav, Ground }

    /// <summary>Performance class, E (slowest) to S (fastest). Kept separate from prestige tier and race format.</summary>
    internal enum PerformanceClass { E, D, C, B, A, S }

    /// <summary>Prestige tier T0 (club) to T4 (top-level), independent of performance class.</summary>
    internal enum PrestigeTier { T0, T1, T2, T3, T4 }

    internal enum EventFormat { TimeTrial, Sprint, Circuit }

    /// <summary>
    /// One race event described as data: what is raced, where, and how. The catalog below wraps every
    /// course the game already has; it changes no handling and no course. Menus, career and seasons read this.
    /// Class, tier and venue values are first placeholders to be tuned by design.
    /// </summary>
    internal sealed class RaceEvent
    {
        internal readonly string Id;
        internal readonly string Name;
        internal readonly Discipline Discipline;
        internal readonly string Venue;
        internal readonly EventFormat Format;
        internal readonly int Laps;
        internal readonly PerformanceClass Class;
        internal readonly PrestigeTier Tier;
        /// <summary>Index into the discipline's course list (TitanRoutes.All, OrbitalSeasonCourses.All, hover track, or 0).</summary>
        internal readonly int CourseIndex;
        /// <summary>True when AI rivals can race it today.</summary>
        internal readonly bool HasRivals;
        internal readonly int CreditsReward;
        internal readonly int XpReward;
        internal int RequiredLevel => Tier switch
        {
            PrestigeTier.T1 => 3,
            PrestigeTier.T2 => 5,
            PrestigeTier.T3 => 8,
            PrestigeTier.T4 => 12,
            _ => 1
        };

        internal bool IsUnlocked(CareerProfile profile) => profile.CareerLevel >= RequiredLevel;

        internal RaceEvent(string id, string name, Discipline discipline, string venue, EventFormat format, int laps,
            PerformanceClass performanceClass, PrestigeTier tier, int courseIndex, bool hasRivals)
        {
            Id = id;
            Name = name;
            Discipline = discipline;
            Venue = venue;
            Format = format;
            Laps = laps;
            Class = performanceClass;
            Tier = tier;
            CourseIndex = courseIndex;
            HasRivals = hasRivals;
            // Simple placeholder economy: tier and lap count scale the reward.
            CreditsReward = 100 + 100 * (int)tier + 25 * (laps - 1);
            XpReward = 50 + 25 * (int)tier + 10 * (laps - 1);
        }

        private static List<RaceEvent> catalog;

        /// <summary>Every event, built once on first use from the existing course lists.</summary>
        internal static IReadOnlyList<RaceEvent> Catalog => catalog ??= Build();

        internal static IEnumerable<RaceEvent> For(Discipline discipline)
        {
            foreach (RaceEvent race in Catalog)
                if (race.Discipline == discipline)
                    yield return race;
        }

        internal static RaceEvent Find(string id)
        {
            foreach (RaceEvent race in Catalog)
                if (race.Id == id)
                    return race;
            return null;
        }

        internal static RaceEvent Find(Discipline discipline, int courseIndex)
        {
            foreach (RaceEvent race in For(discipline))
                if (race.CourseIndex == courseIndex)
                    return race;
            return null;
        }

        private static List<RaceEvent> Build()
        {
            var list = new List<RaceEvent>();
            for (int i = 0; i < TitanRoutes.All.Length; i++)
            {
                TitanRoute route = TitanRoutes.All[i];
                bool circuit = i >= TitanRoutes.TrackCount;
                list.Add(new RaceEvent($"atmo-{i}", route.Name, Discipline.Atmospheric, circuit ? "Kraken Harbour" : "Shangri-La",
                    circuit ? EventFormat.Circuit : EventFormat.Sprint, route.Laps, PerformanceClass.C,
                    circuit ? PrestigeTier.T1 : PrestigeTier.T0, i, true));
            }

            OrbitalCourse standalone = OrbitalSeasonCourses.Standalone;
            list.Add(new RaceEvent("orbital-sprint", standalone.Name, Discipline.Orbital, "Cassini Station", EventFormat.Sprint,
                standalone.Laps, PerformanceClass.C, PrestigeTier.T0, -1, true));
            for (int i = 0; i < OrbitalSeasonCourses.All.Length; i++)
            {
                OrbitalCourse course = OrbitalSeasonCourses.All[i];
                bool circuit = i >= OrbitalSeasonCourses.TrackCount;
                list.Add(new RaceEvent($"orbital-{i}", course.Name, Discipline.Orbital, "Ringward Complex",
                    circuit ? EventFormat.Circuit : EventFormat.Sprint, course.Laps, PerformanceClass.C,
                    circuit ? PrestigeTier.T1 : PrestigeTier.T0, i, true));
            }

            list.Add(new RaceEvent("antigrav-breakwater", HoverCourse.BreakwaterName, Discipline.AntiGrav, "Kraken Harbour",
                EventFormat.Circuit, HoverCourse.Laps, PerformanceClass.C, PrestigeTier.T0, 0, true));
            list.Add(new RaceEvent("antigrav-kestrel", HoverCourse.KestrelName, Discipline.AntiGrav, "Kraken Harbour",
                EventFormat.Circuit, HoverCourse.Laps, PerformanceClass.C, PrestigeTier.T1, 1, true));
            list.Add(new RaceEvent("antigrav-switchyard", HoverCourse.SwitchyardName, Discipline.AntiGrav, "Kraken Harbour",
                EventFormat.Sprint, 1, PerformanceClass.C, PrestigeTier.T1, 2, true));

            list.Add(new RaceEvent("ground-ringward-dome", "Ringward Dome", Discipline.Ground, "Huygens City",
                EventFormat.Circuit, 3, PerformanceClass.D, PrestigeTier.T0, 0, true));
            return list;
        }
    }
}
