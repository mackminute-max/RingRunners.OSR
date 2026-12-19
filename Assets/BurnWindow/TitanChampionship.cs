using System;
using System.IO;
using UnityEngine;

namespace BurnWindow
{
    [Serializable]
    internal sealed class TitanResult
    {
        [Serializable]
        internal sealed class Pilot
        {
            public int id;
            public bool finished;
            public float time;
            public int collisions;
            public int missedGates;
            public float[] sectors;
            public float[] laps;
        }

        public Pilot[] order;
        public int route;
        public int basePurse;
        public int sponsorPurse;
        public int hullDamage;

        internal bool MatchesField(int[] rivals)
        {
            if (order?.Length != rivals.Length + 1 || !Array.Exists(order, pilot => pilot?.id == 0))
                return false;

            foreach (int rival in rivals)
            {
                if (!Array.Exists(order, pilot => pilot?.id == rival))
                    return false;
            }

            return true;
        }

        internal int Place => Array.FindIndex(order, pilot => pilot.id == 0);
        internal Pilot Player => order[Place];

        internal static TitanResult FromRace(int route, ArcadeRace race)
        {
            var result = new TitanResult { route = route, order = new Pilot[race.Standings.Length] };
            for (int i = 0; i < result.order.Length; i++)
            {
                ArcadeRace.Entry entry = race.Standings[i];
                TimedGates timing = entry.Timing;
                var sectors = new float[timing.CompletedSectors];
                for (int s = 0; s < sectors.Length; s++)
                    sectors[s] = timing.SectorTime(s);
                var laps = new float[timing.CompletedLaps];
                for (int lap = 0; lap < laps.Length; lap++)
                    laps[lap] = timing.LapTime(lap);
                result.order[i] = new Pilot
                {
                    id = entry.Index,
                    finished = timing.Finished,
                    time = timing.AdjustedTime,
                    collisions = timing.Collisions,
                    missedGates = timing.MissedGates,
                    sectors = sectors,
                    laps = laps
                };
            }
            return result;
        }

        internal static (int Pilot, int Points)[] Standings(TitanResult[] results, int count = -1, int[] rivalIds = null)
        {
            rivalIds ??= ArcadeRace.DefaultRivals;
            int[] score = new int[ArcadeRace.Names.Length];
            int[] wins = new int[score.Length];
            int[] latest = new int[score.Length];
            int[] places = { 10, 7, 5, 3 };
            var standings = new (int Pilot, int Points)[rivalIds.Length + 1];
            for (int round = 0; round < results.Length && (count < 0 || round < count); round++)
            {
                TitanResult result = results[round];
                if (result?.order == null)
                    break;
                Array.Fill(latest, result.order.Length);
                for (int place = 0; place < result.order.Length; place++)
                {
                    Pilot pilot = result.order[place];
                    if (pilot.finished)
                    {
                        score[pilot.id] += places[place];
                        wins[pilot.id] += place == 0 ? 1 : 0;
                    }
                    latest[pilot.id] = place;
                }
            }
            standings[0] = (0, score[0]);
            for (int i = 0; i < rivalIds.Length; i++)
                standings[i + 1] = (rivalIds[i], score[rivalIds[i]]);
            Array.Sort(standings, (a, b) =>
            {
                int order = b.Points.CompareTo(a.Points);
                if (order == 0) order = wins[b.Pilot].CompareTo(wins[a.Pilot]);
                if (order == 0) order = latest[a.Pilot].CompareTo(latest[b.Pilot]);
                return order == 0 ? a.Pilot.CompareTo(b.Pilot) : order;
            });
            return standings;
        }
    }

    internal enum ChampionshipKind { Titan, Orbital, Combined, Antigravity, Ground }

    internal static class SeasonRewards
    {
        private static readonly (int Credits, int Xp)[] PlacePayouts =
        {
            (600, 300), (400, 200), (250, 120), (120, 60)
        };

        private static readonly (int Credits, int Xp) TitleBonus = (200, 100);

