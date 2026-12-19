using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static BurnWindow.TrialHud;

namespace BurnWindow
{
    /// <summary>
    /// Main menu of the Ground racing game: Career, Quick Race, Time Trial, Free Roam, Garage, Options, Quit.
    /// The left column picks a mode; its page on the right is live, so Cross moves into it and Circle comes back.
    /// The other disciplines are still in TitanHub, which legacy smoke runs open instead of this menu.
    /// </summary>
    internal sealed class RacingMenu : MonoBehaviour
    {
        internal enum Page { Career, QuickRace, TimeTrial, FreeRoam, Garage, Options, Quit }

        private static readonly (Page Page, string Label, string Blurb)[] Entries =
        {
            (Page.Career, "Career", "Race a Ground championship season against the Titan field for credits, XP and the title."),
            (Page.QuickRace, "Quick Race", "One race against the rival field. Pick the circuit, laps, car and AI pace."),
            (Page.TimeTrial, "Time Trial", "Solo laps against the clock and your best-lap ghost."),
            (Page.FreeRoam, "Free Roam", "Explore Vesper Dome: five districts joined by streets and elevated freeways."),
            (Page.Garage, "Garage", "Choose and buy cars, switch to the motorcycle and set your racing name, number and colour."),
            (Page.Options, "Options", "Display, sound, controller settings, the controls card and dev tools."),
            (Page.Quit, "Quit", "Close RingRunners OSR.")
        };

        private static Page lastPage = Page.Career;
        private static bool returnToPage;

        internal static RacingMenu Instance { get; private set; }
        internal static string[] EntryLabels => Array.ConvertAll(Entries, entry => entry.Label);

        private readonly MenuList main = new();
        private readonly MenuList page = new();
        private TitanSeasonStore store;
        private TitanSeason season;
        private bool reviewingOffers;
        private SeasonOffers.Offer[] roundOffers = Array.Empty<SeasonOffers.Offer>();
        private TrialRecord personalBest;
        private string message;

        internal bool InPage { get; private set; }
        internal Page Current => Entries[Mathf.Clamp(main.Row, 0, Entries.Length - 1)].Page;
        internal int PageRowIndex(string label) => page.Items.FindIndex(item => item.Label.StartsWith(label, StringComparison.Ordinal));
        internal string PageRowLabel(int index) => index >= 0 && index < page.Items.Count ? page.Items[index].Label : null;

        internal static void ResetSelection()
        {
            lastPage = Page.Career;
            returnToPage = false;
        }

        private void Awake() => Instance = this;

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        internal void Open()
        {
            CareerProfile profile = CareerProfile.Current;
            if (!profile.arrived)
                profile.CompleteArrival(Discipline.Ground);

            Page start = lastPage;
            if (returnToPage && TitanHub.Tab == TitanMode.Championship && TitanHub.Kind == ChampionshipKind.Ground)
                start = Page.Career;
            InPage = returnToPage;
            returnToPage = false;
            main.Clear();
            foreach (var entry in Entries)
            {
                Page target = entry.Page;
                main.Add(entry.Label, () => Enter(target)).Opens = target is not (Page.Quit);
            }
            main.Row = Array.FindIndex(Entries, entry => entry.Page == start);
            page.Row = 0;
            store = new TitanSeasonStore(ChampionshipKind.Ground);
            Reload();
            Rebuild();
        }

        private void Enter(Page target)
        {
            switch (target)
            {
                case Page.Options:
                    PauseMenu.OpenOptions();
                    return;
                case Page.Quit:
                    Application.Quit();
                    return;
            }
            if (page.Items.Count == 0)
                return;
            InPage = true;
            page.Row = 0;
            message = null;
        }

