# RingRunners Ground trackside kit

Build from the workspace root in Git Bash with Blender 5.3.1.

```sh
bash tools/blender/run_blender.sh tools/blender/rr_trackside_kit.py previews --render --fbx-dir fbx
bash tools/blender/run_blender.sh tools/blender/rr_trackside_kit.py previews --render --engine workbench --fbx-dir fbx
bash tools/blender/run_blender.sh tools/blender/rr_trackside_kit.py previews --only Barrier_Curve30 --fbx fbx/RR_TRK_Barrier_Curve30.fbx
```

Use the second command if Eevee fails. Set the wrapper’s `V720R_BLENDER` environment variable to a portable executable if the Store launcher is unavailable. `--only` accepts a comma-separated list with or without the `RR_TRK_` prefix. Use a separate output directory for partial preview runs to preserve the full contact sheet and lineup. The output directory receives `done.txt` or `error.txt`.

One Blender unit is 1 m. Blender uses +Z up and local +Y forward. The export uses the V-720R settings and the 180° root rotation for Unity +Y up and +Z forward, with root scale 1. The barrier, kerb and fence face the road on Blender +X. Align start and end sockets with the same tangent orientation.

| Asset after `RR_TRK_` | Origin, dimensions in meters, and functional objects | Sockets | Collision proxies | Materials |
| --- | --- | --- | --- | --- |
| Barrier_Straight | Base center of start end. 3 long × 0.45 wide × 1.10 high. | Start, End at base centers. Mount_L/R on top, inset 0.085 from the ends. | COL_Barrier | Ivory, Barrier Ivory, Charcoal, Orange, Blank |
| Barrier_Curve30 | Same origin and section. 3 centerline arc, 30° right turn, radius 5.730. | Same sockets along arc, oriented to tangents. | COL_Barrier | Ivory, Barrier Ivory, Charcoal, Orange, Blank |
| Kerb_Straight | Base center of start end. 3 long × 0.65 wide × 0.08 high. Slope descends toward +X. | Start, End | COL_Kerb | Burgundy, Ivory |
| Kerb_Curve30 | Same origin and section. 3 centerline arc, 30° right turn, radius 5.730. | Start, End with tangent orientation | COL_Kerb | Burgundy, Ivory |
| Gate_Standard | Ground center of opening. 21 clear span × 6 clear height. Separate Display_Face and Lamp_0–5. | — | COL_Support_L, COL_Support_R | Ivory, Charcoal, Orange, Mesh, Blank, Glass, Amber, Cyan |
| CatchFence | Base center of start end on barrier top. 3 pitch × 2.50 high, with 0.325 top lean toward +X. | Start, End, Mount_L/R matching the straight barrier. | — | Ivory, Charcoal, Orange, Mesh |
| ImpactStack | Base center. Approx. 2.11 wide × 0.84 deep × 1.07 high. Fascia faces +Y. | — | COL_ImpactStack | Rubber, Ivory, Charcoal, Orange, Mesh |
| PitGarage | Ground front-left corner. 5 wide × 8 deep, 3 clear door height, 4.12 overall. +Y points into bay. Separate Door_Main and Sign_Face. | L at X=0 and R at X=5, both at Y=Z=0. | COL_LeftWall, COL_RightWall, COL_RearWall, COL_Header, COL_Roof, COL_Jamb_L/R, COL_Door_Main (parented to door) | Ivory, Charcoal, Orange, Mesh, Blank, Amber |
| Signage | Base center. Separate 3 × 1 Sign_Face faces +Y, with lower edge 1.30 above ground. | — | COL_Leg_L, COL_Leg_R | Ivory, Charcoal, Orange, Mesh, Blank |
| LightTower | Base center. Mast tip at Z=14. LampHead aiming pivot at Z=13.99, with twelve lenses in three rows. | — | COL_Base, COL_Mast | Ivory, Charcoal, Orange, Mesh, Glass, Cyan, Amber |
| Grandstand | Ground front-left corner, with +Y toward the rear. 8 wide × approx. 5.8 deep, seven rows and one edge stair. | L/R at X=0/8. Roof_L/R at X=1.27/6.73, Y=5.58, Z=3.28. | COL_Terrace_0–6, COL_Stair_Ramp, COL_Rear_Landing | Ivory, Charcoal, Orange |
| Grandstand_Roof | Local XY matches stand. Z=0 is the mounting plane. Canopy approx. 7.97 × 6.08. | Roof_L/R match stand, at local Z=0. | — | Ivory, Charcoal, Orange, Amber, Mesh |
| DomePylon | Foundation base center. Column rises to Z=35. Both arm tips reach Z=41 with equal +Y offset. | Dome_L/R at flange mating faces, local +Y along the corresponding arm. | COL_Foundation | Ivory, Charcoal, Orange, Mesh, Amber |

Socket names use the `Socket_` prefix. Ivory, Charcoal and Orange are `MAT_RR_Track_Ivory`, `MAT_RR_Track_Charcoal` and `MAT_RR_Track_Orange`. The other slots are `MAT_RR_Rubber`, `MAT_RR_Mesh`, `MAT_RR_Emissive_Amber`, `MAT_RR_Emissive_Cyan`, `MAT_RR_Kerb_Burgundy`, `MAT_RR_Display_Blank` and `MAT_RR_Glass`. The gate display and both signs map their entire faces to UV 0–1. Use the named collision meshes as Unity collider inputs and disable their mesh renderers in prefabs.

Each asset gets a hero PNG and an orthographic sheet ordered front, side, top. The fence and swept pieces use the road-facing side as front. The full build adds a true-scale lineup, contact sheet and socket QA render. The build checks the gantry envelope, barrier triangle budget, straight-to-curve seam and 12-curve loop closure.
