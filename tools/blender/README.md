# Blender build scripts

Ground car models are built from code so they can be rebuilt and tweaked without hand edits.

`vanden_v720r.py` builds the Vanden V-720R Club Touring (Ground stage G2), reference art from Mack's
turnarounds. Rebuild and re-export into Unity from the repo root:

    bash tools/blender/run_blender.sh tools/blender/vanden_v720r.py <scratch-dir> --fbx "E:/BurnWindow/Assets/BurnWindow/Resources/Ground/Vanden_V720R.fbx"

Add `--render` for the six preview views and a contact sheet in `<scratch-dir>`.

Blender 5.3.1 here is a Microsoft Store install, so only the `blender-launcher.exe` alias runs and it
returns before the script ends; `run_blender.sh` waits for the script's `done.txt`. Set `V720R_BLENDER`
to use another Blender.

The model's origin is the Ground car rigidbody origin, and the wheels `Wheel_FL/FR/RL/RR` sit on the
GroundHandlingProfile.Club mounts (x +-0.86, y 0.13, z +-1.35, radius 0.36), so the physics does not change.
Check an import with `Unity.exe -batchmode -nographics -quit -projectPath . -executeMethod BurnWindow.Editor.GroundModelCheck.Run`.
`Livery` is a separate object and material set from the base paint. In game, `GroundTimeTrial.CreateBody`
maps the model's materials by name and tints `V720R_Paint` with the car's catalog or rival colour.

`rr_trackside_kit.py` (with `rr_trackside_common.py`) builds the Ground trackside kit: barriers, kerbs, catch
fence, impact stack, start/finish gantry, grandstand and roof, pit garage, light tower, billboard and dome
pylon. See `TRACKSIDE.md` for origins, sockets and materials. Rebuild and re-export into Unity:

    bash tools/blender/run_blender.sh tools/blender/rr_trackside_kit.py <scratch-dir> --render --fbx-dir "E:/BurnWindow/Assets/BurnWindow/Resources/Ground/Track"

The FBX metas keep Read/Write on so the venue can static-batch them. Check an import with
`-executeMethod BurnWindow.Editor.TrackKitCheck.Run`. The Ringward Dome course (`RingwardDome.cs`) places them.

`vanden_v990x.py` builds the Vanden V-990X Factory Racing Prototype (Racing class), from Mack's V-990X
turnarounds, at the same smoothness as the V-720R. Rebuild and re-export into Unity from the repo root:

    bash tools/blender/run_blender.sh tools/blender/vanden_v990x.py <scratch-dir> --render --fbx "E:/BurnWindow/Assets/BurnWindow/Resources/Ground/Vanden_V990X.fbx"

Each Ground car's model path is on its handling profile (`GroundHandlingProfile.Model`); materials are named
`<model>_<part>` (`V990X_Paint`, `V990X_Gunmetal`...) and `GroundTimeTrial.CarMaterial` maps the part names.

`vanden_v740r.py` builds the Vanden V-740R Terrain Prototype (Offroad class), from Mack's V-740R handoff:
1.0 m tyres, 3.4 m wheelbase, two strapped spares. Rebuild and re-export into Unity from the repo root:

    bash tools/blender/run_blender.sh tools/blender/vanden_v740r.py <scratch-dir> --render --fbx "E:/BurnWindow/Assets/BurnWindow/Resources/Ground/Vanden_V740R.fbx"

Its exposed suspension is split into `Susp_<corner>_Upper`, `_Lower` and `_Damper`, each with its origin at its
chassis pivot (the damper at its top mount); `GroundSuspensionLinks` swings them with the wheels in game. The
coilover comes in three parts so it compresses: `_Damper` (the body, origin at the top eye), `_Rod` (shaft, lower
perch and bottom eye, origin at the bottom eye, carried by the lower arm) and `_Spring` (the coil, origin at its
upper seat, stretched between the seats).
Spare tyres are `Spare_L`/`Spare_R`, never `Wheel_...`.

`rr_offroad_kit.py` builds the Titan offroad terrain kit (44 assets: boulders, outcrops, cliffs, jump ramps, bales,
gates, ford parts, marker posts, tape, paddock habs, ice berms, platforms) from Mack's offroad terrain handoff, for
the Dunehammer course. It shares `rr_trackside_common.py`; see `OFFROAD.md` for every asset's origin, sockets and
proxies. Rebuild and re-export into Unity from the repo root:

    bash tools/blender/run_blender.sh tools/blender/rr_offroad_kit.py <scratch-dir> --render --fbx-dir "E:/BurnWindow/Assets/BurnWindow/Resources/Ground/Offroad"

New FBX files need Read/Write enabled in their import settings (copy an existing `.meta` and give it a new guid):
`COL_Drive` proxies become drivable mesh colliders. `OffroadKit` loads them by name; Dunehammer places them.

`vanden_v280r.py` builds the Vanden V-280R enclosed racing motorcycle, from Mack's V-280R handoff: a compact
teardrop body with a set-in smoked canopy and seated rider, 0.36 / 0.37 m wheels on fat crowned tyres
(0.30 / 0.38 m wide), 1.59 m wheelbase, hub-centre front steering (12 degree rake) and a single-sided rear arm.
Pass 4 adds the full rider from Mack's turnaround (object `Rider`, origin at the hip pivot, suit in the Paint, Livery and Charcoal materials, visor `V280R_Visor`) and reworks the front swingarm, steering upright, linkage and coil-over.

    bash tools/blender/run_blender.sh tools/blender/vanden_v280r.py <scratch-dir> --render --fbx "E:/BurnWindow/Assets/BurnWindow/Resources/Ground/Vanden_V280R.fbx"

`MotorcycleView` rigs it in game: `Steer_F` (knuckle and fender, carrying `Wheel_F`) turns about the steering
axis, the wheels spin about their axles and ride at the suspension length, `Susp_F_Arm` / `Susp_R_Arm` swing
from their chassis pivots and `Susp_F_Damper` / `Susp_R_Damper` turn and stretch to follow the arms. The canopy
glass is made see-through in game. The script prints front steering clearance (+-30 degrees) and body clearance
at 58 degrees of lean.