        private void Update()
        {
            if (DevPanel.BlocksControls)
                return;
            if (!InPage)
            {
                int previous = main.Row;
                main.Update();
                if (main.Row != previous)
                {
                    reviewingOffers = false;
                    message = null;
                    page.Row = 0;
                    Rebuild();
                }
                return;
            }

            if (FrontEnd.Back)
            {
                if (reviewingOffers)
                {
                    reviewingOffers = false;
                    page.Row = 0;
                }
                else
                    InPage = false;
                Rebuild();
                return;
            }
            int before = page.Row;
            if (page.Update() || page.Row != before)
                Rebuild();
        }

        private void Launch(Action start)
        {
            lastPage = Current;
            returnToPage = true;
            start();
        }

        private void Rebuild()
        {
            if (Instance != this)
                return;
            page.Clear();
            switch (Current)
            {
                case Page.Career: BuildCareer(); break;
                case Page.QuickRace: BuildRace(arcade: true); break;
                case Page.TimeTrial: BuildRace(arcade: false); break;
                case Page.FreeRoam: BuildFreeRoam(); break;
                case Page.Garage: BuildGarage(); break;
            }
            page.Clamp();
        }

        // ---------- Race setup ----------

        private static GroundLayout Layout => GroundLayout.Get(TitanHub.GroundCourseIndex);
        private static int Laps => Layout.Closed ? TitanHub.GroundLaps : 1;
        private const string GroundRace = TrialCourses.GroundRace;

        private static void CycleCourse(int direction) =>
            TitanHub.GroundCourseIndex = GroundLayout.Step(TitanHub.GroundCourseIndex, direction);

        private static void CycleLaps(int direction)
        {
            int[] choices = TitanHub.GroundLapChoices;
            int index = Mathf.Max(0, Array.IndexOf(choices, TitanHub.GroundLaps));
            TitanHub.GroundLaps = choices[(index + direction + choices.Length) % choices.Length];
        }

        private static List<Vehicle> OwnedCars()
        {
            var owned = new List<Vehicle>();
            foreach (Vehicle vehicle in VehicleCatalog.For(Discipline.Ground))
                if (CareerProfile.Current.IsOwned(vehicle))
                    owned.Add(vehicle);
            return owned;
        }

        private static void CycleCar(int direction)
        {
            CareerProfile profile = CareerProfile.Current;
            List<Vehicle> owned = OwnedCars();
            int index = owned.FindIndex(vehicle => vehicle.Id == profile.SelectedVehicle(Discipline.Ground).Id);
            profile.Select(owned[(index + direction + owned.Count) % owned.Count]);
        }

        private static Vehicle Car => CareerProfile.Current.SelectedVehicle(Discipline.Ground);
        private static string CarLabel => TitanHub.GroundMotorcycle ? MotorcycleDriving.Name : Car.Name;
        private static string ClassLabel => TitanHub.GroundMotorcycle ? "Motorcycle" : Car.ClassName ?? "Sports";

        private void BuildRace(bool arcade)
        {
            GroundLayout layout = Layout;
            page.Add(arcade ? "Start race" : "Start time trial", () =>
                Launch(() => RaceLaunch.Load(GroundRace, arcade ? RaceMode.Arcade : RaceMode.TimeTrial)));
            page.Add("Circuit", value: layout.Name, change: CycleCourse);
            page.Add("Laps", value: layout.Closed ? TitanHub.GroundLaps.ToString() : "Point to point", change: CycleLaps,
                enabled: layout.Closed);
            page.Add("Vehicle", value: TitanHub.GroundMotorcycle ? "Motorcycle" : "Car",
                change: _ => TitanHub.GroundMotorcycle = !TitanHub.GroundMotorcycle);
            if (!TitanHub.GroundMotorcycle)
                page.Add("Car", value: Car.Name, change: CycleCar);
            if (arcade)
            {
                ArcadeDifficulty difficulty = RaceLaunch.DifficultyFor(GroundRace);
                page.Add("AI pace", value: difficulty.ToString(), change: direction =>
                    RaceLaunch.SetDifficulty(GroundRace, (ArcadeDifficulty)(((int)difficulty + direction + 3) % 3)));
            }
            bool sky = (layout.Dome || layout.Offroad) && !layout.Enclosed;
            page.Add("Sky", value: layout.Enclosed ? "Indoors" : sky ? TitanHub.GroundNight ? "Night" : "Day" : "Open sky",
                change: _ => TitanHub.ToggleGroundSky(), enabled: sky);
            string record = layout.RecordId(TitanHub.GroundMotorcycle, Laps);
            personalBest = new TrialRecordStore(record, TrialVerification.Folder).Read();
        }

