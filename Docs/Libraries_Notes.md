# MIDNIGHT PURSUIT – Libraries & What Each Contributor Used

**Engine:** Unity 6 (C#) · **Render pipeline:** URP 17.3 · **Modeling:** Blender (Python scripts)

---

## Malak Serag – Core game, Knockout mode, visuals, integration

**Libraries / packages**
- **UnityEngine (core)** – Rigidbody, colliders, physics, cameras, coroutines.
- **Universal Render Pipeline (URP)** – `UnityEngine.Rendering` / `Rendering.Universal`: neon lighting, bloom/post-processing, URP shaders (Lit, Unlit, Particles).
- **AI Navigation** (`Unity.AI.Navigation`, `UnityEngine.AI`) – NavMesh baking for the city; NavMeshAgent for police and traffic AI.
- **Input System** (`UnityEngine.InputSystem`) – keyboard/gamepad car controls.
- **SceneManagement** – main menu, mode select, loading each mode's scene.
- **UGUI + GL (immediate-mode drawing)** – neon HUD, speedometer, `GLMinimap`.
- **Audio module** – `AudioManager`, `CarAudio`, procedural sound (`ProcAudio`).
- **Particle System** – car effects, sparks, speed lines, camera shake.
- **UnityEditor API** – editor tools (`CityChaseSetup`, `PoliceNavMeshBaker`, `CarModelSwapper`, `TestTrackBuilder`).
- **PlayerPrefs** – settings and best times.
- **Blender + Python (bpy)** – `build_cars.py`, `build_knockout_arena.py` for car models and the Knockout arena.

**What was built:** car controller & chase camera, police chase AI, wanted system, helicopter, traffic, pickups, main menu, Knockout mode, neon UI style, merging/restyling the Race mode, and joining and redesigning the Police mode: its scene and neon HUD/results, six cars to arrest spread over the road NavMesh, the 4-car target with extra catches, the fast police car and the respawn on open road. Also XP and levels (Chase, Knockout), the 3-2-1-GO! countdown in every mode, and the harder Chase (police over time, roadblocks, side slams).

---

## Chantal & Habiba – Race mode

**Libraries / packages**
- **AI Navigation** (`UnityEngine.AI`) – NavMesh paths so the AI rival cars drive the route through the streets.
- **Physics** (`Physics.Raycast` / `RaycastAll`) – ground checks and placing checkpoints/start grid on the road.
- **Input System** – player controls during the countdown/race.
- **SceneManagement** – Restart and Main Menu buttons.
- **AudioSource** – countdown and race sounds.
- **PlayerPrefs** – saving the best race time.
- **System / System.IO / Collections.Generic** – lists of racers, leaderboard sorting.
- **UnityEditor** – editor helper to set up the race route.

**What was built:** `RaceManager`, `RaceRoute`, `RaceCheckpoint`, `RaceStartGrid`, `RaceRival`, `RaceRivalSpawner`, race HUD (position, time, speed), minimap, countdown **3-2-1-GO!**, and the results leaderboard.

---

## Adham – Police mode ("You Are the Police"), the basic mode

**Libraries / packages**
- **AI Navigation** (`UnityEngine.AI`, `NavMeshPath`) – the fleeing car's AI that picks roads leading away from the player.
- **Physics** (`Collider.ClosestPoint`, collisions) – ramming and the gap between the car bodies for the ARREST meter.
- **Audio** (`AudioSource`) – siren sound and background music.
- **Lights** – flashing police lights (`PoliceSiren`).
- **IMGUI** (`OnGUI`) – timer, cars caught, ARREST bar, arrow to the fleeing car, end screen.
- **PlayerPrefs** – best score. **SceneManagement** – Restart / Main Menu.

**What was built:** `FleeingCar`, `FleeingCarSpawner`, `ArrestMeter`, `PoliceModeManager`, `PoliceSiren`, `PoliceSirenSound`, `PoliceMusic` and the `FleeingCar` / `PlayerPolice` prefabs.
