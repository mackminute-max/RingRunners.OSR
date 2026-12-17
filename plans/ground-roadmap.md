# Ground Discipline: Roadmap and Short-Term Build Plan

Version 1 | 2026-12-17 | Planning only, no game code changed

Mack's direction (2026-12-17): work on **one discipline at a time**, in four stages:
1. Lock in the driving/piloting physics and feel.
2. Replace grey-box shapes with basic models.
3. Build a catalog of tracks and sub-disciplines (for Ground: Street, Track and Offroad).
4. Build out and fill in cups and seasons.

**Ground goes first.** Atmospheric, Orbital and Anti-Grav are frozen while Ground is worked: no new features, but every build still runs their smoke tests so nothing breaks. This plan sits under the overall roadmap in [roadmap.md](roadmap.md); the four stages below replace "Phase 4 content waves" for Ground.

---

## 1. Ground today

| Area | What exists | Notes |
|---|---|---|
| Car physics | `GroundDriving.cs`: rigid body, 4 raycast wheels with springs, anti-roll, own tire model (slip angle, combined grip limit, load sensitivity), 6-speed auto, RWD, handbrake | Solid base. All numbers are hard-coded constants in one class, so every vehicle drives the same |
| Bike physics | `MotorcycleDriving.cs` (MR-12 Road Sport): lean, rider weight, tuck, falls | Separate model, same interface |
| Tuning | Dev panel `GroundTuning`: 10 global multipliers (steering, response, grip, brakes, power, deadzones, low/high speed turning) | Global, not per vehicle; no presets |
| Vehicles | Vanden V-240 Club (CR-04 renamed), Vanden V-310 Sport (garage), MR-12 bike | V-310 is the same physics with a different colour |
| Surfaces | Copper Ridge: asphalt 1.37, shoulder 0.81, runoff 0.62. Vesper: sidewalk 1.16 | Grip only; no rolling drag, sound or vibration per surface |
| Courses | Copper Ridge Run (mountain road, point-to-point); Vesper Dome city (free roam, placeholder for Huygens City) | One race course |
| Racing | Time trial + ghost, Arcade vs 3 rivals (`GroundRival`), Ground season (repeats Copper Ridge, in progress on another thread) | |
| Look | All geometry built in code (boxes, cylinders) | Grey box |
| Gravity | Unity default Earth gravity (9.81) | Canon says Titan surface racing "respects low Titan gravity (1.35 m/s²), subject to playable tuning". Open question below |
| Tests | `-copper-ridge-smoke`, `-copper-ridge-roll-smoke`, `-copper-ridge-bike-smoke`, `-copper-ridge-arcade-smoke`, `-vesper-city-smoke`, `-vesper-bike-smoke` | Check that things run, not how they feel |

---

## 2. Roadmap: four stages

Each stage ends with a **playtest checkpoint** where Mack drives the build and signs off. Physics feel can only be judged by playing, so no stage is "done" on tests alone.

### Stage G1: Feel lock (driving physics and feel)
Goal: driving a Ground car is fun on its own, before any content is added.
- Move every handling number into a **per-vehicle handling profile** (data, not code), so different cars can really drive differently.
- A **proving ground**: skidpad, slalom, braking strip, bumps, dirt patch and a jump, for fast tuning without running a full lap.
- **Live tuning and telemetry** in the dev panel: edit the profile while driving, save presets, see tire slip, load, g-meter and speed trace.
- **Handling metrics test**: a bot measures 0-100 km/h, 100-0 braking distance, top speed, skidpad grip and a scripted Copper Ridge lap. Once feel is locked, these numbers become a regression guard so later work cannot quietly change how the car drives.
- **Input and assists**: steering curves per device (pad, keyboard, wheel later), keyboard smoothing, optional traction control / ABS / stability at Off, Low, High.
- **Camera**: chase cam lag, height, look-ahead into corners, speed FOV; a bumper or hood cam.
- **Feedback**: skid marks, dust/spray by surface, rumble by tire slip, simple tire squeal (placeholder sound is fine; full audio comes later).
- **Surfaces** as one shared table: asphalt, curb, grass, gravel, dirt, each with grip, rolling drag and vibration.
- **Gravity / Titan feel** (see open question 2).
- Rivals drive with the same profiles, so the AI is re-checked after every tuning pass.
- Order: Club car on tarmac first -> a first Rally/offroad preset on the proving-ground dirt -> MR-12 bike with the same tools.

**Exit:** Mack signs off "Ground Feel v1" for the club car and the bike; metric baselines are saved; all smoke tests pass.

