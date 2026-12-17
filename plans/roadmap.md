# RingRunners OSR: Roadmap and Short-Term Build Plan

Version 1 | 2026-12-17 | Planning only, no game code changed

Sources: the current repo (`main` after PR #1, ~68 C# files, ~20k lines) and the vision package `RingRunners_OSR_Handoff_v0.5.zip`. The package is a working doc, not a bible: this plan keeps what helps the game and parks the rest.

---

## 1. Where the game is today

The game is further along than the vision package assumes. It already has four distinct handling models, which is the package's core idea.

| Discipline (vision term) | What exists now | Courses | Rivals | Modes |
|---|---|---|---|---|
| **Atmospheric** (menu: "Titan") | TR-7 rotorcraft, rotor or wing build, heat, terrain clearance | Blackshore Run, 5 Titan routes (Amber Dunes, Mirror Basin, Basalt Stair, Whitefrost Expanse, Razorback Canyons), 5 lap circuits | Yes | Time trial + ghosts, Arcade, championship, 3-race cup, modified trials |
| **Orbital** (menu: "Saturn's rings") | R-47 shuttle, separate nose and velocity, tug and vernier options, propellant, debris | Red Meridian Sprint, 5 ring routes (incl. "Cassini Crossing"), 5 lap circuits | Yes | Same as above |
| **Anti-Grav** (menu: "Antigravity") | BW-01 Harbor Skimmer hover craft | Breakwater Circuit, Kestrel Transfer Loop, Switchyard Cut | Yes | Time trial, Arcade |
| **Ground** | CR-04 Club Racer (RWD car), MR-12 motorcycle, rollover handling | Copper Ridge Run; Vesper Dome city free roam | **No** | Time trial, free roam |

Also built: 5-round championship with schedule draw, credits, wear, service, sponsors, reputation-gated parts, a qualifying final and a combined Titan + orbital championship; rival tactics and recovery; impacts and breakup; haptics; controller tuning; retro CRT-style IMGUI menus and HUD; dev panel; command-line smoke tests for most modes.

**Technical shape:** Unity 6000.7, built-in pipeline, everything generated in code (scenes are empty shells). Content (courses, craft, prices) is hard-coded in C#. UI is IMGUI. Saves cover settings, trial records and the current season only. There is no persistent player profile, career level, XP or vehicle collection yet.

## 2. How the vision maps to the game

**Keep (fits and helps now)**
- Four disciplines with distinct handling. Already true; protect it.
- OSR as the sanctioning body with four commissions; discipline terms Ground / Anti-Grav / Atmospheric / Orbital.
- Classifications kept separate: performance class E-S, prestige tier T0-T4, race format, game mode. Cheap to add as data now, saves rework later.
- Modes: single race, time trial, short cup (3-5), roguelite season (6-15). The existing championship and cup are early versions of these.
- Progression spine from RR-PRO-001: one avatar, career level + four discipline levels, career credits; levels unlock content, never raw stats.
- Season build ideas (temporary parts, sponsors, wear, service) grow out of the existing `TitanSeason`.
- Titan locations as venue identities: Huygens City, Kraken Harbour, Shangri-La, Hyperion, Tsiolkovsky Port, Cassini Station, Crius Yards, Ringward Complex.
- Approved orbital HUD direction (one left panel for race + standings, shuttle info bottom right, no options gear).
- UI colour palette and CRT treatment; it matches the current RetroConsole look.

**Adapt**
- Existing craft are renamed to first-wave catalog models (decided 2026-12-17). Proposed mapping: TR-7 -> Stratos S-4 Kestrel (Atmospheric, Light Gate Racer); R-47 -> Crius U-12 Dockhand (Orbital, Utility Shuttle); BW-01 Harbor Skimmer -> Van Rijn VR-80 Skimmer (Anti-Grav, Production Repulsor); CR-04 Club Racer -> Vanden V-240 Club (Ground, Street & Club). MR-12 motorcycle stays as one of several Ground vehicle types (no catalog match yet).
- Existing courses get venues: Titan routes sit under Shangri-La / Kraken Harbour; ring routes under Cassini / Ringward; Vesper Dome becomes the seed of a Huygens City street circuit (vision's "Huygens Metroplex").
- "Cassini Crossing" vs "Cassini Cross": change display names only; keep record and save IDs so best times survive.
- Course and vehicle catalogs (40 vehicles, 36 courses): a menu to pick from, not a quota.

**Park (not now, maybe later)**
- Earth introduction (Dead Mile, Rustbelt, The Last Mile, relocation). Mack's focus is Titan and Saturn orbit, so the career starts on arrival in Huygens. Earth can come back later as a short optional prologue. *(Decided 2026-12-17: start on Titan.)*
- Full Career Home with World, Legacy, OSSN news, broadcast presentation.
- Active abilities, rotating market, Development Points, sponsor catalogue of 49 brands, team/competitor rosters as characters.
- Outer System Grand Tour.
- USR art pass, portraits, liveries, final logo. Look and sound come after systems settle.
- Motorcycle stays as one Ground vehicle type among several. Vesper Dome stays as the placeholder for Huygens City (free roam and street circuits) until Huygens is built.

**Drop**
- Mars (from the old Burn Window brief); the package and Mack both put the game at Titan and Saturn.
- Tabletop RepRacer rules and Future History restrictions (the package says these are reference only).

## 3. Overall roadmap

Each phase ends with a playable build and a short test guide. Phases are ordered by what unblocks the next one; sizes are rough.

### Phase 0: Foundations (now, small)
- Make `E:\BurnWindow` a real git clone so PC and GitHub stay in sync.
- Reusable script that runs every smoke test and reports pass/fail.
- Baseline playtest notes for each discipline: what feels good, what doesn't.

### Phase 1: Four-discipline race slice (next)
Goal: every discipline can run a proper race against rivals, under one shared event setup.
- One shared **race event definition** (discipline, class, tier, format, course, laps, rivals, rewards) that all menus read. Wraps today's courses; no handling changes.
- **Ground AI rivals** on Copper Ridge, so Ground has Arcade races like the others.
- Vision terms in the menus (Atmospheric / Orbital / Anti-Grav / Ground), venue names on courses.
- Approved orbital HUD layout, plus the clipping and gate-count fixes noted in the package.

### Phase 2: Career spine
Goal: playing anything moves a persistent career forward.
- Competitor profile: name, number, colours; career level, four discipline levels, career credits; saved.
- Single races and cups pay credits and XP; events unlock by level and tier.
- Small garage: owned vehicles per discipline, buy with credits, stock or saved setup.
- Menu reorganised into a simple Career Home: Race, Garage, Seasons, Competitor (the rest later).
- Titan arrival flow: pick a first discipline and a supplied qualifying vehicle.

### Phase 3: Seasons (roguelite)
Goal: the existing championship becomes the RR-PRO-001 season.
- Season entry with your own or a supplied vehicle; temporary build that never touches the permanent one.
- Season credits, between-race service and offers (sponsor, workshop, manufacturer trial), parts with trade-offs.
- Season lengths Sprint 6 / Standard 10; Grand 15 later.
- Season settlement pays career credits and XP; small persistent season rewards.
- Season versions for all four disciplines (today: Atmospheric, Orbital, combined).

### Phase 4: Content waves (Titan and Saturn)
> **Update 2026-12-17:** content now goes one discipline at a time (feel -> models -> tracks -> cups/seasons), Ground first. See [ground-roadmap.md](ground-roadmap.md).

- Second vehicle per discipline from the first-wave list, then a third.
- First-wave courses that fit the existing generators: Terminal Approach, Platform Slalom, Dune Skimmer (Atmospheric); Cassini Cross, Crius Shipwrights Circuit, Ringward Passage (Orbital); Velocity Centre, Hyperion Test Circuit, Trans-Titan Express (Anti-Grav); Commonwealth Grand Circuit, Foundry Circuit, Dunehammer (Ground).
- Move content into data files so new courses and vehicles need little code.
- Rival names and teams from the competitor catalog.

### Phase 5: Presentation
- Decide UI tech for the long term (IMGUI is fine for now; UI Toolkit later).
- Art pass to the USR style, liveries, sponsor graphics, audio, broadcast-style race intro and results.

### Later
- Earth prologue (if wanted), active abilities, Grand Tour, Saturn stations as hubs, more venues.

## 4. Short-term build plan (Phase 0 + Phase 1)

Per working rules: one pending-changes list tagged by area, built together on Mack's "go", with a test guide. Each item is a focused branch and PR from current `main`.

| # | Area | Change | Why | Size |
|---|---|---|---|---|
| 1 | Repo | Turn `E:\BurnWindow` into a git clone of RingRunners.OSR (Mack follows numbered steps; nothing in the game changes) | PC edits and GitHub drift apart otherwise | S |
| 2 | Tests | `tools/run-smoke-tests` script: runs every `-*-smoke` flag on a build, prints a pass/fail table | Reusable check before each merge | S |
| 3 | Playtest | Baseline notes per discipline from Mack's playtest (short form to fill in) | Sets what to protect and what to fix | S |
| 4 | Menus | Vision terms: Atmospheric, Orbital, Anti-Grav, Ground; "Cassini Crossing" -> "Cassini Cross"; craft renamed to catalog models (see section 2). Record IDs may change (save compatibility not needed) | One vocabulary everywhere | S |
| 5 | Events | `RaceEvent` definition + catalog wrapping all current courses (discipline, class E-S, tier T0-T4, format, laps, venue); hub reads it | Base for career, seasons and content | M |
| 6 | Ground | AI rivals on Copper Ridge using the existing `IArcadeRival` pattern; Arcade race mode for Ground | Ground is the only discipline with no racing | M |
| 7 | HUD | Orbital HUD: one left panel (race + standings), shuttle info bottom right, remove gear, fix clipping and gate count | Already approved direction | S |
| 8a | Saves | "Delete all saves" in the main menu (exists today only inside the dev panel) | Requested by Mack for the next build | S |
| 8 | Career | Competitor profile v0 (name, number, colours, career level, 4 discipline XP, credits), saved; races award XP and credits; shown in hub header | First step of the career spine | M |

**Order:** 1, 2, 3 first (no gameplay change), then 4 and 7 (small), then 5, then 6 and 8 (both build on 5).

**Done when:** a build where all four disciplines offer time trial and Arcade race against rivals, menus use the new terms, the orbital HUD matches the approved layout, and finishing any race adds XP and credits to a saved profile. All smoke tests pass. Test guide ships with the build.

## 5. Open questions for Mack

1. ~~Earth introduction~~ **Decided:** career starts on Titan; Earth parked as a possible later prologue.
2. **Decided:** keep the motorcycle as one of several Ground vehicle types.
3. **Decided:** Vesper Dome is the placeholder for Huygens City free roam and street circuits until Huygens is built.
4. **Decided:** rename the craft to catalog models (mapping in section 2; Mack can adjust).

## 6. Risks
- All content is in code: every new course or vehicle costs programming until item 5 and Phase 4 move content to data.
- IMGUI menus will get crowded as career screens arrive; fine through Phase 2, revisit in Phase 5.
- Save compatibility is not a concern for now (Mack, 2026-12-17); old saves can be wiped with Delete all saves.