        internal static (int Credits, int Xp) ForPlace(int place, bool title)
        {
            var payout = PlacePayouts[Mathf.Min(place, PlacePayouts.Length - 1)];
            return title ? (payout.Credits + TitleBonus.Credits, payout.Xp + TitleBonus.Xp) : payout;
        }
    }

    internal static class CombinedCircuit
    {
        private static readonly int[] RouteIds = { 1, 0, 3, 1, 5, 4 };
        internal static int Route(int round) => RouteIds[round];
        internal static bool IsOrbital(int round) => (round & 1) == 1;
    }

    [Serializable]
    internal sealed class TitanSeason
    {
        internal const int CurrentVersion = 5;
        [NonSerialized] internal ChampionshipKind Kind;
        public int version = CurrentVersion;
        public int[] rivalIds;
        public int[] schedule;
        public int id = 1;
        public int round;
        public int seasonLength = SeasonLengths.Short;
        public int credits = 300;
        public int wear;
        public int orbitalWear;
        public bool orbitalTug;
        public bool verniersOwned;
        public bool verniersFitted;
        public int sponsor;
        public int route = -1;
        public bool committed;
        public bool branch;
        public bool wing;
        public bool controllerOwned;
        public bool controllerFitted;
        public int reputation;
        public int titles;
        public int payoutCredits;
        public int payoutXp;
        public int acceptedOfferId;
        public bool offerSkipped;
        public int freeServices;
        public TitanResult[] results = new TitanResult[SeasonLengths.Short];

        internal bool HasSchedule => schedule?.Length > 0;
        internal bool HasLineup => rivalIds?.Length > 0;
        internal int[] Lineup => HasLineup ? rivalIds : ArcadeRace.DefaultRivals;
        internal static bool UsesStockRules(ChampionshipKind kind) => kind is ChampionshipKind.Antigravity or ChampionshipKind.Ground;
        internal bool HasQualifyingCut => !UsesStockRules(Kind);
        internal int[] GridForRound(int roundIndex) => HasQualifyingCut && roundIndex == FinalRound ? QualifiedRivals() : Lineup;

        internal int FinalRound => results.Length - 1;
        internal bool IsFinal => round == FinalRound;
        internal bool Closed => round == results.Length || (HasQualifyingCut && IsFinal && Place(FinalRound) == 3);
        internal bool WonTitle => round == results.Length && Place() == 0;
        internal bool CanSelectLength => round == 0 && !committed;

        internal bool SelectLength(int length)
        {
            if (!CanSelectLength || length == seasonLength || !SeasonLengths.IsSupported(length))
                return false;
            seasonLength = length;
            results = new TitanResult[length];
            schedule = null;
            return true;
        }

        internal int Wear(bool mixedOrbital) => mixedOrbital ? orbitalWear : wear;

        internal void Service(bool mixedOrbital, int condition)
        {
            if (mixedOrbital)
                orbitalWear = condition;
            else
                wear = condition;
        }
        internal TitanBuild Build => new(wing, controllerFitted, wear);
        internal bool WingLicensed => reputation >= 4;
        internal bool ControllerLicensed => reputation >= 2;
        internal const int ServicePrice = 90;
        internal const int ControllerPrice = 240;
        internal int FullServicePrice => freeServices > 0 ? 0 : ServicePrice;

        internal bool FullService(bool mixedOrbital)
        {
            if (committed || Closed || credits < FullServicePrice || Wear(mixedOrbital) == 0)
                return false;
            credits -= FullServicePrice;
            if (freeServices > 0)
                freeServices--;
            Service(mixedOrbital, 0);
            return true;
        }

        internal SeasonOffers.Offer AcceptedOffer => SeasonOffers.Find(acceptedOfferId);
        internal SeasonOffers.Offer[] RoundOffers => SeasonOffers.Draw(id, round, Kind);

        internal bool ChooseOffer(int offerId)
        {
            if (committed || Closed || acceptedOfferId != SeasonOffers.NoOffer || offerSkipped)
                return false;
            if (offerId != SeasonOffers.NoOffer && !Array.Exists(RoundOffers, offer => offer.Id == offerId))
                return false;
            acceptedOfferId = offerId;
            offerSkipped = offerId == SeasonOffers.NoOffer;
            return true;
        }