        private void DrawRaceInfo(float x, float y, float w, bool arcade)
        {
            GroundLayout layout = Layout;
            FrontEnd.Heading(x, y, w, layout.Name.ToUpperInvariant(), 22);
            string format = layout.Closed ? $"{TitanHub.GroundLaps} LAPS" : "POINT TO POINT";
            FrontEnd.Line(x, y + 38, w, arcade ? $"ARCADE RACE  /  {format}" : $"SOLO  /  {format}", 17, RetroConsole.Amber);
            Paragraph(x, y + 70, w, layout.Description);
            FrontEnd.Line(x, y + 160, w, "VEHICLE", 14, RetroConsole.Amber);
            FrontEnd.Line(x, y + 182, w, $"{CarLabel}  /  {ClassLabel}", 17);
            if (arcade)
            {
                FrontEnd.Line(x, y + 222, w, "AI PACE", 14, RetroConsole.Amber);
                FrontEnd.Line(x, y + 244, w, RaceLaunch.DifficultyFor(GroundRace).ToString(), 17);
            }
            FrontEnd.Line(x, y + 284, w, "PERSONAL BEST", 14, RetroConsole.Amber);
            FrontEnd.Line(x, y + 306, w, personalBest == null ? "No time set yet" : TimeText(personalBest.OfficialTime), 22);
        }

        private void BuildFreeRoam()
        {
            page.Add("Drive Vesper Dome", () => Launch(() => RaceLaunch.Load(TrialCourses.VesperDome, RaceMode.TimeTrial)));
            page.Add("Vehicle", value: TitanHub.GroundMotorcycle ? "Motorcycle" : "Car",
                change: _ => TitanHub.GroundMotorcycle = !TitanHub.GroundMotorcycle);
            if (!TitanHub.GroundMotorcycle)
                page.Add("Car", value: Car.Name, change: CycleCar);
        }

        private static void DrawFreeRoamInfo(float x, float y, float w)
        {
            FrontEnd.Heading(x, y, w, VesperCity.Name.ToUpperInvariant(), 22);
            FrontEnd.Line(x, y + 38, w, "FREE ROAM  /  TITAN DOME CITY", 17, RetroConsole.Amber);
            Paragraph(x, y + 70, w, "Five districts connected by streets and elevated freeways. No timer and no rivals.");
            FrontEnd.Line(x, y + 160, w, "VEHICLE", 14, RetroConsole.Amber);
            FrontEnd.Line(x, y + 182, w, $"{CarLabel}  /  {ClassLabel}", 17);
            FrontEnd.Line(x, y + 222, w, "Pause > Restart returns you to the plaza.", 15);
        }

        // ---------- Garage ----------

        private void BuildGarage()
        {
            CareerProfile profile = CareerProfile.Current;
            page.Add("Drive", value: TitanHub.GroundMotorcycle ? "Motorcycle" : "Car",
                change: _ => TitanHub.GroundMotorcycle = !TitanHub.GroundMotorcycle);
            foreach (Vehicle vehicle in VehicleCatalog.For(Discipline.Ground))
            {
                Vehicle car = vehicle;
                if (profile.IsOwned(car))
                {
                    bool selected = profile.SelectedVehicle(Discipline.Ground).Id == car.Id;
                    page.Add(car.Name, () => profile.Select(car), selected ? "Selected" : "Select");
                }
                else if (profile.CareerLevel < car.RequiredLevel)
                    page.Add(car.Name, null, $"Level {car.RequiredLevel}", enabled: false);
                else
                {
                    bool canBuy = profile.CanBuy(car);
                    page.Add(car.Name, () => profile.Buy(car), canBuy ? $"Buy {car.Cost:N0} CR" : $"Need {car.Cost:N0} CR",
                        enabled: canBuy);
                }
            }
            page.Add("Name", value: profile.competitorName, change: profile.CycleName);
            page.Add("Number", value: $"#{profile.number:00}", change: profile.CycleNumber);
            page.Add("Colour", value: CareerProfile.Palette[profile.colorIndex].Name, change: profile.CycleColour);
        }