### Stage G2: Basic models (out of grey box)
Goal: Ground looks like cars on a race track, in simple low-poly form.
- Split each vehicle into **physics body** (unchanged) and **visual model** (swappable), with wheel mount points read from the model.
- Vehicle models for the Ground first wave: Vanden V-240 Club, Bastion Hammerhead, Kuroda KX-4R (the three starter cars in the catalog), Vanden V-310 Sport, one rally car (Redline Outrider) and the MR-12 bike. Rivals get colour/livery variants.
- Track-side kit: barriers, tyre walls, curbs, fences, start gantry, grandstand, pit garages, signs, cones, a few Titan dome/industrial props.
- Source per working rules: **free/CC0 first, gathered for Mack's review before adopting.** Candidates: [Kenney Car Kit](https://kenney.nl/assets/car-kit) and [Kenney Racing Kit](https://www.kenney.nl/assets/racing-kit) (CC0), [Quaternius Lowpoly Cars](https://quaternius.itch.io/lowpoly-cars) (CC0). These are present-day cars, so they are stand-ins; the other path is simple custom models built to the catalog silhouettes (wedge, long hood, raised rally body). Final USR art style stays in Phase 5.
- Models go in `Assets/BurnWindow/Models/Ground/` (the first imported assets in a project that is all code today), with a license note per pack.

**Exit:** every Ground car, the bike and Copper Ridge use real models; playtest confirms the feel did not change (metrics test passes).

### Stage G3: Track catalog and sub-disciplines
Goal: a real choice of where and how to race on Ground.

| Sub-discipline | Character | Vehicle archetypes | First tracks (catalog names) |
|---|---|---|---|
| **Street** | Narrow, barriers close, 90° corners, mixed concrete and asphalt | Street & Club | Huygens Metroplex (grown from Vesper Dome streets), Cargo District Circuit (Tsiolkovsky Port) |
| **Track** (circuit) | Wide, curbs and runoff, fast sweepers and heavy braking zones | Street & Club, Touring, GT | Commonwealth Grand Circuit (Huygens, flagship), Foundry Circuit (New Rotterdam) |
| **Offroad** | Dirt, gravel and dunes, jumps, long suspension travel | Rally & Cross-Country, Heavy Utility | Dunehammer (Shangri-La), Refinery Coast Rally (Kraken Harbour, mixed surface) |

