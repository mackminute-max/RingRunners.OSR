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

        private static CareerProfile current;
        private string customName;

        internal static CareerProfile Current => current ??= Load();

        internal int CareerLevel => LevelFor(careerXp);
        internal int DisciplineLevel(Discipline discipline) => LevelFor(disciplineXp[(int)discipline]);

        internal static int LevelFor(int xp) => Mathf.Min(MaxLevel, 1 + Mathf.Max(0, xp) / XpPerLevel);

        internal string Summary => $"{competitorName.ToUpperInvariant()}  #{number:00}   /   LVL {CareerLevel}   /   {credits:N0} CR";

        internal bool IsOwned(Vehicle vehicle) => vehicle != null &&
            (vehicle.Id == VehicleCatalog.Stock(vehicle.Discipline).Id || Array.IndexOf(ownedVehicleIds, vehicle.Id) >= 0);

        internal bool CanBuy(Vehicle vehicle) => vehicle != null && !IsOwned(vehicle) &&
            CareerLevel >= vehicle.RequiredLevel && credits >= vehicle.Cost;

        internal bool Buy(Vehicle vehicle)
        {
            if (!CanBuy(vehicle))
                return false;

            string[] previous = ownedVehicleIds;
            Array.Resize(ref ownedVehicleIds, previous.Length + 1);
            ownedVehicleIds[previous.Length] = vehicle.Id;
            credits -= vehicle.Cost;
            if (Save())
                return true;

            ownedVehicleIds = previous;
            credits += vehicle.Cost;
            return false;
        }

        internal bool Select(Vehicle vehicle) => Select(vehicle, completeArrival: false);

        internal bool CompleteArrival(Discipline discipline) =>
            Select(VehicleCatalog.Stock(discipline), completeArrival: true);

        private bool Select(Vehicle vehicle, bool completeArrival)
        {
            if (!IsOwned(vehicle))
                return false;

            int index = (int)vehicle.Discipline;
            string previous = selectedVehicleIds[index];
            bool previouslyArrived = arrived;
            selectedVehicleIds[index] = vehicle.Id;
            arrived |= completeArrival;
            if (Save())
                return true;

            selectedVehicleIds[index] = previous;
            arrived = previouslyArrived;
            return false;
        }

        internal Vehicle SelectedVehicle(Discipline discipline)
        {
            Vehicle selected = VehicleCatalog.Find(selectedVehicleIds[(int)discipline]);
            return selected != null && selected.Discipline == discipline && IsOwned(selected)
                ? selected : VehicleCatalog.Stock(discipline);
        }

        internal void CycleName(int direction)
        {
            int index = Array.IndexOf(PresetNames, competitorName);
            if (index < 0)
            {
                customName = competitorName;
                index = PresetNames.Length;
            }
            int count = PresetNames.Length + (customName != null ? 1 : 0);
            int next = (index + direction + count) % count;
            competitorName = next == PresetNames.Length ? customName : PresetNames[next];
            Save();
        }

        internal void CycleNumber(int direction)
        {
            number = (number - 1 + direction + MaxNumber) % MaxNumber + 1;
            Save();
        }

        internal void CycleColour(int direction)
        {
            colorIndex = (colorIndex + direction + Palette.Length) % Palette.Length;
            Save();
        }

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

            EnsureArrays();
            credits += baseCredits;
            careerXp += baseXp;
            disciplineXp[(int)discipline] += baseXp;
            races++;
            if (finished && position == 1)
                wins++;
            Save();
        }

        private void EnsureArrays()
        {
            if (disciplineXp == null || disciplineXp.Length != DisciplineCount)
                Array.Resize(ref disciplineXp, DisciplineCount);
            ownedVehicleIds ??= Array.Empty<string>();
            if (selectedVehicleIds == null || selectedVehicleIds.Length != DisciplineCount)
                Array.Resize(ref selectedVehicleIds, DisciplineCount);
        }

        internal static CareerProfile Load()
        {
            var profile = new CareerProfile();
            try
            {
                string path = GameProfile.CareerPath;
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
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException || error is ArgumentException)
            {
                Debug.LogWarning($"Could not read the career profile: {error.Message}");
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

        private bool Save()
        {
            try
            {
                string path = GameProfile.CareerPath;
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
                string pending = path + ".pending";
                File.WriteAllText(pending, JsonUtility.ToJson(this, true));
                if (File.Exists(path))
                    File.Replace(pending, path, null);
                else
                    File.Move(pending, path);
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Debug.LogWarning($"Could not save the career profile: {error.Message}");
                return false;
            }
        }
    }
}