        internal int[] QualifiedRivals()
        {
            var leaderboard = TitanResult.Standings(results, FinalRound, Lineup);
            var rivals = new int[2];
            int next = 0;
            for (int i = 0; i < 3; i++)
            {
                if (leaderboard[i].Pilot != 0 && next < rivals.Length)
                    rivals[next++] = leaderboard[i].Pilot;
            }
            return rivals;
        }

        internal int Place(int count = -1) =>
            Array.FindIndex(TitanResult.Standings(results, count, Lineup), entry => entry.Pilot == 0);

        internal void Settle(TitanResult result, bool mixedOrbital = false)
        {
            TitanResult.Pilot player = result.Player;
            result.basePurse = player.finished ? 220 - result.Place * 30 : 110;
            bool target = sponsor == 0 ? player.collisions == 0 && player.missedGates == 0 : result.Place < 3;
            result.sponsorPurse = player.finished && target ? (sponsor == 0 ? 85 : 110) : 0;
            credits += result.basePurse + result.sponsorPurse;
            if (!UsesStockRules(Kind))
                Service(mixedOrbital, Mathf.Min(55, Wear(mixedOrbital) + 7 + Mathf.Max(player.collisions * 4, result.hullDamage) + (player.finished ? 0 : 10)));
            reputation += player.finished ? 2 : 1;
            SeasonOffers.Offer offer = AcceptedOffer;
            if (offer != null)
            {
                if (player.finished)
                {
                    if (player.collisions == 0)
                        credits += offer.CleanFinishCredits;
                    reputation += offer.FinishReputation;
                }
                freeServices += offer.FreeServices;
            }
            acceptedOfferId = SeasonOffers.NoOffer;
            offerSkipped = false;
            results[round++] = result;
            if (Closed)
            {
                int place = Place(round);
                bool title = round == results.Length && place == 0;
                (payoutCredits, payoutXp) = SeasonRewards.ForPlace(place, title);
                if (title)
                {
                    titles++;
                    reputation += 3;
                }
            }
            committed = branch = false;
            route = -1;
        }

        internal void StartNext()
        {
            id++;
            round = wear = orbitalWear = sponsor = 0;
            payoutCredits = payoutXp = 0;
            acceptedOfferId = SeasonOffers.NoOffer;
            offerSkipped = false;
            route = -1;
            credits = 300;
            committed = branch = wing = controllerOwned = controllerFitted = false;
            orbitalTug = verniersOwned = verniersFitted = false;
            seasonLength = SeasonLengths.Short;
            results = new TitanResult[seasonLength];
            rivalIds = DrawLineup();
            schedule = null;
        }

        internal int[] DrawLineup() => UsesStockRules(Kind) ?
            (int[])ArcadeRace.DefaultRivals.Clone() : ArcadeRace.DrawRivals();
    }

    internal sealed class TitanSeasonStore
    {
        private readonly string path;
        private readonly string careerPath;
        private readonly ChampionshipKind kind;

        internal TitanSeasonStore(string folder = null, bool orbital = false, bool combined = false) :
            this(combined ? ChampionshipKind.Combined : orbital ? ChampionshipKind.Orbital : ChampionshipKind.Titan, folder)
        {
        }

        internal TitanSeasonStore(ChampionshipKind kind, string folder = null)
        {
            this.kind = kind;
            careerPath = Path.GetFullPath(folder == null ? GameProfile.CareerPath : Path.Combine(folder, CareerProfile.FileName));
            string file = kind switch
            {
                ChampionshipKind.Titan => "titan-championship.json",
                ChampionshipKind.Orbital => "orbital-championship.json",
                ChampionshipKind.Combined => "combined-championship.json",
                ChampionshipKind.Antigravity => HoverSeasonEvent.SaveFile,
                ChampionshipKind.Ground => GroundSeasonEvent.SaveFile,
                _ => throw new ArgumentOutOfRangeException(nameof(kind))
            };
            path = Path.Combine(Path.GetDirectoryName(careerPath), file);
        }