        private void DrawGarageInfo(float x, float y, float w)
        {
            CareerProfile profile = CareerProfile.Current;
            Vehicle shown = null;
            if (InPage && page.Current != null)
                foreach (Vehicle vehicle in VehicleCatalog.For(Discipline.Ground))
                    if (vehicle.Name == page.Current.Label)
                        shown = vehicle;
            if (shown != null)
            {
                FrontEnd.Heading(x, y, w, shown.Name.ToUpperInvariant(), 20);
                RetroConsole.Fill(new Rect(x, y + 40, 46, 22), shown.Paint);
                FrontEnd.Line(x + 58, y + 38, w - 58, $"{shown.ClassName ?? "Sports"} class  /  RWD", 17, RetroConsole.Amber);
                string price = profile.IsOwned(shown) ? "Owned" : $"{shown.Cost:N0} CR  /  career level {shown.RequiredLevel}";
                FrontEnd.Line(x, y + 80, w, price, 17);
                FrontEnd.Line(x, y + 112, w, $"You have {profile.credits:N0} CR", 16);
                return;
            }
            FrontEnd.Heading(x, y, w, $"{profile.competitorName.ToUpperInvariant()}  #{profile.number:00}", 20);
            RetroConsole.Fill(new Rect(x, y + 40, 46, 22), CareerProfile.Palette[profile.colorIndex].Value);
            FrontEnd.Line(x + 58, y + 38, w - 58, $"Career level {profile.CareerLevel}", 17, RetroConsole.Amber);
            FrontEnd.Line(x, y + 80, w, $"{profile.credits:N0} credits", 17);
            FrontEnd.Line(x, y + 108, w, $"{profile.races:N0} races   /   {profile.wins:N0} wins", 17);
            FrontEnd.Line(x, y + 136, w, $"Ground level {profile.DisciplineLevel(Discipline.Ground)}", 17);
            FrontEnd.Line(x, y + 164, w, $"Ground titles {profile.SeasonTitles(ChampionshipKind.Ground)}", 17);
            FrontEnd.Line(x, y + 210, w, "DRIVING", 14, RetroConsole.Amber);
            FrontEnd.Line(x, y + 232, w, $"{CarLabel}  /  {ClassLabel}", 17);
        }

