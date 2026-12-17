# Tasks that need Unity open (for Codex or Mack's PC session)

Written 2026-12-17. The cloud session has no Unity, so every C# change in the batch PRs (#4 to #7) is **uncompiled**. First job for whoever has Unity: check each PR branch compiles and passes `tools/run-smoke-tests.ps1` before merging.

## 0. Compile and smoke check (all PRs)
Check out each branch, open in Unity, fix any compile error, build, run `.\tools\run-smoke-tests.ps1`. Merge order: names (#4), delete-all-saves (#5), RaceEvent (#6), career profile (#7, includes #6).

## 1. Ground AI rivals on Copper Ridge (roadmap item 6)
Goal: an Arcade race against 3 AI cars on Copper Ridge, like `BreakwaterRace` does for hover.
- Add `GroundRival : IArcadeRival` (see `ArcadeRace.cs`, `BreakwaterPilot.cs` as the pattern). Each rival owns a `GroundDriving` car built with `GroundTimeTrial.CreateVehicle`, with different paint and pace.
- Steering and speed: reuse the look-ahead and curve-speed logic in `GroundTimeTrial.DriveForVerification` (it already finishes the course). Add per-rival pace, lane offset and traffic braking.
- `Fly` returns `RaceMotion(from, to, ...)` from the rival body position each fixed step; set `Crashed` when a rival rolls or is stuck off-course (rejoin like the player's `Reposition`).
- In `GroundTimeTrial`: when `RaceLaunch.TakeArcadeDifficulty()` is set (car only, not the bike for now), build `ArcadeRace` with `CareerDiscipline = Discipline.Ground`, a staggered grid, countdown, `RaceHud.DrawRaceControl(..., arcade)` standings and `DrawRaceState`.
- Add an "Start Arcade race" action in `TitanHub.BuildGroundActions` and a `-copper-ridge-arcade-smoke` flag; add it to `tools/run-smoke-tests.ps1`.
- Then set `HasRivals` true for `ground-copper-ridge` in `RaceEvent.cs`.

## 2. Orbital HUD to the approved layout (roadmap item 7)
Reference: `Screenshot 2026-12-14 163455.webp` in the handoff zip. Approved direction: remove options gear; race name and standings in one left panel; shuttle information bottom right.
- Current code (`RaceHud.DrawOrbitalFlight`, `DrawRaceControl`, `DrawStandings`) already has no gear and is panel-less; needs a visual check against the screenshot.
- Fix: text clipping at the bottom of the shuttle block (status line "HULL ... / DEBRIS AHEAD" overlapped), and make the gate count agree between the top readout ("GATE n / total") and standings ("n" per rival).

## 3. Read RaceEvent in the hub (roadmap item 5, second half)
Make `TitanHub` build its time-trial and cup course lists from `RaceEvent.For(discipline)` instead of per-discipline arrays, and show venue and tier on the event panel. Check layout (the action panel fits about 8 rows).

## 4. Smaller follow-ups
- Career profile: name, number and colour editing; pay for solo trials; garage later.
- Rename remaining internal craft names (R-47, TR-7 object names are used by smoke tests; change both together).
