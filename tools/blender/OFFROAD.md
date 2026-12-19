# RingRunners Titan offroad kit

Run from the workspace root in Git Bash with Blender 5.3.1. The script imports both trackside Python files alongside it.

```sh
bash tools/blender/run_blender.sh tools/blender/rr_offroad_kit.py previews --render --fbx-dir fbx
bash tools/blender/run_blender.sh tools/blender/rr_offroad_kit.py partial --render --engine workbench --only JumpRamp_S,RR_OFR_JumpRamp_L
bash tools/blender/run_blender.sh tools/blender/rr_offroad_kit.py partial --only MarkerPost --fbx fbx/RR_OFR_MarkerPost.fbx
```

The wrapper supplies `--out`. Expect `done.txt` on success or `error.txt` with a traceback. Each build writes grayscale plan silhouettes (`*_footprint.png`, white inside, +Y up, PNG World metadata gives left, top and metres per pixel). Rendering adds hero PNGs, front/side/top sheets, a contact sheet and a true-scale lineup with a blue V-740R envelope and 1 m tyres. Eevee falls back to Workbench.

One unit is one metre. Local +Z is up and +Y is travel. The shared exporter spins the root 180 degrees for Unity +Y up, +Z forward at scale 1. The table omits `RR_OFR_`, `Socket_` and `COL_`. Sizes are in metres. Hide proxy renderers in Unity and use continuous static mesh collision for Drive. Assign Dirt and Slush through the game's surface system.

| Asset | Origin | Size and parts | Sockets | Proxies | Materials |
|---|---|---|---|---|---|
| MarkerPost | Base centre | 1.6 high. Fixed Base, Post hinged about X at 0.12, Lamp and +Y Face | — | Post on hinge | Ivory, Charcoal, Mesh, Rubber, Amber, Marker_Face |
| Boulder_1, Boulder_2_5, Boulder_5 | Base centre | 1 / 2.5 / 5 across | — | Boulder hull | Rock |
| Outcrop_8, Outcrop_15 | Base centre | 8 / 15 long, 2.45 / 8 high | — | Five Spur hulls | Rock |
| Rubble | Cluster centre | Ten Fragment_00–09 stones, 0.2–2 | — | Fragment hulls from 0.6 | Rock |
| JumpRamp_S, JumpRamp_L | Entry centre | 8 wide. Runs 6 / 10, rises 1.058 / 2.679, lips 10° / 15° | Lip | Drive, Body | Dirt, Charcoal, IceSlab, Composite, Orange |
| Bale_Straight, Bale_Curve30, Bale_Stack | Start base, road +X | 3 × 1.2 pitch, 0.76 high per tier. Stack has 3 + 3 + 1 | Start, End | Bales boxes | Bale, Strap, Amber |
| Gate_Checkpoint, Gate_Start | Opening centre | 17 clear × 7.5 high. Display_Face, Start adds Lamp_0–4 | — | Leg_L, Leg_R | Ivory, Charcoal, Orange, Mesh on Start, Blank, Amber, Cyan |
| Ford_Bank | Start base, water +X | 6 long, about 1.3 high | Start, End | Bank | Rock, IceSlab |
| Ford_Bed | Rim plane centre | 16 × 20, centre −0.6. Heaved plates over smooth dish | — | Drive | Slush, IceSlab |
| Ford_DepthPost | Base centre | 1.8 high, banded | — | — | Charcoal, Ivory, Orange, Amber |
| Ford_Liquid | Surface centre | 18 × 22, 8 × 8 quads, UV V along +Y | — | — | Methane |
| Ford_Footbridge | Ground centre | 1.2 × 20, deck at 1.2, four piles | — | Deck | Mesh, Charcoal, Ivory, Orange |
| TapeStake | Base centre | 1 installed plus 0.3 buried | Tape at 0.8 | — | Charcoal, Ivory, Amber |
| Tape_Taut, Tape_Sag, Tape_Flutter | Start slot | 3 × 0.08 ribbon, 0 / 0.12 / 0.12 sag | Start, End | — | Tape, Ivory |
| Cliff_6, Cliff_12, Cliff_20 | Face base centre, road −Y | 16 × 6 / 20 × 12 / 24 × 20 width × height, 1 buried | Left, Right | Wall | Rock |
| Cliff_Cap, Cliff_Toe | Trim base centre | 10 across, eroded ledge / rubble apron | — | — | Rock |
| Platform_S, Platform_L | Front left, view −Y | 6 / 12 × 3 deck at 3.5, stairs outside +X | Spectator_00 onward | Deck, Landing, Rail_*, Stair, Leg_* | Charcoal, Mesh, Ivory, Orange |
| Outpost_Hab | Ground centre | 4 × 8 × 3.5 plus removable Roof_Equipment | End_N/S, StackTop | Shell | Ivory, Composite, Charcoal, Mesh, Glass, Orange, Cyan |
| Outpost_Airlock, Outpost_Connector | Ground centre | 3.6 long door module / 3 long ribbed tube | End_N/S | Shell | Ivory, Charcoal, Mesh, Glass, Orange, Composite on airlock |
| BeaconMast | Base centre | 22 high, detachable Head, vertical Rotor, three guys at radius 7 | — | Base | Ivory, Charcoal, Mesh, Orange, Amber, Cyan |
| Berm_Ice_Straight, Berm_Ice_Curve30, Berm_Plank_Straight, Berm_Plank_Curve30 | Start base, road −X | 3 pitch × 0.8 × 1.2, 12° lean toward +X | Start, End | Berm | IceSlab or Composite, Charcoal, Mesh, Orange |
| IceSlab_2, IceSlab_4, IceRidge_6, IceRidge_8 | Base centre | 2 / 4 / 6 / 8 long, slabs ≤0.6 high, ridges ≤1.4 | — | Ice_* hulls | IceSlab |
| Pebbles | Row centre, individual base pivots | Pebble_05/08/12/15/20/25/30/40 in cm, 0.6 spacing | — | — | Rock, IceSlab |
| LandingDeck | Arrival centre at ground datum | 12 × 16, Drive_Top starts at 2.5 and ends at zero | — | Drive | Dirt, Composite, Charcoal, Orange, IceSlab, Mesh |

Offroad slots use `MAT_RR_OFR_` plus the table spelling. Shared slots use `MAT_RR_` plus Track_Ivory, Track_Charcoal, Track_Orange, Emissive_Amber, Emissive_Cyan, Display_Blank, Glass, Rubber or Mesh. Face and Display_Face use the entire 0–1 UV square. Supply marker graphics in Unity.

Match path socket tangents. Bale curves follow a 3.6 m arc and berm curves use the trackside 3 m arc (radius 5.730 m). Tile only equal-height cliffs. Mate opposing outpost end normals and remove Roof_Equipment under stacked habs. Keep mast guys clear of the course.

Ramp slopes briefly exceed the lip angle to recover height after the level entry. Scale X by 0.5–1.5 for 4–12 m widths. The landing runs at 1:6 for 14 m and eases to level over 2 m. Verify launch, landing, ford depth and traction in the vehicle controller before placement.
