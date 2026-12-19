using System;
using System.IO;
using UnityEngine;

namespace BurnWindow
{
    /// <summary>
    /// Persistent competitor profile: identity, career progress, credits and garage selections.
    /// Stored as career-profile.json next to the other saves. Races call RecordRace; the hub header shows Summary.
    /// </summary>
    [Serializable]
    internal sealed class CareerProfile
    {
        internal const string FileName = "career-profile.json";
        private const int XpPerLevel = 200;
        private const int MaxLevel = 50;
        private const int MaxNumber = 99;
        private const int DisciplineCount = 4;
        private const int SeasonKindCount = (int)ChampionshipKind.Ground + 1;

        private static readonly string[] PresetNames =
        {
            "Rookie", "Atlas", "Comet", "Echo", "Ember", "Flint", "Juno", "Nova", "Remy", "Skye", "Vega", "Wren"
        };

        internal static readonly (string Name, Color Value)[] Palette =
        {
            ("Amber", new Color(1f, .64f, .19f)),
            ("Crimson", new Color(.86f, .22f, .28f)),
            ("Orange", new Color(1f, .39f, .15f)),
            ("Lime", new Color(.64f, .82f, .23f)),
            ("Teal", new Color(.18f, .77f, .72f)),
            ("Blue", new Color(.27f, .52f, .94f)),
            ("Violet", new Color(.69f, .42f, .91f)),
            ("Ivory", new Color(.96f, .88f, .72f))
        };

        public string competitorName = "Rookie";
        public int number = 1;
        public int colorIndex;
        public int credits;
        public int careerXp;
        public int[] disciplineXp = new int[DisciplineCount];
        public int races;
        public int wins;
        public bool arrived;
        [SerializeField] private string[] ownedVehicleIds = Array.Empty<string>();
        // Indexed by Discipline. A missing selection uses that discipline's stock vehicle.
        [SerializeField] private string[] selectedVehicleIds = new string[DisciplineCount];
        // Indexed by ChampionshipKind.
        [SerializeField] private int[] lastPaidSeason = new int[SeasonKindCount];
        [SerializeField] private int[] seasonTitles = new int[SeasonKindCount];

        private static CareerProfile current;
        private string customName;

        internal static CareerProfile Current => current ??= Load();

        internal int CareerLevel => LevelFor(careerXp);
        internal int DisciplineLevel(Discipline discipline) => LevelFor(disciplineXp[(int)discipline]);
        internal int SeasonTitles(ChampionshipKind kind) => seasonTitles[(int)kind];

        internal static int LevelFor(int xp) => Mathf.Min(MaxLevel, 1 + Mathf.Max(0, xp) / XpPerLevel);

        internal string Summary => $"{competitorName.ToUpperInvariant()}  #{number:00}   /   LVL {CareerLevel}   /   {credits:N0} CR";

        internal bool IsOwned(Vehicle vehicle) => vehicle != null &&
            (vehicle.Id == VehicleCatalog.Stock(vehicle.Discipline).Id || (vehicle.Cost == 0 && vehicle.RequiredLevel <= 1) ||
             Array.IndexOf(ownedVehicleIds, vehicle.Id) >= 0);

        internal bool CanBuy(Vehicle vehicle) => vehicle != null && !IsOwned(vehicle) &&
            CareerLevel >= vehicle.RequiredLevel && credits >= vehicle.Cost;

        internal bool Buy(Vehicle vehicle) => Change(profile =>
        {
            if (!profile.CanBuy(vehicle))
                return false;

            int index = profile.ownedVehicleIds.Length;
            Array.Resize(ref profile.ownedVehicleIds, index + 1);
            profile.ownedVehicleIds[index] = vehicle.Id;
            profile.credits -= vehicle.Cost;
            return true;
        });

        internal bool Select(Vehicle vehicle) => Select(vehicle, completeArrival: false);

        internal bool CompleteArrival(Discipline discipline) =>
            Select(VehicleCatalog.Stock(discipline), completeArrival: true);

        private bool Select(Vehicle vehicle, bool completeArrival) => Change(profile =>
        {
            if (!profile.IsOwned(vehicle))
                return false;

            profile.selectedVehicleIds[(int)vehicle.Discipline] = vehicle.Id;
            profile.arrived |= completeArrival;
            return true;
        });

        internal Vehicle SelectedVehicle(Discipline discipline)
        {
            Vehicle selected = VehicleCatalog.Find(selectedVehicleIds[(int)discipline]);
            return selected != null && selected.Discipline == discipline && IsOwned(selected)
                ? selected : VehicleCatalog.Stock(discipline);
        }

        internal void CycleName(int direction) => Change(profile =>
        {
            int index = Array.IndexOf(PresetNames, profile.competitorName);
            if (index < 0)
            {
                profile.customName = profile.competitorName;
                index = PresetNames.Length;
            }
            int count = PresetNames.Length + (profile.customName != null ? 1 : 0);
            int next = (index + direction + count) % count;
            profile.competitorName = next == PresetNames.Length ? profile.customName : PresetNames[next];
            return true;
        });

        internal void CycleNumber(int direction) => Change(profile =>
        {
            profile.number = (profile.number - 1 + direction + MaxNumber) % MaxNumber + 1;
            return true;
        });

        internal void CycleColour(int direction) => Change(profile =>
        {
            profile.colorIndex = (profile.colorIndex + direction + Palette.Length) % Palette.Length;
            return true;
        });

