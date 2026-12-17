using System;
using System.Linq;

namespace BurnWindow
{
    internal static class ChampionshipSchedule
    {
        private static readonly Random Random = new();

        internal static bool OrbitalLeg(ChampionshipKind kind, int round) =>
            kind == ChampionshipKind.Orbital || (kind == ChampionshipKind.Combined && CombinedCircuit.IsOrbital(round));

        internal static int RoundCount(ChampionshipKind kind) => kind switch
        {
            ChampionshipKind.Combined => CombinedCircuit.RoundCount,
            ChampionshipKind.Antigravity => HoverCourse.ChampionshipRounds,
            _ => TitanSeason.StandardRoundCount
        };

        internal static int[] Legacy(ChampionshipKind kind) => Enumerable.Range(0, RoundCount(kind)).Select(round => kind switch
        {
            ChampionshipKind.Combined => CombinedCircuit.Route(round),
            ChampionshipKind.Orbital => round,
            _ => TitanRoutes.ChampionshipRoute(round)
        }).ToArray();

        internal static int[] Draw(ChampionshipKind kind, Random random = null, int seasonId = 1)
        {
            if (kind == ChampionshipKind.Antigravity)
            {
                random ??= new Random(seasonId);
                return Enumerable.Range(0, RoundCount(kind)).Select(_ => random.Next(HoverCourse.Tracks.Length)).ToArray();
            }

            random ??= Random;
            if (kind != ChampionshipKind.Combined)
                return DrawDiscipline(kind == ChampionshipKind.Orbital, RoundCount(kind), 2, random);

            int[] titan = DrawDiscipline(false, 3, random.Next(1, 3), random);
            int[] orbital = DrawDiscipline(true, 3, random.Next(1, 3), random);
            var schedule = new int[CombinedCircuit.RoundCount];
            for (int i = 0; i < schedule.Length; i++)
                schedule[i] = OrbitalLeg(kind, i) ? orbital[i / 2] : titan[i / 2];
            return schedule;
        }

        internal static bool IsRoute(ChampionshipKind kind, int round, int route)
        {
            if (kind == ChampionshipKind.Antigravity)
                return route >= 0 && route < HoverCourse.Tracks.Length;
            return OrbitalLeg(kind, round) ? route >= -1 && route < OrbitalSeasonCourses.All.Length :
                route >= 0 && route < TitanRoutes.All.Length;
        }

        private static int[] DrawDiscipline(bool orbital, int count, int circuits, Random random)
        {
            int first = orbital ? -1 : 0;
            int circuitStart = orbital ? OrbitalSeasonCourses.TrackCount : TitanRoutes.TrackCount;
            int end = orbital ? OrbitalSeasonCourses.All.Length : TitanRoutes.All.Length;
            int[] tracks = Enumerable.Range(first, circuitStart - first).ToArray();
            int[] loops = Enumerable.Range(circuitStart, end - circuitStart).ToArray();
            Shuffle(tracks, random);
            Shuffle(loops, random);
            int[] schedule = tracks.Take(count - circuits).Concat(loops.Take(circuits)).ToArray();
            Shuffle(schedule, random);
            return schedule;
        }

        private static void Shuffle(int[] routes, Random random)
        {
            for (int i = routes.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (routes[i], routes[j]) = (routes[j], routes[i]);
            }
        }
    }
}
