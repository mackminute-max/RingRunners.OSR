using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    internal sealed class TitanHub : MonoBehaviour
    {
        internal static TitanMode Tab { get; private set; }
        internal static ChampionshipKind Kind { get; private set; }
        private static int titanTrial;
        private static int orbitalTrial = -1;
        private static int hoverTrack;
        internal static bool GroundMotorcycle { get; set; }
        internal static int GroundCourseIndex { get; set; }
        internal static int GroundLaps { get; set; } = 3;
        internal static readonly int[] GroundLapChoices = { 2, 3, 5, 10 };

        private static void CycleGroundCourse() => GroundCourseIndex = GroundLayout.Step(GroundCourseIndex, 1);
        private const string SkyKey = "ground-night-sky";
        internal static bool GroundNight => PlayerPrefs.GetInt(SkyKey, 0) != 0;
        internal static void ToggleGroundSky() => PlayerPrefs.SetInt(SkyKey, GroundNight ? 0 : 1);

        private static void CycleGroundLaps() =>
            GroundLaps = GroundLapChoices[(Array.IndexOf(GroundLapChoices, GroundLaps) + 1) % GroundLapChoices.Length];
        private static bool titanModified;
        private static bool orbitalModified;
        private static bool wing = true;
        private static bool controller = true;
        private static bool tug = true;
        private static bool verniers = true;

        private enum CareerSection { Competitor, Garage }

        private static readonly (Discipline Kind, string Label)[] CareerDisciplines =
        {
            (Discipline.Atmospheric, "Atmospheric"), (Discipline.Orbital, "Orbital"),
            (Discipline.AntiGrav, "Anti-Grav"), (Discipline.Ground, "Ground")
        };
        private static readonly (ChampionshipKind Kind, string Label)[] Championships =
        {
            (ChampionshipKind.Titan, "Atmospheric"), (ChampionshipKind.Antigravity, "Anti-Grav"),
            (ChampionshipKind.Ground, "Ground"), (ChampionshipKind.Orbital, "Orbital"),
            (ChampionshipKind.Combined, "Combined")
        };
        private static readonly (ChampionshipKind Kind, string Label)[] TimeTrials =
        {
            (ChampionshipKind.Titan, "Atmospheric"), (ChampionshipKind.Orbital, "Orbital"),
            (ChampionshipKind.Antigravity, "Anti-Grav"), (ChampionshipKind.Ground, "Ground")
        };
        private static readonly (ChampionshipKind Kind, string Label)[] CustomCups =
        {
            TimeTrials[0], TimeTrials[1], TimeTrials[2]
        };

        private readonly List<(string Label, bool Enabled, Action Select, Action Previous)> actions = new();
        private readonly List<RaceEvent> courses = new();
        private TitanSeasonStore store;
        private TitanSeason season;
        private bool reviewingSeasonOffers;
        private SeasonOffers.Offer[] roundOffers;
        private int row;
        private int raceRow;
        private CareerSection? careerSection;
        private bool arrivalOpen;
        private int arrivalDiscipline;
        private bool branch;
        private string message;
        private bool confirmingDelete;
        private TrialRecord modifiedBest;
        private PreRaceLineup lineup;
        private CraftPortraits portraits;
        internal bool LineupOpen => lineup != null;

        private bool RacePageOpen => !arrivalOpen && !careerSection.HasValue;
        private bool Combined => Kind == ChampionshipKind.Combined;
        private bool Ground => Kind == ChampionshipKind.Ground;
        private bool Antigravity => Kind == ChampionshipKind.Antigravity;
        private bool Orbital => Kind == ChampionshipKind.Orbital;
        private bool OrbitalLeg => Orbital || (Combined && season != null && CombinedCircuit.IsOrbital(season.round));
        private bool MixedOrbital => Combined && OrbitalLeg;
        private TitanCup Cup => Orbital ? OrbitalSeasonEvent.Cup : TitanEvent.Cup;
        private bool Modified => Orbital ? orbitalModified : titanModified;
        private string Chassis => OrbitalLeg ? OrbitalBuild.Chassis : season.Build.Chassis;
        private OrbitalRaceBuild OrbitalBuild => new(MixedOrbital ? season.orbitalTug : season.wing,
            MixedOrbital ? season.verniersFitted : season.controllerFitted, season.Wear(MixedOrbital));

        internal static void ResetSelection()
        {
            Tab = TitanMode.Championship;
            Kind = ChampionshipKind.Titan;
            titanTrial = 0;
            orbitalTrial = -1;
            hoverTrack = 0;
            GroundMotorcycle = false;
            // The physics smoke runs still drive the retired Copper Ridge test course; players start on Ringward Dome.
            GroundCourseIndex = TrialVerification.Active && TrialVerification.DomeSmokeCourse < 0
                ? GroundCourse.CopperRidgeIndex : GroundLayout.DefaultIndex;
            GroundLaps = 3;
            titanModified = orbitalModified = false;
            wing = controller = tug = verniers = true;
        }

        internal void Open()
        {
            if (!TrialVerification.Active && !CareerProfile.Current.arrived)
            {
                arrivalOpen = true;
                arrivalDiscipline = 0;
                message = null;
                return;
            }
            SelectPage(Tab, Kind);
        }

        internal static void ReturnFromRace(TitanMode mode, ChampionshipKind kind = ChampionshipKind.Titan)
        {
            Tab = mode == TitanMode.OpenRace ? TitanMode.Cup : mode;
            Kind = kind;
            TrialInput.OpenMenu();
        }

        internal static void ReturnFromOrbital(TitanMode mode, bool combined) =>
            ReturnFromRace(mode, combined ? ChampionshipKind.Combined : ChampionshipKind.Orbital);

        internal void SelectPage(TitanMode mode, ChampionshipKind kind)
        {
            arrivalOpen = false;
            careerSection = null;
            Tab = mode;
            bool available = kind switch
            {
                ChampionshipKind.Combined => mode == TitanMode.Championship,
                ChampionshipKind.Ground => mode is TitanMode.Championship or TitanMode.ModifiedTrial,
                _ => true
            };
            Kind = available ? kind : ChampionshipKind.Titan;
            reviewingSeasonOffers = false;
            row = 0;
            branch = false;
            message = null;
            courses.Clear();
            confirmingDelete = false;
            if (Tab == TitanMode.Championship)
            {
                store = new TitanSeasonStore(Kind);
                Reload();
            }
            else
                courses.AddRange(RaceEvent.For(Kind switch
                {
                    ChampionshipKind.Orbital => Discipline.Orbital,
                    ChampionshipKind.Antigravity => Discipline.AntiGrav,
                    ChampionshipKind.Ground => Discipline.Ground,
                    _ => Discipline.Atmospheric
                }));
            RebuildActions();
        }

        private void SetCareerSection(CareerSection? section)
        {
            if (section == careerSection)
                return;
            if (RacePageOpen)
                raceRow = row;
            careerSection = section;
            row = RacePageOpen ? raceRow : 0;
            confirmingDelete = false;
            RebuildActions();
        }

        private void ConfirmArrival()
        {
            if (!CareerProfile.Current.CompleteArrival(CareerDisciplines[arrivalDiscipline].Kind))
            {
                message = "Could not save registration. Try again.";
                return;
            }

            SelectPage(TitanMode.ModifiedTrial, TimeTrials[arrivalDiscipline].Kind);
        }

        private void Reload()
        {
            try
            {
                season = store.Read();
                if (!season.HasSchedule)
                {
                    store.PrepareSchedule();
                    season = store.Read();
                }
                message = null;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                season = null;
                message = error.Message;
            }
        }

        private void Change(Func<TitanSeason, bool> change)
        {
            try
            {
                bool saved = store.Change(change);
                Reload();
                if (!saved)
                    message = "The entry changed. Review the current garage state.";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                message = "The championship could not be saved. Try again.";
                Debug.LogWarning(error.Message);
            }
        }

        private void Update()
        {
            if (DevPanel.BlocksControls)
                return;
            var pad = TrialInput.Pad;
            if (lineup != null)
            {
                if (TrialInput.Back)
                    lineup = null;
                else
                {
                    if (Input.GetKeyDown(KeyCode.LeftArrow) || pad?.dpad.left.wasPressedThisFrame == true)
                        lineup.SelectStart(false);
                    else if (Input.GetKeyDown(KeyCode.RightArrow) || pad?.dpad.right.wasPressedThisFrame == true)
                        lineup.SelectStart(true);
                    if (Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true)
                    {
                        if (lineup.StartSelected)
                            StartFromLineup();
                        else
                            lineup = null;
                    }
                }
                return;
            }

            int direction = (Input.GetKeyDown(KeyCode.RightArrow) || pad?.dpad.right.wasPressedThisFrame == true ? 1 : 0) -
                (Input.GetKeyDown(KeyCode.LeftArrow) || pad?.dpad.left.wasPressedThisFrame == true ? 1 : 0);
            if (arrivalOpen)
            {
                int count = CareerDisciplines.Length;
                arrivalDiscipline = (arrivalDiscipline + direction + count) % count;
                if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || pad?.buttonSouth.wasPressedThisFrame == true)
                    ConfirmArrival();
                return;
            }

            if (Input.GetKeyDown(KeyCode.F2) || pad?.buttonNorth.wasPressedThisFrame == true)
            {
                SetCareerSection(careerSection == CareerSection.Competitor ? null : CareerSection.Competitor);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F3) || pad?.buttonWest.wasPressedThisFrame == true)
            {
                SetCareerSection(careerSection == CareerSection.Garage ? null : CareerSection.Garage);
                return;
            }

            int page = (Input.GetKeyDown(KeyCode.PageDown) || pad?.rightShoulder.wasPressedThisFrame == true ? 1 : 0) -
                (Input.GetKeyDown(KeyCode.PageUp) || pad?.leftShoulder.wasPressedThisFrame == true ? 1 : 0);
            if (page != 0)
                SelectPage((TitanMode)(((int)Tab + page + 3) % 3), Kind);

            if (RacePageOpen && direction != 0)
            {
                var options = DisciplineOptions(Tab);
                int index = Array.FindIndex(options, option => option.Kind == Kind);
                SelectPage(Tab, options[(index + direction + options.Length) % options.Length].Kind);
            }
            int move = (Input.GetKeyDown(KeyCode.DownArrow) || pad?.dpad.down.wasPressedThisFrame == true ? 1 : 0) -
                (Input.GetKeyDown(KeyCode.UpArrow) || pad?.dpad.up.wasPressedThisFrame == true ? 1 : 0);
            row = Mathf.Clamp(row + move, 0, actions.Count - 1);
            if (careerSection == CareerSection.Competitor && direction != 0)
                InvokeAction(row, previous: direction < 0);
            else if ((Input.GetKeyDown(KeyCode.Return) || pad?.buttonSouth.wasPressedThisFrame == true) && actions[row].Enabled)
                InvokeAction(row);
        }

        private void InvokeAction(int index, bool previous = false)
        {
            if (index != actions.Count - 1)
                confirmingDelete = false;
            Action select = previous ? actions[index].Previous : actions[index].Select;
            select?.Invoke();
            RebuildActions();
        }

        private void Add(string label, Action action, bool enabled = true, Action previous = null) =>
            actions.Add((label, enabled, action, previous));

        private void RebuildActions()
        {
            actions.Clear();
            if (arrivalOpen)
                return;
            if (careerSection == CareerSection.Competitor)
            {
                BuildCompetitorActions();
                return;
            }
            if (careerSection == CareerSection.Garage)
            {
                BuildGarageActions();
                return;
            }
            if (Ground && Tab != TitanMode.Championship)
                BuildGroundActions();
            else if (Antigravity && Tab != TitanMode.Championship)
                BuildHoverActions();
            else switch (Tab)
            {
                case TitanMode.Championship:
                    BuildSeasonActions();
                    if (!reviewingSeasonOffers && season?.CanSelectLength == true)
                        Add($"Season length   /   {SeasonLengthLabel}", CycleSeasonLength);
                    break;
                case TitanMode.ModifiedTrial: BuildTrialActions(); break;
                case TitanMode.Cup: BuildCupActions(); break;
            }
            Add(confirmingDelete ? "Delete all saves   /   PRESS AGAIN TO ERASE" : "Delete all saves", DeleteAllSaves);
            row = Mathf.Clamp(row, 0, actions.Count - 1);
        }

        private void BuildCompetitorActions()
        {
            CareerProfile profile = CareerProfile.Current;
            AddCompetitorOption($"Name   /   {profile.competitorName}", profile.CycleName);
            AddCompetitorOption($"Number   /   #{profile.number:00}", profile.CycleNumber);
            AddCompetitorOption($"Colour   /   {CareerProfile.Palette[profile.colorIndex].Name}", profile.CycleColour);
        }

        private void AddCompetitorOption(string label, Action<int> cycle) =>
            Add(label, () => cycle(1), previous: () => cycle(-1));

        private static string GroundCarLabel
        {
            get
            {
                Vehicle car = CareerProfile.Current.SelectedVehicle(Discipline.Ground);
                return $"{car.Name}  ({car.ClassName ?? "Sports"})";
            }
        }

        // Steps through the Ground cars the player owns.
        private static void CycleGroundCar()
        {
            CareerProfile profile = CareerProfile.Current;
            var owned = new System.Collections.Generic.List<Vehicle>();
            foreach (Vehicle vehicle in VehicleCatalog.For(Discipline.Ground))
                if (profile.IsOwned(vehicle))
                    owned.Add(vehicle);
            int index = owned.FindIndex(vehicle => vehicle.Id == profile.SelectedVehicle(Discipline.Ground).Id);
            profile.Select(owned[(index + 1) % owned.Count]);
        }
        private void BuildGarageActions()
        {
            CareerProfile profile = CareerProfile.Current;
            foreach (var discipline in CareerDisciplines)
            {
                foreach (Vehicle vehicle in VehicleCatalog.For(discipline.Kind))
                {
                    if (profile.IsOwned(vehicle))
                    {
                        bool selected = profile.SelectedVehicle(vehicle.Discipline).Id == vehicle.Id;
                        Add(selected ? "Selected" : "Select", () => profile.Select(vehicle), !selected);
                    }
                    else if (profile.CareerLevel < vehicle.RequiredLevel)
                        Add($"Career level {vehicle.RequiredLevel}", null, false);
                    else
                    {
                        bool canBuy = profile.CanBuy(vehicle);
                        Add(canBuy ? $"Buy / {vehicle.Cost:N0} CR" : $"Need {vehicle.Cost:N0} CR", () => profile.Buy(vehicle), canBuy);
                    }
                }
            }
        }

        // Two presses on the last row: the first arms it, the second erases records, settings and season.
        private void DeleteAllSaves()
        {
            if (!confirmingDelete)
            {
                confirmingDelete = true;
                return;
            }

            confirmingDelete = false;
            bool deleted = DevPanel.DeleteAllSaves();
            ResetSelection();
            if (deleted)
                Open();
            else
                SelectPage(Tab, Kind);
            message = deleted ? "All saves deleted." : "Saves could not be deleted. Close other programs using them and try again.";
        }

        private static (ChampionshipKind Kind, string Label)[] DisciplineOptions(TitanMode mode) => mode switch
        {
            TitanMode.Championship => Championships,
            TitanMode.ModifiedTrial => TimeTrials,
            _ => CustomCups
        };

        private void BuildGroundActions()
        {
            GroundLayout layout = GroundLayout.Get(GroundCourseIndex);
            Add("Start solo time trial", () => RaceLaunch.Load(TrialCourses.CopperRidge, RaceMode.TimeTrial));
            Add(GroundMotorcycle ? "Vehicle   /   Motorcycle" : "Vehicle   /   Car", () => GroundMotorcycle = !GroundMotorcycle);
            Add("Free roam   /   Vesper Dome", () => RaceLaunch.Load(TrialCourses.VesperDome, RaceMode.TimeTrial));
            Add("Start Arcade race", () => RaceLaunch.Load(TrialCourses.CopperRidge, RaceMode.Arcade));
            Add("Proving ground", () => RaceLaunch.Load(TrialCourses.ProvingGround, RaceMode.TimeTrial), !GroundMotorcycle);
            Add($"Handling   /   {GroundHandlingProfile.PresetName(DevPanel.Settings.GroundPreset)}",
                DevPanel.CycleGroundPreset, !GroundMotorcycle);
            Add($"Gravity   /   {GroundSession.GravityName(DevPanel.Settings.GroundGravity)}", DevPanel.CycleGroundGravity);
            Add($"Stability assist   /   {DevPanel.Settings.GroundAssist}", DevPanel.CycleGroundAssist, !GroundMotorcycle);
            Add($"Course   /   {layout.Name}", CycleGroundCourse);
            Add(layout.Closed ? $"Laps   /   {GroundLaps}" : "Laps   /   point to point", CycleGroundLaps, layout.Closed);
            Add(layout.Dome || layout.Offroad ? $"Sky   /   {(GroundNight ? "Night" : "Day")}" : "Sky   /   dome tracks only", ToggleGroundSky,
                layout.Dome || layout.Offroad);
            // Last, so the rows above keep their places for controller navigation.
            Add($"Car   /   {GroundCarLabel}", CycleGroundCar, !GroundMotorcycle);
            string record = layout.RecordId(GroundMotorcycle, layout.Closed ? GroundLaps : 1);
            modifiedBest = new TrialRecordStore(record, TrialVerification.Folder).Read();
        }

        private void DrawGroundEvent(float x, float y)
        {
            RaceEvent race = courses[0];
            GroundLayout layout = GroundLayout.Get(GroundCourseIndex);
            Title(new Rect(x, y, 472, 27), layout.Name, 23, RetroConsole.Amber);
            string format = layout.Closed ? $"{GroundLaps} LAPS" : "POINT TO POINT";
            Line(x, y + 38, $"SOLO OR ARCADE  /  {format}", 17);
            Line(x, y + 69, EventLocation(race));
            Line(x, y + 102, GroundMotorcycle ? MotorcycleDriving.Name + "  /  STOCK MOTORCYCLE" :
                GroundCarLabel.ToUpperInvariant() + "  /  RWD");
            Line(x, y + 135, layout.Description);
            Line(x, y + 170, modifiedBest == null ? "Personal best  —" : $"Personal best  {TimeText(modifiedBest.OfficialTime)}");
            Title(new Rect(x, y + 209, 472, 27), VesperCity.Name, 20, RetroConsole.Amber);
            Line(x, y + 245, "FREE ROAM  /  TITAN DOME CITY");
            Line(x, y + 279, "Five districts connected by streets and elevated freeways.");
        }

        private void BuildHoverActions()
        {
            bool solo = Tab == TitanMode.ModifiedTrial;
            hoverTrack = UnlockedCourse(hoverTrack);
            RaceEvent race = CourseFor(hoverTrack);
            var track = HoverCourse.Tracks[race.CourseIndex];
            string scene = track.Scene;
            ArcadeDifficulty difficulty = RaceLaunch.DifficultyFor(scene);
            Add(solo ? "Start solo time trial" : "Start Arcade race", () =>
                RaceLaunch.Load(scene, solo ? RaceMode.TimeTrial : RaceMode.Arcade));
            Add($"Course   /   {race.Name}", () => hoverTrack = NextCourse(hoverTrack));
            if (solo)
                modifiedBest = new TrialRecordStore(track.Record, TrialVerification.Folder).Read();
            else
                Add($"AI difficulty   /   {difficulty}", () =>
                    RaceLaunch.SetDifficulty(scene, (ArcadeDifficulty)(((int)difficulty + 1) % 3)));
        }

        private void DrawHoverEvent(float x, float y)
        {
            bool solo = Tab == TitanMode.ModifiedTrial;
            RaceEvent race = CourseFor(hoverTrack);
            Title(new Rect(x, y, 472, 27), race.Name, 23, RetroConsole.Amber);
            string format = race.Format == EventFormat.Circuit ? $"{race.Laps} LAPS" : "POINT TO POINT";
            Line(x, y + 38, $"{(solo ? "SOLO" : "ARCADE / FOUR RACERS")}  /  {format}", 17);
            Line(x, y + 69, EventLocation(race));
            Line(x, y + 102, HoverCourse.Chassis + "  /  STOCK");
            Line(x, y + 135, HoverCourse.Tracks[race.CourseIndex].Description);
            if (solo)
                Line(x, y + 170, modifiedBest == null ? "Personal best  —" : $"Personal best  {TimeText(modifiedBest.OfficialTime)}");
            DrawNextLockedCourse(x, y + 208, hoverTrack);
        }

        private int RouteForRound(int round) => season.schedule[round];

        private string SeasonLengthLabel => $"{SeasonLengths.Label(season.seasonLength)}   /   {season.seasonLength} rounds";

        private void CycleSeasonLength()
        {
            int expectedId = season.id;
            int expectedLength = season.seasonLength;
            Change(save => save.id == expectedId && save.seasonLength == expectedLength &&
                save.SelectLength(SeasonLengths.Next(expectedLength)));
            branch = false;
        }

        private void BuildSeasonActions()
        {
            if (season == null)
            {
                reviewingSeasonOffers = false;
                Add("Reload championship", Reload);
                return;
            }
            if (season.Closed)
            {
                reviewingSeasonOffers = false;
                Add("Enter a new stock-budget season", () => Change(save =>
                {
                    if (!save.Closed) return false;
                    save.StartNext();
                    return true;
                }));
                return;
            }
            if (reviewingSeasonOffers)
            {
                BuildSeasonOfferActions();
                return;
            }
            if (season.committed)
            {
                Add("Resume committed race", LaunchSeason);
                if (season.AcceptedOffer != null)
                    AddSeasonOffersAction();
                return;
            }

            Add(season.IsFinal ? "Enter championship final" : $"Enter round {season.round + 1}", LaunchSeason);
            TitanRoute route = Kind == ChampionshipKind.Titan ? TitanRoutes.All[RouteForRound(season.round)] : null;
            if (route?.BranchGates != null)
                Add($"Race line   /   {(branch ? route.BranchName : "Main route")}", () => branch = !branch);
            else
                branch = false;
            if (season.round == 0)
                Add($"Sponsor   /   {SponsorName(season.sponsor)}", () => Change(save =>
                {
                    if (save.committed || save.round != 0) return false;
                    save.sponsor = 1 - save.sponsor;
                    return true;
                }));

            if (TitanSeason.UsesStockRules(Kind))
            {
                AddSeasonOffersAction();
                return;
            }

            bool separate = MixedOrbital;
            int wear = season.Wear(separate);
            int servicePrice = season.FullServicePrice;
            int expectedSeason = season.id;
            int expectedRound = season.round;
            Add(servicePrice == 0 ? "Full service   /   free with workshop voucher" : $"Full service   /   {servicePrice} credits",
                () => Change(save => save.id == expectedSeason && save.round == expectedRound && save.FullService(separate)),
                wear > 0 && season.credits >= servicePrice);
            Add("Free service   /   reduce wear to 25%", () => Change(save =>
            {
                if (save.committed || save.Closed || save.Wear(separate) <= 25) return false;
                save.Service(separate, 25);
                return true;
            }), wear > 25);
            Add(season.WingLicensed ? $"Chassis   /   {Chassis}" :
                OrbitalLeg ? "R-61 license   /   4 reputation" : "WC-9 license   /   4 reputation",
                () => Change(save =>
                {
                    if (save.committed || save.Closed || !save.WingLicensed) return false;
                    if (separate) save.orbitalTug = !save.orbitalTug;
                    else save.wing = !save.wing;
                    return true;
                }), season.WingLicensed);

            string part = OrbitalLeg ? "Vernier kit" : "Race controller";
            bool owned = separate ? season.verniersOwned : season.controllerOwned;
            bool fitted = separate ? season.verniersFitted : season.controllerFitted;
            Add(!season.ControllerLicensed ? $"{part} access   /   2 reputation" : !owned ?
                $"Buy {part.ToLowerInvariant()}   /   240 credits" : $"{part}   /   {(fitted ? "fitted" : "stored")}", () => Change(save =>
            {
                if (save.committed || save.Closed || !save.ControllerLicensed) return false;
                bool previouslyOwned = separate ? save.verniersOwned : save.controllerOwned;
                if (!previouslyOwned)
                {
                    if (save.credits < TitanSeason.ControllerPrice) return false;
                    save.credits -= TitanSeason.ControllerPrice;
                }
                if (separate)
                {
                    save.verniersOwned = true;
                    save.verniersFitted = !save.verniersFitted;
                }
                else
                {
                    save.controllerOwned = true;
                    save.controllerFitted = !save.controllerFitted;
                }
                return true;
            }), season.ControllerLicensed && (owned || season.credits >= TitanSeason.ControllerPrice));
            AddSeasonOffersAction();
        }

        private void AddSeasonOffersAction()
        {
            SeasonOffers.Offer accepted = season.AcceptedOffer;
            string label = accepted != null ? $"Offer accepted   /   {accepted.Label}" :
                season.offerSkipped ? "Round offers   /   skipped" : "Review round offers";
            Add(label, () =>
            {
                reviewingSeasonOffers = true;
                row = 0;
            });
        }

        private void BuildSeasonOfferActions()
        {
            Add("Back to championship", () => reviewingSeasonOffers = false);
            roundOffers = Array.Empty<SeasonOffers.Offer>();
            SeasonOffers.Offer accepted = season.AcceptedOffer;
            if (accepted != null)
            {
                Add($"Accepted   /   {accepted.Label}", null, false);
                return;
            }
            if (season.offerSkipped || season.committed)
            {
                Add("Round offers skipped", null, false);
                return;
            }

            int expectedSeason = season.id;
            int expectedRound = season.round;
            void Choose(int offerId)
            {
                Change(save => save.id == expectedSeason && save.round == expectedRound && save.ChooseOffer(offerId));
                if (message == null)
                    row = 0;
            }

            roundOffers = season.RoundOffers;
            foreach (SeasonOffers.Offer offer in roundOffers)
                Add($"Accept   /   {offer.Label}", () => Choose(offer.Id));
            Add("Skip round offers", () => Choose(SeasonOffers.NoOffer));
        }

        private void LaunchSeason()
        {
            if (season == null || season.Closed)
                return;
            if (!season.committed)
            {
                int expectedRound = season.round;
                int expectedSeason = season.id;
                int expectedLength = season.seasonLength;
                int route = RouteForRound(expectedRound);
                Change(save =>
                {
                    if (save.id != expectedSeason || save.round != expectedRound || save.committed || save.Closed ||
                        save.seasonLength != expectedLength || !save.HasSchedule || save.schedule[expectedRound] != route)
                        return false;
                    save.route = route;
                    save.branch = branch;
                    save.committed = true;
                    return true;
                });
                if (message != null)
                    return;
            }
            if (Antigravity)
            {
                new HoverSeasonEvent(season).Launch(ArcadeDifficulty.Normal);
                return;
            }
            if (Ground)
            {
                new GroundSeasonEvent(season).Launch(ArcadeDifficulty.Normal);
                return;
            }

            string eventName = season.IsFinal ? "CHAMPIONSHIP FINAL" : $"CHAMPIONSHIP / ROUND {season.round + 1}";
            if (OrbitalLeg)
            {
                var entry = new OrbitalSeasonEvent(season, Combined);
                ShowLineup(entry, eventName, () => entry.Launch());
            }
            else
            {
                var entry = new TitanEvent(season, Combined);
                ArcadeDifficulty difficulty = season.IsFinal ? ArcadeDifficulty.Hard : ArcadeDifficulty.Normal;
                ShowLineup(entry, eventName, () => entry.Launch(difficulty));
            }
        }

        private void BuildTrialActions()
        {
            if (Orbital) orbitalTrial = UnlockedCourse(orbitalTrial);
            else titanTrial = UnlockedCourse(titanTrial);
            int route = Orbital ? orbitalTrial : titanTrial;
            var titan = new TitanEvent(TitanMode.ModifiedTrial, titanTrial, new TitanBuild(Modified && wing, Modified && controller));
            var orbit = new OrbitalSeasonEvent(TitanMode.ModifiedTrial, orbitalTrial, new OrbitalRaceBuild(Modified && tug, Modified && verniers, 0));
            bool original = !Modified && route == (Orbital ? -1 : 0);
            string record = original ? (Orbital ? TrialCourses.RedMeridianRecord : TrialCourses.BlackshoreRecord) :
                Orbital ? orbit.Record : titan.ModifiedRecord;
            modifiedBest = new TrialRecordStore(record, TrialVerification.Folder).Read();
            Add("Start solo time trial", () =>
            {
                if (original) RaceLaunch.Load(Orbital ? TrialCourses.RedMeridian : TrialCourses.Blackshore, RaceMode.TimeTrial);
                else if (Orbital) orbit.Launch();
                else titan.Launch();
            });
            Add($"Course   /   {CourseFor(route).Name}", () =>
            {
                if (Orbital) orbitalTrial = NextCourse(orbitalTrial);
                else titanTrial = NextCourse(titanTrial);
            });
            Add($"Specification   /   {(Modified ? "Modified" : "Stock")}", () =>
            {
                if (Orbital) orbitalModified = !orbitalModified;
                else titanModified = !titanModified;
            });
            if (Modified)
            {
                Add($"Chassis   /   {(Orbital ? orbit.Build.Chassis : titan.Build.Chassis)}",
                    () => { if (Orbital) tug = !tug; else wing = !wing; }, (Orbital ? verniers : controller) || !(Orbital ? tug : wing));
                Add($"{(Orbital ? "Vernier kit" : "Race controller")}   /   {((Orbital ? verniers : controller) ? "fitted" : "stock")}",
                    () => { if (Orbital) verniers = !verniers; else controller = !controller; }, Orbital ? tug : wing);
            }
        }

        private RaceEvent CourseFor(int index) => courses.Find(race => race.CourseIndex == index);

        private int UnlockedCourse(int index)
        {
            CareerProfile profile = CareerProfile.Current;
            return CourseFor(index)?.IsUnlocked(profile) == true ? index :
                courses.Find(race => race.IsUnlocked(profile)).CourseIndex;
        }

        private int NextCourse(int index) => FindNextCourse(index, unlocked: true).CourseIndex;

        private RaceEvent FindNextCourse(int index, bool unlocked)
        {
            CareerProfile profile = CareerProfile.Current;
            int start = courses.FindIndex(race => race.CourseIndex == index);
            for (int offset = 1; offset <= courses.Count; offset++)
            {
                RaceEvent race = courses[(start + offset) % courses.Count];
                if (race.IsUnlocked(profile) == unlocked)
                    return race;
            }
            return null;
        }

        private void BuildCupActions()
        {
            TitanCup cup = Cup;
            if (cup.Started && cup.Round < cup.Routes.Length)
            {
                Add($"Race {cup.Round + 1}   /   {CourseFor(cup.Routes[cup.Round]).Name}", () => LaunchCup(false));
                Add("Reset cup and edit itinerary", cup.Cancel);
                return;
            }
            Add("Start three-race cup", () => { cup.Start(); LaunchCup(false); });
            Add("Run first course as single Arcade race", () => LaunchCup(true));
            for (int i = 0; i < cup.Routes.Length; i++)
            {
                int leg = i;
                cup.Routes[leg] = UnlockedCourse(cup.Routes[leg]);
                Add($"Race {i + 1}   /   {CourseFor(cup.Routes[i]).Name}", () => cup.Routes[leg] = NextCourse(cup.Routes[leg]));
            }
            Add($"AI difficulty   /   {cup.Difficulty}", () => cup.Difficulty = (ArcadeDifficulty)(((int)cup.Difficulty + 1) % 3));
            Add($"Chassis   /   {(Orbital ? cup.OrbitalBuild.Chassis : cup.Build.Chassis)}", () =>
            {
                if (Orbital) cup.OrbitalBuild = new OrbitalRaceBuild(!cup.OrbitalBuild.Tug, cup.OrbitalBuild.Verniers, 0);
                else cup.Build = new TitanBuild(!cup.Build.Wing, cup.Build.Controller);
            });
            Add($"{(Orbital ? "Vernier kit" : "Race controller")}   /   {((Orbital ? cup.OrbitalBuild.Verniers : cup.Build.Controller) ? "fitted" : "stock")}",
                () =>
                {
                    if (Orbital) cup.OrbitalBuild = new OrbitalRaceBuild(cup.OrbitalBuild.Tug, !cup.OrbitalBuild.Verniers, 0);
                    else cup.Build = new TitanBuild(cup.Build.Wing, !cup.Build.Controller);
                });
        }

        private void LaunchCup(bool quick)
        {
            TitanCup cup = Cup;
            int round = quick ? 0 : cup.Round;
            int route = cup.Routes[round];
            if (quick && (Orbital ? route < 0 && !cup.OrbitalBuild.Tug && !cup.OrbitalBuild.Verniers :
                route == 0 && !cup.Build.Wing && !cup.Build.Controller))
            {
                RaceLaunch.Load(Orbital ? TrialCourses.RedMeridian : TrialCourses.Blackshore, RaceMode.Arcade, cup.Difficulty);
                return;
            }
            TitanMode mode = quick ? TitanMode.OpenRace : TitanMode.Cup;
            string eventName = $"CUSTOM CUP / RACE {round + 1} OF {cup.Routes.Length}";
            if (Orbital)
            {
                var entry = new OrbitalSeasonEvent(mode, route, cup.OrbitalBuild, round);
                if (quick)
                    entry.Launch(cup.Difficulty);
                else
                    ShowLineup(entry, eventName, () => entry.Launch(cup.Difficulty));
            }
            else
            {
                var entry = new TitanEvent(mode, route, cup.Build, round: round);
                if (quick)
                    entry.Launch(cup.Difficulty);
                else
                    ShowLineup(entry, eventName, () => entry.Launch(cup.Difficulty));
            }
        }

        private void ShowLineup(TitanEvent entry, string eventName, Action launch)
        {
            TitanRoute route = TitanRoutes.All[entry.Route];
            string name = entry.Branch ? $"{route.Name} / {route.BranchName}" : route.Name;
            portraits ??= new CraftPortraits();
            lineup = new PreRaceLineup(entry.RivalIds, false, entry.Build.Wing, eventName,
                RouteSummary(name, route.Laps, route.Kilometers), launch, portraits);
        }

        private void ShowLineup(OrbitalSeasonEvent entry, string eventName, Action launch)
        {
            OrbitalCourse course = OrbitalSeasonCourses.ForRoute(entry.Route);
            portraits ??= new CraftPortraits();
            lineup = new PreRaceLineup(entry.RivalIds, true, entry.Build.Tug, eventName,
                RouteSummary(course.Name, course.Laps, course.Kilometers), launch, portraits);
        }

        private static string RouteSummary(string name, int laps, float kilometers) =>
            laps > 1 ? $"{name} / {laps} LAPS" : $"{name} / {kilometers:F1} KM";

        private void StartFromLineup()
        {
            PreRaceLineup selected = lineup;
            lineup = null;
            selected?.Launch();
        }

        private void OnDestroy() => portraits?.Dispose();

        private void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 650f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float w = Screen.width / scale;
            float h = Screen.height / scale;
            RetroConsole.Fill(new Rect(0, 0, w, h), new Color(.078f, .053f, .037f));
            if (lineup != null)
            {
                lineup.Draw(w, h, () => lineup = null, StartFromLineup);
                RetroConsole.DrawScanlines(new Rect(0, 0, w, h));
                return;
            }

            float x = (w - 1010f) * .5f;
            float y = (h - 576f) * .5f;
            if (arrivalOpen)
            {
                DrawArrival(x + 185, y + 138);
                RetroConsole.DrawScanlines(new Rect(0, 0, w, h));
                return;
            }

            Title(new Rect(x, y + 1, 740, 65), GameProfile.Title, 44, RetroConsole.Ivory);
            Label(new Rect(x + 518, y + 40, 492, 26), CareerProfile.Current.Summary, 15, RetroConsole.Amber);
            if (RetroConsole.Button(new Rect(x + 815, y + 3, 195, 34), "Career Home", careerSection.HasValue) && !DevPanel.BlocksControls)
                SetCareerSection(careerSection.HasValue ? null : CareerSection.Competitor);
            string[] pages = { "CHAMPIONSHIP", "TIME TRIALS", "CUSTOM CUPS" };
            for (int i = 0; i < pages.Length; i++)
                if (RetroConsole.Button(new Rect(x + i * 170, y + 73, 161, 34), pages[i], RacePageOpen && (int)Tab == i) && !DevPanel.BlocksControls)
                    SelectPage((TitanMode)i, Kind);
            if (RacePageOpen)
            {
                var disciplines = DisciplineOptions(Tab);
                float buttonWidth = 498f / disciplines.Length;
                for (int i = 0; i < disciplines.Length; i++)
                {
                    var (kind, label) = disciplines[i];
                    if (RetroConsole.Button(new Rect(x + 518 + i * buttonWidth, y + 73, buttonWidth - 6, 34), label, Kind == kind) && !DevPanel.BlocksControls)
                        SelectPage(Tab, kind);
                }
            }
            else
            {
                if (RetroConsole.Button(new Rect(x + 518, y + 73, 220, 34), "Competitor / F2 or Y", careerSection == CareerSection.Competitor) && !DevPanel.BlocksControls)
                    SetCareerSection(CareerSection.Competitor);
                if (RetroConsole.Button(new Rect(x + 748, y + 73, 220, 34), "Garage / F3 or X", careerSection == CareerSection.Garage) && !DevPanel.BlocksControls)
                    SetCareerSection(CareerSection.Garage);
            }

            if (careerSection == CareerSection.Garage ? DrawGarage(x, y + 127) : DrawRaceOrCompetitor(x, y))
                return;
            if (RacePageOpen && message != null)
                Label(new Rect(x, y + 515, 880, 31), message, 15, RetroConsole.Amber);
            if (RetroConsole.Button(new Rect(x + 900, y + 515, 110, 31), "QUIT") && !DevPanel.BlocksControls)
                Application.Quit();
            RetroConsole.DrawScanlines(new Rect(0, 0, w, h));
        }

        private void DrawArrival(float x, float y)
        {
            RetroConsole.Panel(new Rect(x, y, 640, 280), strong: true);
            Title(new Rect(x + 24, y + 20, 592, 36), "Welcome to Titan.", 27, RetroConsole.Amber);
            Line(x + 24, y + 60, "Huygens City, OSR registration desk.");
            Line(x + 24, y + 94, $"Competitor   /   {CareerProfile.Current.competitorName}", 18, RetroConsole.Ivory);
            Line(x + 24, y + 129, "Choose your first discipline   /   Left or Right");
            for (int i = 0; i < CareerDisciplines.Length; i++)
                if (RetroConsole.Button(new Rect(x + 24 + i * 150, y + 161, 142, 34), CareerDisciplines[i].Label,
                    arrivalDiscipline == i) && !DevPanel.BlocksControls)
                    arrivalDiscipline = i;

            if (message != null)
                Label(new Rect(x + 24, y + 220, 342, 34), message, 15, RetroConsole.Amber);
            if (RetroConsole.Button(new Rect(x + 378, y + 220, 238, 34), "Confirm / Enter or A") && !DevPanel.BlocksControls)
                ConfirmArrival();
        }

        private bool DrawAction(int index, Rect rect)
        {
            bool previous = GUI.enabled;
            GUI.enabled = previous && actions[index].Enabled && !DevPanel.BlocksControls;
            bool click = RetroConsole.Button(rect, actions[index].Label, row == index);
            GUI.enabled = previous;
            if (click)
            {
                row = index;
                InvokeAction(index);
            }
            return click;
        }

        private bool DrawGarage(float x, float y)
        {
            int index = 0;
            for (int i = 0; i < CareerDisciplines.Length; i++)
            {
                var discipline = CareerDisciplines[i];
                float left = x + i % 2 * 512;
                float top = y + i / 2 * 194;
                RetroConsole.Panel(new Rect(left, top, 498, 178), strong: true);
                Title(new Rect(left + 16, top + 14, 460, 26), discipline.Label, 23, RetroConsole.Amber);
                float vehicleY = top + 55;
                foreach (Vehicle vehicle in VehicleCatalog.For(discipline.Kind))
                {
                    RetroConsole.Fill(new Rect(left + 16, vehicleY + 9, 16, 14), vehicle.Paint);
                    Label(new Rect(left + 42, vehicleY, 249, 32), vehicle.Name, 16, RetroConsole.Ivory);
                    if (DrawAction(index++, new Rect(left + 298, vehicleY, 184, 32)))
                        return true;
                    vehicleY += 40;
                }
            }
            return false;
        }

        private bool DrawRaceOrCompetitor(float x, float y)
        {
            RetroConsole.Panel(new Rect(x, y + 127, 482, 372), strong: true);
            RetroConsole.Panel(new Rect(x + 498, y + 127, 512, 372), strong: true);
            float actionStep = actions.Count > 11 ? 29.5f : actions.Count > 9 ? 32 : actions.Count > 8 ? 38 : 40;
            for (int i = 0; i < actions.Count; i++)
                if (DrawAction(i, new Rect(x + 16, y + 145 + i * actionStep, 450, actions.Count > 11 ? 27 : actions.Count > 9 ? 29 : 32)))
                    return true;

            if (careerSection == CareerSection.Competitor)
            {
                RetroConsole.Fill(new Rect(x + 434, y + 234, 16, 14), CareerProfile.Palette[CareerProfile.Current.colorIndex].Value);
                Line(x + 16, y + 269, "Left / Right to adjust", 14);
                DrawCompetitor(x + 518, y + 141);
            }
            else if (Ground && Tab != TitanMode.Championship) DrawGroundEvent(x + 518, y + 141);
            else if (Antigravity && Tab != TitanMode.Championship) DrawHoverEvent(x + 518, y + 141);
            else if (Tab == TitanMode.Championship)
            {
                if (reviewingSeasonOffers) DrawSeasonOffers(x + 518, y + 141);
                else DrawSeason(x + 518, y + 141);
            }
            else if (Tab == TitanMode.ModifiedTrial) DrawTrial(x + 518, y + 141);
            else DrawCup(x + 518, y + 141);
            return false;
        }

        private static void DrawCompetitor(float x, float y)
        {
            CareerProfile profile = CareerProfile.Current;
            Title(new Rect(x, y, 472, 26), $"CAREER LEVEL {profile.CareerLevel}", 23, RetroConsole.Amber);
            Line(x, y + 38, $"{profile.credits:N0} credits   /   {profile.races:N0} races   /   {profile.wins:N0} wins", 17);
            Line(x, y + 88, $"Atmospheric   /   Level {profile.DisciplineLevel(Discipline.Atmospheric)}");
            Line(x, y + 117, $"Orbital   /   Level {profile.DisciplineLevel(Discipline.Orbital)}");
            Line(x, y + 146, $"Anti-Grav   /   Level {profile.DisciplineLevel(Discipline.AntiGrav)}");
            Line(x, y + 175, $"Ground   /   Level {profile.DisciplineLevel(Discipline.Ground)}");
            Line(x, y + 225, "SEASON TITLES", 14, RetroConsole.Amber);
            Line(x, y + 250, $"Titan {profile.SeasonTitles(ChampionshipKind.Titan)}   /   " +
                $"Orbital {profile.SeasonTitles(ChampionshipKind.Orbital)}   /   Combined {profile.SeasonTitles(ChampionshipKind.Combined)}");
            Line(x, y + 275, $"Anti-Grav {profile.SeasonTitles(ChampionshipKind.Antigravity)}   /   Ground {profile.SeasonTitles(ChampionshipKind.Ground)}");
        }

        private string SponsorName(int sponsor) => Combined ? (sponsor == 0 ? "Interworld Survey" : "RingRunners Relay") :
            Orbital ? (sponsor == 0 ? "Ring Survey" : "Saturn Relay") : (sponsor == 0 ? "Shoreline Survey" : "Titan Relay");

        private void DrawSeasonOffers(float x, float y)
        {
            string heading = season.IsFinal ? "FINAL ROUND OFFERS" : $"ROUND {season.round + 1} OFFERS";
            Title(new Rect(x, y, 472, 26), heading, 23, RetroConsole.Amber);
            SeasonOffers.Offer accepted = season.AcceptedOffer;
            if (accepted != null)
                Line(x, y + 48, accepted.Description);
            else
            {
                for (int i = 0; i < roundOffers.Length; i++)
                {
                    SeasonOffers.Offer offer = roundOffers[i];
                    Line(x, y + 48 + i * 65, offer.Label, 18, RetroConsole.Ivory);
                    Line(x, y + 73 + i * 65, offer.Description);
                }
            }
        }

        private void DrawSeason(float x, float y)
        {
            if (season == null)
                return;
            bool closed = season.Closed;
            string header = closed ? season.round < season.results.Length ? "FINAL CUT MISSED" :
                season.WonTitle ? "CHAMPION" : "SEASON COMPLETE" : season.IsFinal ?
                "CHAMPIONSHIP FINAL" : season.HasQualifyingCut ? $"QUALIFIER {season.round + 1} OF {season.FinalRound}" :
                $"ROUND {season.round + 1} OF {season.results.Length}";
            Title(new Rect(x, y, 472, 26), header, 23, RetroConsole.Amber);
            Line(x, y + 33, $"{season.credits} credits   /   {season.reputation} rep   /   {season.titles} titles");
            Line(x, y + 58, Antigravity ? HoverCourse.Chassis + "  /  STOCK" :
                Ground ? GroundCarLabel.ToUpperInvariant() + "  /  RWD" :
                Combined ? $"Wear   TITAN {season.wear}%   /   ORBITAL {season.orbitalWear}%" :
                $"Craft wear   {season.wear}%");
            if (!closed)
            {
                int index = season.committed ? season.route : RouteForRound(season.round);
                string track;
                string info;
                if (Antigravity)
                {
                    RaceEvent race = RaceEvent.Find(Discipline.AntiGrav, index);
                    track = race.Laps > 1 ? $"{race.Name}   /   {race.Laps} laps" : $"{race.Name}   /   Point to point";
                    info = HoverCourse.Tracks[index].Description;
                }
                else if (Ground)
                {
                    RaceEvent race = RaceEvent.Find(Discipline.Ground, GroundSeasonEvent.Courses[index].CourseIndex);
                    track = race.Laps > 1 ? $"{race.Name}   /   {race.Laps} laps" : $"{race.Name}   /   Point to point";
                    info = EventLocation(race);
                }
                else if (OrbitalLeg)
                {
                    OrbitalCourse route = OrbitalSeasonCourses.ForRoute(index);
                    track = route.Laps > 1 ? $"{route.Name}   /   {route.Laps} laps" : $"{route.Name}   /   {route.Kilometers:F1} km";
                    info = route.Description;
                }
                else
                {
                    TitanRoute route = TitanRoutes.All[index];
                    track = route.Laps > 1 ? $"{route.Name}   /   {route.Laps} laps" : $"{route.Name}   /   {route.Kilometers:F1} km";
                    info = (season.committed ? season.branch : branch) ? route.BranchName : route.Description;
                }
                Title(new Rect(x, y + 89, 472, 26), track, 19, RetroConsole.Ivory);
                Line(x, y + 116, info, 14);
                Line(x, y + 141, season.sponsor == 0 ? "Sponsor   /   Clean finish +85 credits" : "Sponsor   /   Podium +110 credits", 14);
            }
            else
            {
                if (season.payoutCredits > 0)
                    Line(x, y + 90, $"SEASON PAYOUT  +{season.payoutCredits:N0} CR  +{season.payoutXp:N0} XP", 17, RetroConsole.Amber);
                if (!TitanSeason.UsesStockRules(Kind))
                {
                    Line(x, y + 118, "Workshop licenses carry into your next entry.");
                    if (season.freeServices > 0)
                        Line(x, y + 143, $"Free full services available   /   {season.freeServices}", 14);
                }
            }
            Line(x, y + 173, season.HasQualifyingCut ? "STANDINGS   /   TOP THREE ADVANCE" : "STANDINGS", 14, RetroConsole.Amber);
            if (season.HasLineup)
                DrawStandings(x, y + 197, season.results, season.Lineup);
            else
                Line(x, y + 197, TitanSeason.UsesStockRules(Kind) ? string.Join("   /   ", Array.ConvertAll(season.Lineup, id => ArcadeRace.Names[id])) :
                    "Rivals are drawn when you enter round 1.");
            if (season.round > 0)
            {
                TitanResult result = season.results[season.round - 1];
                Line(x, y + 293, $"{(result.Player.finished ? "Last race  P" + (result.Place + 1) : "Last race  DNF")}   /   Purse {result.basePurse}   Sponsor {result.sponsorPurse}", 14);
            }
            Line(x, y + 319, SeasonLengthLabel, 14);
        }

        private void DrawTrial(float x, float y)
        {
            int id = Orbital ? orbitalTrial : titanTrial;
            RaceEvent race = CourseFor(id);
            Title(new Rect(x, y, 472, 26), race.Name, 23, RetroConsole.Amber);
            string specification = Modified ? "MODIFIED" : "STOCK";
            string format = race.Laps > 1 ? $"{race.Laps} LAPS" : "POINT TO POINT";
            Line(x, y + 38, $"SOLO  /  {format}  /  {specification}", 17);
            Line(x, y + 69, EventLocation(race));
            Line(x, y + 99, Orbital ? OrbitalSeasonCourses.ForRoute(id).Description :
                TitanRoutes.All[id].Description, 14);
            Line(x, y + 132, modifiedBest == null ? "No best for this configuration" :
                $"Personal best   {TimeText(modifiedBest.OfficialTime)}", 20, RetroConsole.Ivory);
            DrawNextLockedCourse(x, y + 170, id);
        }

        private void DrawCup(float x, float y)
        {
            TitanCup cup = Cup;
            string heading = !cup.Started ? "THREE-RACE CUP" : cup.Round == cup.Routes.Length ?
                "CUP COMPLETE" : $"RACE {cup.Round + 1} OF {cup.Routes.Length}";
            Title(new Rect(x, y, 472, 26), heading, 23, RetroConsole.Amber);
            for (int i = 0; i < cup.Routes.Length; i++)
            {
                RaceEvent race = CourseFor(cup.Routes[i]);
                Line(x, y + 39 + 26 * i, $"{i + 1}   {race.Name}   /   {EventLocation(race)}", 14);
            }
            Line(x, y + 126, $"{cup.Difficulty} AI   /   {(Orbital ? cup.OrbitalBuild.Chassis : cup.Build.Chassis)}");
            if (cup.Started)
                DrawStandings(x, y + 168, cup.Results, cup.RivalIds);
            DrawNextLockedCourse(x, y + 302, cup.Routes[0]);
        }

        private void DrawNextLockedCourse(float x, float y, int index)
        {
            RaceEvent race = FindNextCourse(index, unlocked: false);
            if (race != null)
                Line(x, y, $"{race.Name}   /   LOCKED  /  CAREER LEVEL {race.RequiredLevel}", 14);
        }

        private static void DrawStandings(float x, float y, TitanResult[] results, int[] rivalIds = null)
        {
            var standings = TitanResult.Standings(results, rivalIds: rivalIds);
            for (int i = 0; i < standings.Length; i++)
            {
                var entry = standings[i];
                Line(x, y + i * 23, $"{i + 1}   {ArcadeRace.Names[entry.Pilot],-5}   {entry.Points,2} pts", 16,
                    entry.Pilot == 0 ? RetroConsole.Amber : RetroConsole.Ivory);
            }
        }

        private static string EventLocation(RaceEvent race) => $"{race.Venue}   /   Tier {race.Tier}";

        private static void Line(float x, float y, string text, int size = 16, Color? color = null) =>
            Label(new Rect(x, y, 472, 26), text, size, color ?? RetroConsole.Muted);
    }
}