- Copper Ridge Run stays as a mountain road point-to-point; it can sit under Street (or a later "Road" group).
- **Track data files**: today a course is a list of points and bank angles inside `GroundCourse.cs`. Move that to data (spline points, width, bank, surface per section, barriers, gate positions) so a new track is a data file plus props, not new code. Reverse and short layouts double the catalog cheaply.
- Each track ships with: time trial + ghost, AI racing line for rivals, a smoke test, a venue and an E-S class.
- Offroad needs rally handling locked here (built on the G1 dirt preset) and terrain-style ground rather than a road ribbon.
- First wave: 6 new tracks (2 per sub-discipline), then grow toward the rest of the catalog (Steelworks Circuit, Surveyor's Run, Broken Coast-style point-to-points).

**Exit:** at least 2 tracks per sub-discipline, each raceable against rivals; Mack has played each one.

### Stage G4: Cups and seasons
Goal: a full Ground career ladder to play through.
- **Cups (3-5 races)** per sub-discipline and tier, e.g. Huygens Street Cup (T0), Foundry Trophy (T1 circuit), Dunehammer Rally Cup (T1 offroad).
- **Seasons**: Ground Sprint 6 and Standard 10 that mix sub-disciplines and venues instead of repeating Copper Ridge; Grand 15 later.
- **Named events** with their own trophies: Commonwealth Grand Prix, Steelworks 200, Shangri-La 500 (canon names).
- Ground-specific season offers: tires (street, slick, rally), suspension, gearing, cooling, weight.
- Rival field from the Ground entries in `competitors.json`, with vehicles matching each event's class.
- Event eligibility by Ground discipline level, tier (T0-T4) and class (E-S), using the existing `RaceEvent` catalog.

**Exit:** a new profile can go from first Ground race to a T2 season on Ground alone.

After G4, the same four stages repeat for the next discipline (order to be chosen by Mack).

---

## 3. Short-term build plan: Stage G1 (feel lock)

Per working rules: focused branches from current `main`, one pending-changes list tagged by area, built together on Mack's "go", each build with a short test guide. The other thread's Ground season work (season lengths, Copper Ridge repeat) merges first; this starts after it.

| # | Area | Change | Size |
|---|---|---|---|
| 1 | Physics | `GroundHandlingProfile`: move every constant from `GroundDriving` (mass, springs, dampers, anti-roll, tire curves, gearing, torque curve, brakes, drag) into a per-vehicle profile. Defaults equal today's numbers: **no behaviour change** | M |
| 2 | Tests | `-ground-handling-smoke`: bot measures 0-100, 100-0, top speed, skidpad g and a Copper Ridge lap; prints a table and writes a baseline file. Run before and after item 1 to prove nothing changed | M |
| 3 | Scene | Proving ground (reuses Vesper/Copper Ridge builders): skidpad, slalom, braking strip, bumps, curbs, gravel and dirt patches, a small jump. Reachable from the Ground menu and the dev panel | M |
| 4 | Dev panel | Live profile editing while driving; save/load presets; telemetry overlay (per-tire slip and load, g-meter, speed trace) | M |
| 5 | Presets | Three starting presets for the first playtest: **Current** (today), **Planted** (sim-lite leaning stable: more grip, gentler breakaway), **Lively** (sim-lite leaning loose: more weight transfer, rewards throttle control). Plus a gravity switch: Earth / Titan-tuned / real Titan | S |
| — | **Playtest PT1** | Mack drives the three presets on the proving ground and Copper Ridge with a short feedback form (turn-in, mid-corner grip, braking, slides, bumps, speed sense). Picks a direction | — |
| 6 | Surfaces | Shared surface table: asphalt, curb, grass, gravel, dirt, each with grip, rolling drag, vibration; Copper Ridge and Vesper use it | S |
| 7 | Input + assists | Steering curves per device, keyboard smoothing, traction control / ABS / stability (Off, Low, High) in options | M |
| 8 | Camera | Chase cam rework (lag, look-ahead, speed FOV, small surface shake) and a bumper cam | S |
| 9 | Feedback | Skid marks, dust by surface, rumble by slip, placeholder tire squeal | S |
| 10 | AI | Rivals use the chosen profile; retune pace so the Arcade race and season stay fair; `-copper-ridge-arcade-smoke` passes | S |
| — | **Playtest PT2** | Tuned car in the chosen direction with assists, camera and feedback. Mack lists what still feels wrong; one or two short tuning rounds | — |
| — | **Feel lock** | Mack signs off "Ground Feel v1" for the club car. Metrics saved as the regression baseline | — |
| 11 | Profiles | Distinct profiles for V-240 Club (balanced), V-310 Sport (more power), plus a first Rally preset for the dirt area | S |
| 12 | Bike | MR-12 gets a profile, the same live tuning and telemetry, and its own metrics test | M |
| — | **Playtest PT3** | Car line-up and bike. Sign-off closes Stage G1 | — |

**Order:** 1 and 2 together (refactor proven by the metrics test), then 3, 4, 5 -> PT1 -> 6 to 10 -> PT2 -> lock -> 11, 12 -> PT3.

**Done when:** Mack has signed off the club car and bike feel, each Ground vehicle has its own profile, the proving ground and telemetry exist for later tuning, the handling metrics test guards the locked feel, and all 32+ smoke tests pass.

**Codex fit:** items 3 (proving ground geometry), 8 (camera) and 9 (feedback effects) are well-bounded and good to hand to Codex as briefs; items 1, 2, 4 and the tuning rounds stay in the main thread because they need the playtest loop.

---

## 4. Open questions for Mack

1. ~~Feel target~~ **Decided 2026-12-17:** sim-lite with assists (weight transfer matters, brake before turning; optional traction control / ABS / stability). PT1 presets are variations within sim-lite.
2. **Titan gravity.** Canon puts Ground racing at Titan's natural gravity (about 1/7 of Earth), "subject to playable tuning"; the game uses Earth gravity now. Real Titan gravity makes cars float and lose grip. Default: a "Titan-tuned" middle ground (lower gravity for longer jumps and floatier crests, tire grip compensated so cornering still feels planted), compared in PT1 against Earth and real Titan.
3. **Models source.** CC0 stand-in packs first, or simple custom models shaped to the catalog cars? Default: gather CC0 packs for review, use custom only where nothing fits.
4. **Next discipline** after Ground. Not needed until G4 ends.

## 5. Risks
- Feel is subjective and can loop forever: the plan caps it with three playtests and a written sign-off, then guards it with the metrics test.
- Changing gravity or grip changes every Ground course and the AI pace; item 10 and the arcade smoke test catch this.
- Imported models are new to this code-only project: keep physics and visuals separate so models never change handling.
- Offroad needs terrain and long-travel suspension the road ribbon does not have; it is the largest item in G3.
