using System;
using System.Collections.Generic;
using System.Linq;

namespace BurnWindow
{
    internal static class SeasonLengths
    {
        internal const int Short = 5;
        internal const int Sprint = 6;
        internal const int Standard = 10;
        private static readonly (int Rounds, string Label)[] Options =
        {
            (Short, "Short"), (Sprint, "Sprint"), (Standard, "Standard")
        };

        internal static bool IsSupported(int rounds) => Array.Exists(Options, option => option.Rounds == rounds);
        internal static string Label(int rounds) => Array.Find(Options, option => option.Rounds == rounds).Label;

        internal static int Next(int rounds)
        {
            int index = Array.FindIndex(Options, option => option.Rounds == rounds);
            return Options[(index + 1) % Options.Length].Rounds;
        }
    }

    internal static class ChampionshipSchedule
    {
        private static readonly Random Random = new();

        internal static bool OrbitalLeg(ChampionshipKind kind, int round) =>
            kind == ChampionshipKind.Orbital || (kind == ChampionshipKind.Combined && CombinedCircuit.IsOrbital(round));

        internal static int[] Legacy(ChampionshipKind kind) =>
            Enumerable.Range(0, kind == ChampionshipKind.Combined ? SeasonLengths.Sprint : SeasonLengths.Short).Select(round => kind switch
        {
            ChampionshipKind.Combined => CombinedCircuit.Route(round),
            ChampionshipKind.Orbital => round,
            _ => TitanRoutes.ChampionshipRoute(round)
        }).ToArray();

        internal static int[] Draw(ChampionshipKind kind, Random random = null, int seasonId = 1,
            int rounds = SeasonLengths.Short)
        {
            if (kind is ChampionshipKind.Antigravity or ChampionshipKind.Ground)
            {
                random ??= new Random(seasonId);
                int courses = kind == ChampionshipKind.Antigravity ? HoverCourse.Tracks.Length : GroundSeasonEvent.Courses.Length;
                return Enumerable.Range(0, rounds).Select(_ => random.Next(courses)).ToArray();
            }

            random ??= Random;
            if (kind != ChampionshipKind.Combined)
                return DrawDiscipline(kind == ChampionshipKind.Orbital, rounds, 2, random);

            int orbitalCount = rounds / 2;
            int[] titan = DrawDiscipline(false, rounds - orbitalCount, random.Next(1, 3), random);
            int[] orbital = DrawDiscipline(true, orbitalCount, Math.Min(orbitalCount - 1, random.Next(1, 3)), random);
            var schedule = new int[rounds];
            for (int i = 0; i < schedule.Length; i++)
                schedule[i] = OrbitalLeg(kind, i) ? orbital[i / 2] : titan[i / 2];
            return schedule;
        }

        internal static bool IsRoute(ChampionshipKind kind, int round, int route)
        {
            if (kind == ChampionshipKind.Antigravity)
                return route >= 0 && route < HoverCourse.Tracks.Length;
            if (kind == ChampionshipKind.Ground)
                return route >= 0 && route < GroundSeasonEvent.Courses.Length;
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
            int circuitCount = Math.Min(loops.Length, Math.Max(circuits, count - tracks.Length));
            int[] schedule = TakeCourses(tracks, count - circuitCount).Concat(TakeCourses(loops, circuitCount)).ToArray();
            Shuffle(schedule, random);
            return schedule;
        }

        private static IEnumerable<int> TakeCourses(int[] courses, int count)
        {
            for (int i = 0; i < count; i++)
                yield return courses[i % courses.Length];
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