        // ---------- Career (Ground championship) ----------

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
                message = saved ? null : "The season changed. Review it and try again.";
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                message = "The championship could not be saved. Try again.";
                Debug.LogWarning(error.Message);
            }
        }

        private void BuildCareer()
        {
            if (season == null)
            {
                reviewingOffers = false;
                page.Add("Reload championship", Reload);
                return;
            }
            if (season.Closed)
            {
                reviewingOffers = false;
                page.Add("Start a new season", () => Change(save =>
                {
                    if (!save.Closed) return false;
                    save.StartNext();
                    return true;
                }));
                return;
            }
            if (reviewingOffers)
            {
                BuildOffers();
                return;
            }
            if (season.committed)
            {
                page.Add($"Resume round {season.round + 1}", LaunchSeason);
                if (season.AcceptedOffer != null)
                    AddOffersRow();
                return;
            }

            page.Add(season.IsFinal ? "Enter the final round" : $"Enter round {season.round + 1}", LaunchSeason);
            if (season.round == 0)
                page.Add("Sponsor", value: SponsorName(season.sponsor), change: _ => Change(save =>
                {
                    if (save.committed || save.round != 0) return false;
                    save.sponsor = 1 - save.sponsor;
                    return true;
                }));
            AddOffersRow();
            if (season.CanSelectLength)
            {
                int expectedId = season.id;
                int expectedLength = season.seasonLength;
                page.Add("Season length", value: $"{SeasonLengths.Label(season.seasonLength)}  {season.seasonLength}",
                    change: _ => Change(save => save.id == expectedId && save.seasonLength == expectedLength &&
                        save.SelectLength(SeasonLengths.Next(expectedLength))));
            }
        }

        private void AddOffersRow()
        {
            SeasonOffers.Offer accepted = season.AcceptedOffer;
            string value = accepted != null ? accepted.Label : season.offerSkipped ? "Skipped" : "Review";
            page.Add("Round offer", () =>
            {
                reviewingOffers = true;
                page.Row = 0;
            }, value).Opens = true;
        }

        private void BuildOffers()
        {
            roundOffers = Array.Empty<SeasonOffers.Offer>();
            SeasonOffers.Offer accepted = season.AcceptedOffer;
            if (accepted != null)
            {
                page.Add("Back to the season", () => reviewingOffers = false);
                return;
            }
            if (season.offerSkipped || season.committed)
            {
                page.Add("Back to the season", () => reviewingOffers = false);
                return;
            }
            int expectedSeason = season.id;
            int expectedRound = season.round;
            void Choose(int offerId)
            {
                Change(save => save.id == expectedSeason && save.round == expectedRound && save.ChooseOffer(offerId));
                if (message == null)
                {
                    reviewingOffers = false;
                    page.Row = 0;
                }
            }
            roundOffers = season.RoundOffers;
            foreach (SeasonOffers.Offer offer in roundOffers)
            {
                int id = offer.Id;
                page.Add(offer.Label, () => Choose(id), "Accept");
            }
            page.Add("Skip this round's offers", () => Choose(SeasonOffers.NoOffer));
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
                int route = season.schedule[expectedRound];
                Change(save =>
                {
                    if (save.id != expectedSeason || save.round != expectedRound || save.committed || save.Closed ||
                        save.seasonLength != expectedLength || !save.HasSchedule || save.schedule[expectedRound] != route)
                        return false;
                    save.route = route;
                    save.branch = false;
                    save.committed = true;
                    return true;
                });
                if (message != null)
                    return;
            }
            TitanSeason entry = season;
            Launch(() => new GroundSeasonEvent(entry).Launch(ArcadeDifficulty.Normal));
        }

        private static string SponsorName(int sponsor) => sponsor == 0 ? "Shoreline Survey" : "Titan Relay";

        private void DrawCareerInfo(float x, float y, float w)
        {
            if (season == null)
            {
                FrontEnd.Heading(x, y, w, "CHAMPIONSHIP", 20);
                Paragraph(x, y + 40, w, message ?? "The championship save could not be read.");
                return;
            }
            if (reviewingOffers && InPage)
            {
                FrontEnd.Heading(x, y, w, season.IsFinal ? "FINAL ROUND OFFERS" : $"ROUND {season.round + 1} OFFERS", 20);
                SeasonOffers.Offer accepted = season.AcceptedOffer;
                if (accepted != null)
                    Paragraph(x, y + 40, w, accepted.Description);
                else
                    for (int i = 0; i < roundOffers.Length; i++)
                    {
                        FrontEnd.Line(x, y + 40 + i * 74, w, roundOffers[i].Label, 17, RetroConsole.Amber);
                        Paragraph(x, y + 64 + i * 74, w, roundOffers[i].Description, 2);
                    }
                return;
            }

            bool closed = season.Closed;
            string header = closed ? season.WonTitle ? "CHAMPION" : "SEASON COMPLETE" :
                season.IsFinal ? "FINAL ROUND" : $"ROUND {season.round + 1} OF {season.results.Length}";
            FrontEnd.Heading(x, y, w, header, 20);
            FrontEnd.Line(x, y + 34, w, $"{season.credits} CR   /   {season.reputation} rep   /   {season.titles} titles", 15);
            FrontEnd.Line(x, y + 58, w, $"{CarLabel}  /  {ClassLabel}", 15, RetroConsole.Amber);
            if (!closed)
            {
                int index = season.committed ? season.route : season.schedule[season.round];
                RaceEvent race = RaceEvent.Find(Discipline.Ground, GroundSeasonEvent.Courses[index].CourseIndex);
                FrontEnd.Line(x, y + 88, w, race.Laps > 1 ? $"{race.Name}  /  {race.Laps} laps" : race.Name, 17);
                FrontEnd.Line(x, y + 112, w, season.sponsor == 0 ? "Sponsor: clean finish +85 CR" : "Sponsor: podium +110 CR", 15);
            }
            else if (season.payoutCredits > 0)
                FrontEnd.Line(x, y + 88, w, $"SEASON PAYOUT  +{season.payoutCredits:N0} CR  +{season.payoutXp:N0} XP", 16,
                    RetroConsole.Amber);

            FrontEnd.Line(x, y + 146, w, "STANDINGS", 14, RetroConsole.Amber);
            if (season.HasLineup)
            {
                var standings = TitanResult.Standings(season.results, rivalIds: season.Lineup);
                for (int i = 0; i < standings.Length && i < 6; i++)
                {
                    var standing = standings[i];
                    FrontEnd.Line(x, y + 170 + i * 23, w, $"{i + 1}   {ArcadeRace.Names[standing.Pilot],-5}   {standing.Points,2} pts", 16,
                        standing.Pilot == 0 ? RetroConsole.Amber : RetroConsole.Ivory);
                }
            }
            else
                Paragraph(x, y + 170, w, string.Join("  /  ", Array.ConvertAll(season.Lineup, id => ArcadeRace.Names[id])));
            if (season.round > 0 && season.round <= season.results.Length)
            {
                TitanResult result = season.results[season.round - 1];
                FrontEnd.Line(x, y + 318, w, result.Player.finished ? $"Last race  P{result.Place + 1}   /   purse {result.basePurse}" :
                    "Last race  DNF", 15);
            }
        }

        // ---------- Drawing ----------

        private static void Paragraph(float x, float y, float w, string text, int maxLines = 3)
        {
            if (string.IsNullOrEmpty(text))
                return;
            // Word-wraps by an estimated character width so long descriptions stay readable.
            int perLine = Mathf.Max(12, Mathf.FloorToInt(w / 8.6f));
            string[] words = text.Split(' ');
            var line = new System.Text.StringBuilder();
            int lines = 0;
            foreach (string word in words)
            {
                if (line.Length > 0 && line.Length + 1 + word.Length > perLine)
                {
                    FrontEnd.Line(x, y + lines * 24, w, line.ToString(), 16);
                    line.Clear();
                    if (++lines >= maxLines)
                        return;
                }
                if (line.Length > 0)
                    line.Append(' ');
                line.Append(word);
            }
            if (line.Length > 0)
                FrontEnd.Line(x, y + lines * 24, w, line.ToString(), 16);
        }

        private void OnGUI()
        {
            float scale = Mathf.Min(Screen.width / 1100f, Screen.height / 650f);
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
            float width = Screen.width / scale;
            float height = Screen.height / scale;
            RetroConsole.Fill(new Rect(0, 0, width, height), FrontEnd.Ink);
            if (PauseMenu.IsOpen)
                return;

            float x = (width - 1010f) * .5f;
            float y = (height - 600f) * .5f;

            // Header: game title, discipline, competitor card.
            Title(new Rect(x, y, 640, 50), GameProfile.Title.ToUpperInvariant(), 38, RetroConsole.Ivory);
            Label(new Rect(x + 2, y + 52, 640, 24), "GROUND RACING   /   TITAN", 17, RetroConsole.Amber);
            CareerProfile profile = CareerProfile.Current;
            var card = new Rect(x + 680, y + 4, 330, 66);
            RetroConsole.Panel(card);
            RetroConsole.Fill(new Rect(card.x + 14, card.y + 16, 8, 34), CareerProfile.Palette[profile.colorIndex].Value);
            Label(new Rect(card.x + 32, card.y + 8, 290, 26), $"{profile.competitorName.ToUpperInvariant()}  #{profile.number:00}", 18,
                RetroConsole.Ivory);
            Label(new Rect(card.x + 32, card.y + 34, 290, 24), $"LEVEL {profile.CareerLevel}   /   {profile.credits:N0} CR", 16,
                RetroConsole.Amber);
            RetroConsole.Fill(new Rect(x, y + 86, 1010, 2), RetroConsole.Amber);

            // Left: modes.
            float top = y + 108;
            if (!DevPanel.BlocksControls && main.Draw(x, top, 290, 46, 56, !InPage, 21))
                Rebuild();
            if (InPage && !DevPanel.BlocksControls)
            {
                // Clicking a mode while inside a page returns to the mode list first.
                for (int i = 0; i < Entries.Length; i++)
                    if (GUI.Button(new Rect(x, top + i * 56, 290, 46), GUIContent.none, GUIStyle.none))
                    {
                        InPage = false;
                        reviewingOffers = false;
                        main.Row = i;
                        Rebuild();
                    }
            }

            // Right: the selected mode's page.
            var panel = new Rect(x + 312, top, 698, 430);
            RetroConsole.Panel(panel, strong: InPage);
            DrawPage(panel);

            RetroConsole.Fill(new Rect(x, y + 556, 1010, 1), FrontEnd.Edge);
            string prompts = InPage ? FrontEnd.Prompts(page: true) : FrontEnd.Prompts(page: false).Replace(FrontEnd.UsingPad ?
                "     CIRCLE  BACK" : "     ESC  BACK", "");
            prompts += FrontEnd.UsingPad ? "     OPTIONS  SETTINGS" : "     F1  SETTINGS";
            Label(new Rect(x, y + 564, 1010, 26), prompts, 15, RetroConsole.Ivory);
            RetroConsole.DrawScanlines(new Rect(0, 0, width, height));
        }

        private void DrawPage(Rect panel)
        {
            float x = panel.x + 20;
            float y = panel.y + 18;
            var entry = Entries[main.Row];
            if (entry.Page is Page.Options or Page.Quit)
            {
                FrontEnd.Heading(x, y, panel.width - 40, entry.Label.ToUpperInvariant(), 24);
                Paragraph(x, y + 46, panel.width - 40, entry.Blurb);
                FrontEnd.Line(x, y + 130, panel.width - 40, FrontEnd.UsingPad ? "Press Cross to open." : "Press Enter to open.", 16,
                    RetroConsole.Amber);
                return;
            }

            const float rowsWidth = 330f;
            bool clicked = !DevPanel.BlocksControls && page.Draw(x, y, rowsWidth, 40, 47, InPage, 17);
            if (clicked)
                Rebuild();
            float infoX = x + rowsWidth + 24;
            float infoW = panel.xMax - 20 - infoX;
            RetroConsole.Fill(new Rect(infoX - 13, y, 1, panel.height - 36), FrontEnd.Edge);
            switch (entry.Page)
            {
                case Page.Career: DrawCareerInfo(infoX, y, infoW); break;
                case Page.QuickRace: DrawRaceInfo(infoX, y, infoW, arcade: true); break;
                case Page.TimeTrial: DrawRaceInfo(infoX, y, infoW, arcade: false); break;
                case Page.FreeRoam: DrawFreeRoamInfo(infoX, y, infoW); break;
                case Page.Garage: DrawGarageInfo(infoX, y, infoW); break;
            }

            float footY = panel.yMax - 44;
            if (message != null)
                Label(new Rect(x, footY, panel.width - 40, 26), message, 15, FrontEnd.Warning);
            else if (!InPage)
                Paragraph(x, footY - 22, rowsWidth, entry.Blurb, 2);
        }
    }
}