        /// <summary>Pays credits and XP for a finished arcade race. Position is 1-based; a DNF pays a small amount.</summary>
        internal void RecordRace(Discipline discipline, int position, bool finished, int fieldSize, RaceEvent raceEvent = null)
        {
            int baseCredits = raceEvent?.CreditsReward ?? 100;
            int baseXp = raceEvent?.XpReward ?? 50;
            if (!finished)
            {
                baseCredits /= 5;
                baseXp /= 5;
            }
            else
            {
                // First place pays double, last place pays the base amount.
                float share = fieldSize <= 1 ? 1f : 1f - (position - 1) / (float)(fieldSize - 1);
                baseCredits = Mathf.RoundToInt(baseCredits * (1f + share));
                baseXp = Mathf.RoundToInt(baseXp * (1f + share));
            }

            Change(profile =>
            {
                profile.credits += baseCredits;
                profile.careerXp += baseXp;
                profile.disciplineXp[(int)discipline] += baseXp;
                profile.races++;
                if (finished && position == 1)
                    profile.wins++;
                return true;
            });
        }

        internal static void RecordSeason(string path, ChampionshipKind kind, TitanSeason season) => Change(path, profile =>
        {
            int index = (int)kind;
            if (season.id <= profile.lastPaidSeason[index])
                return false;

            profile.credits += season.payoutCredits;
            profile.careerXp += season.payoutXp;
            if (kind == ChampionshipKind.Antigravity)
                profile.disciplineXp[(int)Discipline.AntiGrav] += season.payoutXp;
            else if (kind == ChampionshipKind.Ground)
                profile.disciplineXp[(int)Discipline.Ground] += season.payoutXp;
            else
            {
                int atmosphericXp = kind == ChampionshipKind.Titan ? season.payoutXp :
                    kind == ChampionshipKind.Combined ? season.payoutXp / 2 : 0;
                profile.disciplineXp[(int)Discipline.Atmospheric] += atmosphericXp;
                profile.disciplineXp[(int)Discipline.Orbital] += season.payoutXp - atmosphericXp;
            }
            if (season.WonTitle)
                profile.seasonTitles[index]++;
            profile.lastPaidSeason[index] = season.id;
            return true;
        });

        private void EnsureArrays()
        {
            if (disciplineXp == null || disciplineXp.Length != DisciplineCount)
                Array.Resize(ref disciplineXp, DisciplineCount);
            ownedVehicleIds ??= Array.Empty<string>();
            if (selectedVehicleIds == null || selectedVehicleIds.Length != DisciplineCount)
                Array.Resize(ref selectedVehicleIds, DisciplineCount);
            if (lastPaidSeason == null || lastPaidSeason.Length != SeasonKindCount)
                Array.Resize(ref lastPaidSeason, SeasonKindCount);
            if (seasonTitles == null || seasonTitles.Length != SeasonKindCount)
                Array.Resize(ref seasonTitles, SeasonKindCount);
        }

        internal static CareerProfile Load()
        {
            try
            {
                return LoadFile(GameProfile.CareerPath);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning($"Could not read the career profile: {error.Message}");
                return new CareerProfile();
            }
        }

        private static CareerProfile LoadFile(string path)
        {
            var profile = new CareerProfile();
            if (File.Exists(path))
            {
                string json = File.ReadAllText(path);
                JsonUtility.FromJsonOverwrite(json, profile);
                if (!profile.arrived && (profile.races > 0 || profile.credits > 0 || profile.careerXp > 0 ||
                    (profile.disciplineXp != null && Array.Exists(profile.disciplineXp, xp => xp > 0))))
                {
                    // Overwrite keeps this default when the legacy JSON has no arrived field.
                    profile.arrived = true;
                    JsonUtility.FromJsonOverwrite(json, profile);
                }
            }
            profile.EnsureArrays();
            if (string.IsNullOrWhiteSpace(profile.competitorName))
                profile.competitorName = PresetNames[0];
            profile.number = Mathf.Clamp(profile.number, 1, MaxNumber);
            profile.colorIndex = Mathf.Clamp(profile.colorIndex, 0, Palette.Length - 1);
            return profile;
        }

        /// <summary>Forget the in-memory copy so the next access reloads (used after Delete all saves).</summary>
        internal static void Reset() => current = null;

        private static bool Change(Func<CareerProfile, bool> change)
        {
            try
            {
                return Change(GameProfile.CareerPath, change);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not save the career profile: {error.Message}");
                return false;
            }
        }

        private static bool Change(string path, Func<CareerProfile, bool> change)
        {
            path = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Reload under the same lock for payouts, race rewards and garage purchases.
            using var lease = new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            CareerProfile profile;
            try
            {
                profile = LoadFile(path);
            }
            catch (ArgumentException error)
            {
                throw new IOException("The career profile could not be read.", error);
            }

            bool activeProfile = path == Path.GetFullPath(GameProfile.CareerPath);
            if (activeProfile)
                profile.customName = current?.customName;
            bool changed = change(profile);
            if (changed)
            {
                string pending = path + ".pending";
                using (var output = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    byte[] contents = System.Text.Encoding.UTF8.GetBytes(JsonUtility.ToJson(profile, true));
                    output.Write(contents, 0, contents.Length);
                    output.Flush(true);
                }
                if (File.Exists(path))
                    File.Replace(pending, path, null);
                else
                    File.Move(pending, path);
            }
            if (activeProfile)
                current = profile;
            return changed;
        }
    }
}