        internal TitanSeason Read()
        {
            TitanSeason current = ReadFile(path) ?? ReadFile(path + ".backup");
            if (current != null)
            {
                PaySeason(current);
                return current;
            }
            if (File.Exists(path) || File.Exists(path + ".backup"))
                throw new IOException("The championship save and its backup could not be read.");
            return new TitanSeason { Kind = kind };
        }

        internal bool PrepareSchedule() => Change(season =>
        {
            if (season.HasSchedule)
                return false;
            season.schedule = DrawSchedule(season);
            return true;
        });

        private int[] DrawSchedule(TitanSeason season) =>
            ChampionshipSchedule.Draw(kind, seasonId: season.id, rounds: season.seasonLength);

        internal bool Change(Func<TitanSeason, bool> change)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using var lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            TitanSeason data = Read();
            int priorId = data.id;
            int priorLength = data.seasonLength;
            if (!change(data))
                return false;

            if (!data.HasSchedule && (data.committed || data.id != priorId || data.seasonLength != priorLength))
            {
                data.schedule = DrawSchedule(data);
                if (data.committed)
                {
                    data.route = data.schedule[data.round];
                    data.branch = false;
                }
            }

            if (data.committed && !data.HasLineup)
                data.rivalIds = data.DrawLineup();

            string pending = path + ".pending";
            using (var output = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] contents = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(data, true));
                output.Write(contents, 0, contents.Length);
                output.Flush(true);
            }
            if (File.Exists(path))
                File.Replace(pending, path, ReadFile(path) != null ? path + ".backup" : null);
            else
                File.Move(pending, path);
            PaySeason(data);
            return true;
        }

        internal bool Settle(int id, int round, int route, bool branch, TitanResult result)
        {
            return Change(season =>
            {
                if (season.id != id || season.round != round || season.Closed || !season.committed || season.route != route ||
                    season.branch != branch || result.route != route || !result.MatchesField(season.GridForRound(round)))
                    return false;
                season.Settle(result, kind == ChampionshipKind.Combined && CombinedCircuit.IsOrbital(round));
                return true;
            });
        }

        private void PaySeason(TitanSeason season)
        {
            // The closed season is saved first so a later read can retry a failed career write.
            if (season.payoutCredits > 0 && season.payoutXp > 0 && season.Closed)
                CareerProfile.RecordSeason(careerPath, kind, season);
        }

        private TitanSeason ReadFile(string file)
        {
            if (!File.Exists(file))
                return null;
            try
            {
                var season = JsonUtility.FromJson<TitanSeason>(File.ReadAllText(file));
                if (season == null || season.version is < 1 or > TitanSeason.CurrentVersion)
                    return null;
                if (season.version < 5)
                    season.seasonLength = kind == ChampionshipKind.Combined ? SeasonLengths.Sprint : SeasonLengths.Short;
                int rounds = season.seasonLength;
                if (!SeasonLengths.IsSupported(rounds) || season.id < 1 || season.round < 0 || season.round > rounds ||
                    season.results?.Length != rounds || season.credits < 0 || season.wear is < 0 or > 55 || season.orbitalWear is < 0 or > 55)
                    return null;
                season.Kind = kind;
                bool underway = season.round > 0 || season.committed;
                if (season.version < 4 && underway)
                {
                    if (TitanSeason.UsesStockRules(kind))
                        return null;
                    season.schedule = ChampionshipSchedule.Legacy(kind);
                }
                if (season.version < 3 && underway)
                    season.rivalIds = (int[])ArcadeRace.DefaultRivals.Clone();

                if (season.HasSchedule)
                {
                    if (season.schedule.Length != rounds)
                        return null;
                    for (int round = 0; round < rounds; round++)
                    {
                        if (!ChampionshipSchedule.IsRoute(kind, round, season.schedule[round]))
                            return null;
                    }
                }
                else if (underway)
                    return null;

                if (season.committed)
                {
                    if (season.round >= rounds)
                        return null;
                    int currentRoute = season.schedule[season.round];
                    if (season.version == 1)
                        season.route = currentRoute;
                    else if (season.route != currentRoute || (season.branch &&
                        (kind != ChampionshipKind.Titan || TitanRoutes.All[currentRoute].BranchGates == null)))
                        return null;
                }

                season.version = TitanSeason.CurrentVersion;
                if (season.HasLineup)
                {
                    if (season.rivalIds.Length != ArcadeRace.DefaultRivals.Length)
                        return null;
                    int mask = 0;
                    foreach (int rival in season.rivalIds)
                    {
                        if (rival <= 0 || rival >= ArcadeRace.Names.Length || (mask & (1 << rival)) != 0)
                            return null;
                        mask |= 1 << rival;
                    }
                }
                else if (season.round > 0 || season.committed)
                    return null;

                for (int round = 0; round < season.round; round++)
                {
                    if (season.results[round]?.MatchesField(season.GridForRound(round)) != true)
                        return null;
                }
                return season;
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }

    internal enum TitanMode { Championship, ModifiedTrial, Cup, OpenRace }

    internal sealed class HoverSeasonEvent
    {
        internal const string SaveFile = "antigrav-championship.json";
        internal static HoverSeasonEvent Pending;

        internal readonly int Season;
        internal readonly int Round;
        internal readonly int Route;
        internal readonly int[] RivalIds;

        internal HoverSeasonEvent(TitanSeason season)
        {
            Season = season.id;
            Round = season.round;
            Route = season.route;
            RivalIds = season.GridForRound(Round);
        }

        internal void Launch(ArcadeDifficulty difficulty)
        {
            Pending = this;
            RaceLaunch.Load(HoverCourse.Tracks[Route].Scene, RaceMode.Arcade, difficulty);
        }

        internal bool Settle(TitanResult result) =>
            new TitanSeasonStore(ChampionshipKind.Antigravity).Settle(Season, Round, Route, false, result);
    }

    internal sealed class GroundSeasonEvent
    {
        internal const string SaveFile = "ground-championship.json";
        internal static readonly (string Scene, int CourseIndex)[] Courses =
        {
            (TrialCourses.GroundRace, GroundCourse.RingwardDomeIndex)
        };
        internal static GroundSeasonEvent Pending;

        internal readonly int Season;
        internal readonly int Round;
        internal readonly int Route;
        internal readonly int[] RivalIds;

        internal GroundSeasonEvent(TitanSeason season)
        {
            Season = season.id;
            Round = season.round;
            Route = season.route;
            RivalIds = season.GridForRound(Round);
        }

        internal void Launch(ArcadeDifficulty difficulty)
        {
            Pending = this;
            RaceLaunch.Load(Courses[Route].Scene, RaceMode.Arcade, difficulty);
        }

        internal bool Settle(TitanResult result) =>
            new TitanSeasonStore(ChampionshipKind.Ground).Settle(Season, Round, Route, false, result);
    }

    internal sealed class TitanEvent
    {
        internal static TitanEvent Pending;
        internal static readonly TitanCup Cup = new();

        internal readonly TitanMode Mode;
        internal readonly int Route;
        internal readonly TitanBuild Build;
        internal readonly int Season;
        internal readonly int Round;
        internal readonly int[] RivalIds;
        internal readonly bool Branch;
        internal readonly bool Combined;

        internal TitanEvent(TitanMode mode, int route, TitanBuild build, int season = 0, int round = 0, int[] rivalIds = null, bool branch = false, bool combined = false)
        {
            Mode = mode;
            Route = route;
            Build = build;
            Season = season;
            Round = round;
            RivalIds = rivalIds ?? (mode == TitanMode.Cup ? Cup.RivalIds : ArcadeRace.DefaultRivals);
            Branch = branch;
            Combined = combined;
        }

        internal TitanEvent(TitanSeason season, bool combined = false) :
            this(TitanMode.Championship, season.route, season.Build, season.id, season.round,
                season.GridForRound(season.round), season.branch, combined)
        {
        }

        internal string ModifiedRecord => $"titan-modified-{Route}-{(Build.Wing ? "wing" : "rotor")}-{(Build.Controller ? "controller" : "chassis")}-v{(Route == 0 ? 1 : 3)}";

        internal void Launch(ArcadeDifficulty difficulty = ArcadeDifficulty.Normal)
        {
            Pending = this;
            RaceLaunch.Load(TrialCourses.Blackshore, Mode == TitanMode.ModifiedTrial ? RaceMode.TimeTrial : RaceMode.Arcade, difficulty);
        }

        internal bool Settle(TitanResult result, TitanSeasonStore store = null)
        {
            if (Mode == TitanMode.Cup)
                return Cup.Settle(Round, result);

            return (store ?? new TitanSeasonStore(combined: Combined)).Settle(Season, Round, Route, Branch, result);
        }
    }

    internal sealed class OrbitalSeasonEvent
    {
        internal static OrbitalSeasonEvent Pending;
        internal static readonly TitanCup Cup = new(orbital: true);
        internal readonly TitanMode Mode;
        internal readonly bool Combined;
        internal readonly bool Final;

        internal readonly int Route;
        internal readonly int Season;
        internal readonly int Round;
        internal readonly OrbitalRaceBuild Build;
        internal readonly int[] RivalIds;

        internal OrbitalSeasonEvent(TitanSeason season, bool combined = false)
        {
            Route = season.route;
            Season = season.id;
            Round = season.round;
            Mode = TitanMode.Championship;
            Combined = combined;
            Final = season.IsFinal;
            Build = combined ? new OrbitalRaceBuild(season.orbitalTug, season.verniersFitted, season.orbitalWear) :
                new OrbitalRaceBuild(season.wing, season.controllerFitted, season.wear);
            RivalIds = season.GridForRound(season.round);
        }

        internal OrbitalSeasonEvent(TitanMode mode, int route, OrbitalRaceBuild build, int round = 0)
        {
            Mode = mode;
            Route = route;
            Build = build;
            Round = round;
            RivalIds = mode == TitanMode.Cup ? Cup.RivalIds : ArcadeRace.DefaultRivals;
        }

        internal string Record => $"orbital-modified-{Route}-{Build.Tug}-{Build.Verniers}-v1";

        internal void Launch(ArcadeDifficulty? difficulty = null)
        {
            Pending = this;
            RaceLaunch.Load(TrialCourses.RedMeridian, Mode == TitanMode.ModifiedTrial ? RaceMode.TimeTrial : RaceMode.Arcade,
                difficulty ?? (Final ? ArcadeDifficulty.Hard : ArcadeDifficulty.Normal));
        }

        internal bool Settle(TitanResult result) => Mode == TitanMode.Cup ? Cup.Settle(Round, result) :
            new TitanSeasonStore(orbital: !Combined, combined: Combined).Settle(Season, Round, Route, false, result);
    }

    internal sealed class TitanCup
    {
        internal readonly int[] Routes;
        internal int[] RivalIds { get; private set; }

        internal TitanCup(bool orbital = false) => Routes = orbital ? new[] { -1, 1, 4 } : new[] { 0, 3, 5 };
        internal readonly TitanResult[] Results = new TitanResult[3];
        internal int Round { get; private set; }
        internal bool Started { get; private set; }
        internal ArcadeDifficulty Difficulty = ArcadeDifficulty.Normal;
        internal TitanBuild Build;
        internal OrbitalRaceBuild OrbitalBuild = new(false, false, 0);

        internal void Start(System.Random random = null)
        {
            RivalIds = ArcadeRace.DrawRivals(random);

            Array.Clear(Results, 0, Results.Length);
            Round = 0;
            Started = true;
        }

        internal void Cancel()
        {
            Started = false;
            RivalIds = null;
        }

        internal bool Settle(int round, TitanResult result)
        {
            if (!Started || Round != round || Round >= Routes.Length || result.route != Routes[round] ||
                !result.MatchesField(RivalIds))
                return false;

            Results[Round++] = result;
            return true;
        }
    }
}
