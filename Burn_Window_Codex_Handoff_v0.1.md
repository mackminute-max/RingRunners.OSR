# Lift & Beyond — Burn Window
## Codex implementation handoff v0.1

**Brief.** Build an original single-player 3D arcade racing roguelite set in the Lift and Beyond future history. Players race production-derived aircraft on Titan and utility spacecraft over Mars. The shared challenge is carrying speed through one gate while preserving the power, momentum, and maneuvering room needed for the next.

**Codex kickoff.** Inspect the destination project and its instructions, implement M1, deliver a playable build through the normal launch path, and verify the acceptance checklist. Keep Burn Window isolated from unrelated projects. The user has specified the modes and visual direction. Milestone sequencing, numeric rules, venue names, and the browser delivery target are implementation proposals.

**Setting authority.** Read the [supplied Lift and Beyond exploration handoff](https://chatgpt.com/library?file_id=libfile_db1eadb448c881919fd2bd9f4adc4446&account_id=personal). Preserve its technology boundaries. Titan race support and Mars course infrastructure are provisional game assumptions.

## 1. Deliverables

| Milestone | Playable scope |
|---|---|
| M1 — Driving slice | Blackshore Run on Titan and Red Meridian Sprint in Mars orbit, one stock craft per discipline, stock Time Trials with ghosts, Arcade single races with three AI rivals, keyboard and gamepad, and original low-poly race presentation. |
| M2 — Titan championship | Four qualifiers and a final using authored layouts and variants, selection of event branches, garage service, sponsor contracts, a second Titan craft, Titan parts, wear, settlement, and workshop progression. Add modified trials and Arcade custom cups. |
| M3 — Orbital championship | Equivalent orbital campaign, second orbital craft, orbital parts and additional layouts. Rebalance controls, upgrade effects and progression from playtests. |
| Later | Mixed-discipline cups and cislunar transfer events. |

Suggested fresh-project target is vanilla JavaScript, WebGL, and HTML/CSS on desktop browsers, packaged as one self-contained offline HTML deliverable when feasible. Follow an existing project stack if applicable.

## 2. Racing rules and controls

### Titan — Blackshore Run

A shoreline pursuit through haze, with a ridge climb and a choice between a shorter channel and a wider sweep. The player manages airspeed, clearance, bank, drag, energy, and heat. Rotor-dominant craft can recover speed and orientation through technical gates. Wing-assisted craft carry speed efficiently through sweeping sectors. Sustained peak power builds heat and can cause a temporary output reduction. Terrain clearance should reward good lines and allow readable recovery after a mistake.

### Mars orbit — Red Meridian Sprint

An offset-start pursuit in a segregated common-orbit volume. The craft's nose and velocity are separate. Attitude control rotates the craft, and translation burns change relative velocity. You can enter a gate too fast to make the next one even when your nose is pointed at it. Use a protected recovery reserve, finite usable maneuver budget, and heat limits. Time the finish at a crossing plane followed by controlled deceleration. Depict gate apertures through telemetry and beacons.

### Shared controls and classification

Map steering, rise and descend, lateral correction, power, brake, and burst to keyboard and gamepad. Shared control intents have discipline-specific flight responses. Auto-stabilization handles routine corrections. Display gate cues, splits, resource limits, and penalties. Show nose direction, actual velocity and braking cues independently in orbit.

Define each gate with ordered ID, position or trajectory, plane normal and finite aperture. Test swept crossings at speed, in the legal direction and order. In M1, a missed gate requires return and recrossing, with a clear HUD prompt. Rank completed pursuits by elapsed time from each pilot's start plus penalties. Set a timeout and classify retirements explicitly. AI uses the same mechanics and gate rules, with course guidance and difficulty-specific reaction and risk settings.

## 3. Modes

- **Championship** is the single-player roguelite. A run holds one entry, its cash, equipment, wear, route and standings. The workshop profile persists across runs.
- **Time Trials** use fixed or explicitly keyed conditions, instant restart, sector splits and a non-colliding personal-best ghost. Separate stock and modified boards. Update a record and its ghost together. Practice uses independent state.
- **Arcade** offers a standalone race and, from M2, custom cups. Choose a course, AI field, difficulty, legal setup and available conditions. Standalone presets and custom setups are independent of campaign unlocks.

## 4. Championship play loop

1. **Enter.** Choose a discipline, eligible chassis, class budget and sponsor contract. Disclose each sponsor objective and its payout, such as a podium, clean finish or sector time.
2. **Scout and choose.** Offer two stops at itinerary branches. Show course demands, conditions, payout and service capacity. Hand-author the course geometry. Seed offers, branches, conditions and rivals for replay variation.
3. **Service and tune.** Repair damage, buy or install legal parts, and tune the craft. Display price, compatibility, effects and remaining funds. Standard charging or refueling restores class resources at the next start. Cash and persistent damage carry forward.
4. **Race and settle.** Award base purse and points for classification. Settle the published sponsor objective separately. A poor race should narrow the spending budget while leaving a competent stock entry a route to recovery.
5. **Qualify.** Provisional format is four qualifiers and a final, with eight championship entries and the top four advancing. Start with points 10/7/5/3/2/1/0/0 and zero for retirement. Break ties by wins, then latest classified result, then stable entry order. Final results add championship points. An entry retires if affordable legal repairs cannot restore it or the player withdraws.
6. **Close the run.** Award milestones and workshop progression once and return to the workshop. Start the next run from its own class budget, stock chassis, and sponsor terms.

## 5. Upgrades and progression

Chassis choice sets the handling baseline. Titan starts with a rotor survey conversion and eventually adds a wing-assisted courier. Orbit starts with an inspection shuttle and eventually adds a light tug. Use data-driven compatibility and three provisional slots.

| Slot | Titan | Orbit |
|---|---|---|
| Propulsion | High-discharge controller improves peak power and builds heat faster | Lateral thrusters improve corrections and raise propellant use during sustained correction |
| Structure | Wing conversion sustains higher forward speed and slows low-speed recovery | Larger tank adds usable propellant and starting mass |
| Systems | Cold-weather sensors extend gate prediction while occupying the systems slot | Thermal accumulator enables longer burn sequences and takes longer to recover after saturation |

Apply parts to stock chassis stats and make their effects measurable in the HUD and on course. Allow free between-race tuning of Titan burst ceiling and transition mapping, and orbital thrust response and braking cue sensitivity. Cue sensitivity changes the display threshold only. The target is a build that changes a player's viable line as well as their raw time.

**Permanent workshop unlocks**

- Reputation opens tiers, venues and sponsor offers.
- Chassis licenses add starting options at the normal entry budget.
- Parts homologation adds equipment families to future shops. Fitted parts are run assets.
- Sponsor relationships unlock new terms, such as a parts voucher tied to clean finishes.
- Trophies, liveries, rivals and records reflect career milestones. Completed objectives earn credit even if an entry later retires.

## 6. Art and presentation

Use bold, flat-shaded low-poly geometry and a retro 1970s science-fiction palette. Use wide planar facets, strongly differentiated craft silhouettes, industrial service features, large championship numbers, diagonal stripes, and block-numeral timing. Think period paperback covers and aerospace exposition graphics. Keep practical intakes, thrusters, radiator surfaces, and cabin access legible.

| Context | Palette |
|---|---|
| Titan | Burnt orange #C05C2C, ochre #D7A43F, umber #33231D, ivory #EADDBD and restrained teal gate markers |
| Mars orbit | Ink plum #24202D, rust #A64832, faded blue #598C9C and hard cream #F1E4C7 |
| Workshop and broadcast | Olive #626B43, cream #EADDBD, charcoal #282726 and signal orange #E66B2E |

Sell speed on Titan with near-field parallax, layered haze and passes over terrain. Use hard light, position telemetry and visible thrust-driven corrections in orbit. Use rotor and wind audio in flight, and cabin resonance, radio and instrumentation in vacuum. Use shape and text alongside color for essential UI cues.

## 7. Technical contracts

- Separate content, simulation, rendering, inputs, menus, and persistence. Run simulation at a fixed step, provisionally 60 Hz, and interpolate rendering. Use the simulation clock for results. Pause and clear held controls on focus loss.
- Use stable IDs and explicit versions for courses, gates, rulesets, chassis, parts and sponsor definitions. Include seed, conditions and entry builds in the race setup. Persist finish status, splits and penalties as authoritative results.
- M1 persists settings and local trial records. Pair timing and ghost data, validate compatibility and preserve the faster valid effort. Avoid writing every frame.
- M2 adds a versioned profile and active run. Save coherent transactions for selections, garage changes, committed starts and settlement. Restore a mid-race reload from the committed setup with its original seed. Keep a last-known-good backup, report storage failures, and make payouts and unlocks idempotent. Arcade and Time Trials cannot alter a championship entry.

## 8. Acceptance

### M1
- [ ] Launch offline and finish each course in Time Trials and Arcade through normal menus.
- [ ] Demonstrate Titan banking, clearance, burst resource use and thermal limiting.
- [ ] Demonstrate orbital rotation independent of velocity, propellant-consuming braking and protected reserve.
- [ ] Exercise legal, reverse, outside-aperture, skipped and repeat gate crossings. Verify fast crossings and offset-start classification.
- [ ] Verify representative AI finishes using the same racing and resource rules.
- [ ] Save a best time, race its ghost, finish slower, and reload. Verify time and ghost pairing and course isolation.
- [ ] Verify keyboard and gamepad, pause and focus loss, readable gate cues, and a distinct low-poly presentation for each venue.

### M2 and M3
- [ ] Complete a successful championship and a retirement. Exercise a different itinerary and build, and verify qualification and ties.
- [ ] Verify repair affordability, inventory, incompatible parts, measured upgrade effects and routine refueling.
- [ ] Reload before the race, during a committed start, after results and after settlement. Check stable offers and one-time awards.
- [ ] Verify that only permanent rewards transfer to the next run and that Arcade and Time Trials preserve championship state.

Deliver the launch path, a summary of verified checks, and any deviations or remaining limitations.
