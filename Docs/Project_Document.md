# MIDNIGHT PURSUIT — Project Document

*A night-time police chase driving game made in Unity 6 (URP).*

---

## 1. Overview

**Midnight Pursuit** is a 3D arcade driving game set in a city at night. The player drives a sports car while police cars hunt them through the streets. Every time a police car rams the player, the **BUSTING** meter fills up, and when it is full the player is busted and the run ends. The goal is to stay free for as long as possible. The **escape time** is the score, and the best time is saved on the computer, so players can try to beat their own record.

The game is planned to have several **modes** that share the same city and the same driving: the original **Chase** mode, a **Knockout** mode (both finished), a **Race** mode and a **You Are the Police** mode. Players choose a mode from a menu when the game starts.

We chose a driving game because it uses many parts of computer graphics at once: 3D models and transformations, cameras and projections, lighting at night, physics, particles, and drawing with low-level graphics calls (the OpenGL minimap, section 3).

| | |
|---|---|
| **Engine** | Unity 6, Universal Render Pipeline (URP) |
| **Language** | C# |
| **Input** | Unity Input System (keyboard) |
| **Version control** | Git + GitHub (main + feature branches, Git LFS for assets) |
| **Repository** | github.com/Malakkserag/MIDNIGHT-PURSUIT |

### Controls

| Key | Action |
|---|---|
| W / ↑ | Accelerate |
| S / ↓ | Brake / reverse |
| A D / ← → | Steer |
| SPACE | Handbrake drift |
| C | Change camera view |
| R | Restart |
| ESC | Pause / back |

---

## 2. Development story

This section follows the game from the first prototype to the current version. Each step solved a problem we found while playing the previous one.

### 2.1 Prototype — a cube that drives

Before using any real models, we needed to know that the driving itself felt good. So we started in a small sandbox scene with a plain **cube** as the car. The cube is moved by our own script, `SimpleCarController`, which uses Unity's physics (a **Rigidbody**) and pushes the car with forces instead of moving it directly. This makes the car react naturally to bumps and collisions:

- **Throttle** pushes the car forward along the direction it is facing.
- **Steering** rotates the car, and the amount of turning depends on speed, so a stopped car can't spin on the spot.
- **Grip** removes part of the car's sideways sliding every physics step, so the car goes where it points. The handbrake lowers the grip, which lets the car drift.
- **Downforce** presses the car onto the road harder at high speed, so it doesn't fly off small bumps.

On top of this we added a **chase camera** that follows behind the car, a first simple **police AI** that drives towards the player, and a basic **HUD** (heads-up display) showing speed and the busted message. This let us test the whole game loop (drive, get chased, get busted) very early.

![Prototype cube car](Screenshots/01_prototype_cube_car.png)
![First busted screen](Screenshots/02_prototype_busted.png)

### 2.2 Real car models

Once the driving worked, we replaced the cubes with real 3D models from the Unity Asset Store: the **ICONIC Sports Car** for the player and a **Police Interceptor** for the police.

A model and a physics body are two different things: the model is what you see, and the **collider** is the invisible shape the physics engine uses for collisions. If they don't match, cars seem to hit each other before they touch, or pass into each other. To solve this we wrote an editor tool, `CarModelSwapper`, that puts the new model inside the existing car object and resizes the collider to fit the model's mesh exactly. This way the car keeps all its scripts and settings and only its look changes.

![Real car models](Screenshots/03_real_car_models_scene.png)
![Police chase close-up](Screenshots/04_police_chase_closeup.png)
![Busted with real models](Screenshots/05_busted_real_models.png)

### 2.3 The night city

The sandbox was too small and empty for a real chase, so we moved the game into a full city map (**Demo City** by Versatile Studio). We lit it for **night**: a dark sky, street lights, the cars' headlights, and the red and blue flashing lights of the police sirens. Night lighting is a big part of the game's mood and also makes the police lights stand out.

Because the city is large, it is easy to get lost, so we added a **minimap** in the top-right corner that shows the whole map with the player and police positions.

We also changed how busting works. At first the player was busted just for being *near* a police car, which felt unfair, because you could be busted by a car on the other side of a wall. Now busting needs **real physical contact** between the two car bodies.

![City overview](Screenshots/06_demo_city_overview.webp)
![Driving in the city](Screenshots/07_city_driving_108kmh.webp)
![Police with sirens](Screenshots/08_city_police_sirens_scene.webp)
![Busted in the city](Screenshots/09_city_busted.webp)
![Street driving](Screenshots/10_city_driving_street.webp)
![Minimap](Screenshots/12_city_driving_minimap.webp)

### 2.4 Police that follow the streets

In the city, the first police AI had a big problem: it drove in a straight line towards the player, so it crashed into buildings and got stuck. To fix this we used Unity's **NavMesh** (navigation mesh). A NavMesh is a map of the surfaces a vehicle is allowed to drive on. We **baked** (generated) it on the roads only, so pavements, buildings and parks are not part of it. The police then asks the NavMesh for a path along the roads to the player, and follows it.

Following a path corner by corner made the police drive in a jerky way, so we used a technique called **"carrot on a stick"**: instead of aiming at the next corner, the police aims at a point a fixed distance *ahead* of it along the path (further ahead at higher speed). This gives smooth, wide turns. We also made the police:

- **slow down before sharp corners**, like a real driver, instead of crashing into the wall;
- **back up** when it gets stuck against something;
- **respawn behind the player** (out of the camera's view) if it falls hopelessly far behind, so the chase never just stops.

![Police on the road only](Screenshots/20_police_on_road_only.webp)

### 2.5 Camera views

Different players like different views, so the camera has four modes. You switch between them by clicking the camera icon or pressing **C**:

- **Close:** right behind the car, for a fast, intense feeling.
- **Wide:** further back, to see more of the road and the police around you.
- **Overhead:** high above the car, useful for planning your route through the streets.
- **Driver:** from the driver's seat, inside the car.

The camera follows the car smoothly instead of being locked to it, so it doesn't shake on every bump.

![Close](Screenshots/14_camera_close.webp)
![Wide](Screenshots/15_camera_wide.webp)
![Overhead](Screenshots/16_camera_overhead.webp)
![Driver seat](Screenshots/17_camera_driver_seat.webp)

### 2.6 Menus

A game needs a clear start and end, so we added menus:

- A **start menu**, drawn over the live city while the camera slowly flies through the streets in the background.
- A **How to Play** screen that explains the controls and the goal.
- A **pause** menu and a **busted** screen that shows how long you escaped.

The **best escape time** is saved with Unity's `PlayerPrefs`, so it stays even after closing the game. When you beat it, the busted screen shows **NEW RECORD!**.

![Start menu](Screenshots/21_start_menu.webp)
![How to play](Screenshots/22_how_to_play.webp)
![Busted — new record](Screenshots/24_busted_new_record.webp)

---

## 3. OpenGL in the project

Our course requires OpenGL. Unity normally hides the graphics API from the programmer and draws everything through its own systems. However, it also exposes a low-level **`GL` class** that works like classic OpenGL **immediate mode**: you choose a primitive type (triangles, lines, quads), then send vertices one by one, each with a colour.

### 3.1 First version: the police radar

Our first OpenGL feature was a **police radar** in the corner of the HUD, drawn entirely by hand with no images and no UI system: a background disc built from triangles, range rings and a cross-hair made of lines, a rotating "sweep beam" whose transparency faded behind it, and flashing red and blue quads for the police cars. Next to it, a separate minimap showed the city using a second camera rendering into a texture.

![GL radar](Screenshots/26_gl_radar_hud.webp)

### 3.2 Final version: one neon minimap drawn with OpenGL

Later we replaced **both** the radar and the camera minimap with a single, better **minimap drawn completely with OpenGL** (`UI/GLMinimap.cs`), in the top-right corner, in the game's neon style. It shows the real road network, the police, the pickups and the player:

| OpenGL-style call | Used for |
|---|---|
| `GL.PushMatrix()` / `GL.LoadPixelMatrix()` / `GL.PopMatrix()` | Switch to a 2D projection in screen pixels for the HUD, then restore the previous matrix |
| `GL.Begin(GL.TRIANGLES)` | The dark background disc (a triangle fan), the **roads** (filled triangles), the north marker and the player arrow |
| `GL.Begin(GL.LINES)` | The **road edges** (glowing cyan outlines), the range ring and the pink rim |
| `GL.Begin(GL.QUADS)` | The police blips (flashing red and blue) and the pickups (coloured by type) |
| `GL.Color` / `GL.Vertex3` | The colour and position of every vertex |

**Where the roads come from.** The police already drive on a **NavMesh**, a mesh of triangles covering every drivable road (section 2.4). `NavMesh.CalculateTriangulation()` returns all of those triangles, so the minimap draws the *actual* roads, not a picture of them. The road **outline** is found with a classic mesh technique: an edge shared by two triangles is inside the road, while an edge that belongs to **only one** triangle is on the road's border. We count how many triangles use each edge, and draw the ones used once as neon lines. Because the triangulation can repeat vertices at the same position, vertices are first matched by their rounded position.

**The transformations.** The map is **centred on the player and rotates with them**, so "up" is always the direction the car is facing. Every world point (a road vertex, a police car, a pickup) goes through the same steps: it is converted into the player's **local space** with `InverseTransformPoint`, which is the same kind of transformation as the model-view matrix in OpenGL, then scaled from metres to pixels and moved to the centre of the map. Police cars that are out of range are **clamped** to the rim, so the player still sees which direction they are coming from. A small pink triangle on the rim shows north, and it turns as the player turns.

**A coordinate surprise.** In the first test the minimap appeared at the bottom of the screen instead of the top, and upside down. Inside Unity's OnGUI, the pixel projection set by GL.LoadPixelMatrix has **y = 0 at the top** of the screen (like GUI coordinates), not at the bottom as in classic OpenGL. We fixed it by placing the centre near y = 0 and drawing "ahead of the player" towards -y. The map was also made bigger (19% of the screen height).

**Keeping it fast and round.** Immediate mode sends every vertex every frame, so the map skips road pieces that are far from the player before doing any maths, and only draws triangles that fit completely inside the circle (a cheap circular clip). The road edges fade out towards the rim, and circles are built from many short segments placed around a circle using sine and cosine, because OpenGL has no circle primitive. The material is Unity's built-in `Hidden/Internal-Colored` shader, which supports per-vertex colours and transparency.

The project can also be set to render through the **OpenGLCore** backend (Project Settings → Player → Graphics APIs), so the whole game runs on OpenGL.

---

## 4. HUD and menu redesign

After playing many times, we found the first HUD hard to read during a fast chase, so we redesigned it around the two things that matter most: **how long you have escaped** and **how close you are to being busted**.

- **Escape time** became a big centred headline (Impact font, neon cyan with a black outline, so it can be read over both dark and bright scenes). It **turns red and pulses** while the police are busting you, so you feel the danger without looking away from the road. After one minute it switches to the `m:ss.s` format.
- The **BUSTING** bar sits centred right under the timer, with its label underneath, so both are read in one glance.
- The list of controls was removed from the screen during play, because it took space and players only need it once. It now lives in How to Play and in Options.

![Escape timer headline](Screenshots/29_escape_timer_headline.webp)
![Busting bar](Screenshots/33_busting_label_centered.webp)

**Pause menu:** pausing opens a dark side panel on the right while the game stays visible (and frozen) on the left, so the player doesn't lose track of where they were. It has Resume, Restart, How to Play, Options and Quit Race.

![Pause menu](Screenshots/27_pause_menu.webp)
![Pause — how to play](Screenshots/30_pause_how_to_play_v2.webp)

**Options:** the options screen has two tabs. **Sound** has volume sliders for Master, Engine, Crashes & pickups and Police siren, plus a Mute switch. The sliders are drawn by our own code (a track, a cyan fill and a knob) and play a short tick when released, so you can hear the new level. **Controls** lists all the keys. All settings are saved with `PlayerPrefs`, so they are remembered next time.

![Options — sound](Screenshots/38_options_sound_tab.webp)
![Options — controls](Screenshots/39_options_controls_tab.webp)
![Start menu with options](Screenshots/40_start_menu_options.webp)

---

## 5. Driving physics and police AI

High speeds caused physics problems that we had to solve:

- **Passing through walls:** at 200+ km/h a car can move further than a wall's thickness in a single physics step, so the physics engine never "sees" the collision. We turned on **continuous collision detection** for the cars, which checks the path *between* two steps, not just the end positions.
- **Spinning after crashes:** a hard hit could make a car spin like a top. Since steering is done by our script and not by physics, any spinning on the ground comes from crashes, so we remove most of that spin every step (like tyres gripping the road) and damp the rolling and pitching so bumps don't tip the car over.
- **Police hitting walls:** the police uses three short **ray "whiskers"** (straight ahead, 30° left and 30° right) that look ahead for walls. If one side is blocked, it steers to the other side, and if a wall is straight ahead it slows down.

---

## 6. Gameplay features

### 6.1 Sound (generated in code)

The project has **no audio files at all**. Every sound is created by our code at runtime from basic waveforms (sine waves, noise and so on) in `ProcAudio.cs`, then stored as an `AudioClip` so it is only generated once:

- **Engine:** a smooth tone built from several harmonics. Its pitch follows the car's speed, with a fake gearbox so the pitch drops a little at each "gear change".
- **Police siren:** a horn-speaker style tone with two patterns, a slow **wail** when the police is far away and a fast **yelp** when it is within 45 m. The two cross-fade, so you can *hear* the police getting closer.
- **Crash:** a burst of filtered noise with a low thump. Its volume depends on how hard the impact was.
- **Pickup chime, nitro whoosh, menu click.**
- **Helicopter rotor:** the classic "chop chop". Every time a blade passes (15 times a second) there is a short burst of low, filtered air noise with a deep thump that fades quickly, over a quiet turbine whine. The clip is exactly one second long and contains a whole number of chops, so it loops with no click.

The engines of other cars are quiet and only heard up close, so many cars together don't turn into a constant drone. **Doppler** (the pitch change of a passing sound) is turned off, because at 250 km/h it made the sounds warble.

### 6.2 Crash sparks

Hard impacts create a burst of **spark particles** that are stretched in the direction they fly and fade out, plus a quick orange **light flash** that briefly lights up the cars and the road (`Sparks.cs`). Everything is built in code, so there are no particle assets to manage.

![Nitro and sparks](Screenshots/36_nitro_sparks.webp)

### 6.3 Road pickups

To give the player more to do than just drive away, glowing **power-ups** appear on the roads ahead of the player. They are placed on the NavMesh, so they are always on a drivable road, and they bob up and down and glow so they are easy to spot at night:

| Pickup | Effect |
|---|---|
| 🟠 **NITRO** | Higher top speed and stronger acceleration for 3 seconds |
| 🟢 **REPAIR** | Empties the BUSTING meter |
| 🔵 **TIME** | +5 seconds escape time |

Pickups create choices: taking a detour for a REPAIR can save a run, but it can also lead you into the police.

![Repair pickup](Screenshots/35_pickup_repair.webp)
![Pickups on the highway](Screenshots/37_highway_pickups.webp)

### 6.4 Speed

The player's top speed is **180 km/h**, and about **260 km/h with nitro**. At very high speed the steering becomes gentler, because the same steering that feels right at 80 km/h is far too sharp at 250 km/h and makes the car impossible to control.

![262 km/h with nitro](Screenshots/44_nitro_262kmh.webp)

### 6.5 Traffic

An empty city feels fake, so about **8 civilian cars** drive around at about 100 km/h. They use the **colour variants** of the sports car (red, white, black, yellow, green, grey…) so they look different from each other. They follow routes on the NavMesh and keep to the **right-hand lane**. They brake for other cars, back up and choose a new route when stuck, and they only appear or disappear **off-screen**, so the player never sees a car pop into existence. Traffic also makes the chase harder, since it blocks both the player and the police.

![Traffic cars](Screenshots/43_traffic_coloured_cars.webp)

### 6.6 Three police cars

One police car was too easy to escape, so there are now three. Two **interceptors** start in formation beside the original police car, so all three set off together from the same direction. A **"POLICE IS COMING!!"** warning pops up every time a police car closes in on the player, and it can only show again after all police cars have dropped back, so it doesn't repeat constantly.

![Three police cars](Screenshots/49_three_police_start_together.webp)
![Police is coming](Screenshots/50_police_is_coming_toast.webp)
![Three police busting the player](Screenshots/47_three_police_busting.webp)
![Busted after 202 seconds](Screenshots/46_busted_202s.webp)

### 6.7 Chase improvements (after testing)

When we tested full runs of three minutes and more, we found that the police would come close to the player and then **give up and disappear**, so the player was rarely busted. We traced it to the respawn system from section 2.4 and fixed it, along with other changes to make the chase more exciting:

- **The police no longer gives up.** The respawn system decided a police car was "lost" if it had not got any *closer* for 8 seconds. But a police car following right behind the player at 15 m can't get closer, so it was wrongly treated as lost and teleported 30–80 m back. Now, staying within 40 m of the player counts as still chasing. A police car only respawns when it is really lost (more than 70 m away for 4 seconds), and it then reappears 30–70 m behind the player, out of the camera's view.
- **The police is faster than the player, even with nitro.** Before, the original police car could only reach about 150 km/h, so the player could simply drive away from it. Now every police car reaches **306 km/h** (the interceptors **324 km/h**) and accelerates faster, so the only way to escape is to drive well, not just to drive fast.
- **The police keeps up through turns.** When the player turned a lot, the police slowed down too much in each corner and fell behind. It now turns its steering faster, takes sharp corners at a higher speed, and starts driving straight at the player from 28 m away instead of 15 m.
- **Gradual acceleration for the player.** The player's car used to reach top speed almost instantly, which felt unrealistic. Now the push from the engine is strong when the car is slow and gets weaker as the speed rises, like a real car: about **0–100 km/h in 2 seconds** and **0–180 km/h in 6 seconds**. Nitro also builds up gradually to about 260 km/h. Braking and reversing were left strong so the car is still easy to control.

### 6.8 Mode select screen

Since the game will have several modes, the start menu needed a way to choose one. Pressing **PLAY** now opens a **CHOOSE A MODE** screen with one card per mode: **Chase**, **Race** and **You Are the Police**. Each card has its own colour, the mode's name and a short description. When the mouse is over a playable card, its border lights up in the mode's colour. Modes that aren't finished yet are grey and show **COMING SOON**, and they can't be clicked.

Each new mode will live in its own scene (`Mode_Race` and `Mode_Police`). The list of modes is kept in one place, `Core/GameModes.cs`, and the screen checks whether each mode's scene is included in the game's Build Settings. As soon as a teammate's scene is added, its card becomes playable automatically, without any change to the menu code. This lets each team member work on their mode separately and plug it in at the end.

![Mode select screen](Screenshots/51_mode_select_screen.webp)

### 6.9 Knockout mode

**Knockout** is a new mode where the goal is not to escape, but to survive a fight. The player and five AI cars start on a platform floating high above the city at night. Every car tries to **push the others off the edge**, and the **last car still on the platform wins**. It appears as a fourth, pink card on the mode select screen.

![Mode select with Knockout](Screenshots/52_mode_select_knockout.webp)

**The arena.** When the mode starts, the game switches off everything that belongs to the chase (police cars, traffic, pickups, minimap and radar) and builds the arena in code, about 150 m above the player's starting point, so the lights of the city are visible far below. For now the arena is a temporary grey platform: a flat square box, 44 m per side. (The first version was 64 m, but play-testing showed it was too easy to stay away from the edge, so we made it smaller to keep the fight tight.) It has glowing neon strips along its edges, so the player can always see where the platform ends, plus a white light above the middle and coloured lights at the corners. The rest of the code only needs three things from the arena: its **centre**, its **size** and the **height of its top surface**. This means the grey box can later be replaced by a real arena model without changing the game logic.

**The start.** The six cars are placed evenly on a circle around the middle of the platform, all facing the centre. A big **3 - 2 - 1** countdown appears with the hint "Push the others off the platform!". During the countdown nobody can move, then **GO!** releases all cars at the same moment, so the start is fair.

![Knockout countdown](Screenshots/53_knockout_countdown.png)
![Knockout GO](Screenshots/54_knockout_go.png)

**Making pushes work.** With the normal driving physics, ramming another car barely moved it. The reason is the grip system from section 2.1: every physics step, a car cancels most of its sideways sliding, so a sideways hit is absorbed almost immediately. To make pushes feel right we added two things:

- **A push on impact (`KnockoutBumper`).** When one car drives *into* another, the hit car is shoved away from it, with a small upward hop. The push is stronger the faster the attacker was moving towards it, so a full-speed ram sends a car flying while a light bump does almost nothing. Only the car that drives into the other one pushes. Without this check, both cars would push each other equally on every touch.
- **Losing grip for a moment.** The car that was hit loses almost all of its tyre grip for about half a second, so it slides with the hit instead of stopping dead. This is the moment where it can be pushed off the edge.

These values took several rounds of play-testing to tune. In the first version the pushes were far too strong and cars flew off at every touch. In the second they were too weak. The current values are in between.

**Falling off is final.** In the chase mode, a car that flies through the air for more than 1.5 seconds is automatically put back on the road, so it never gets lost. In Knockout this would have made falling off impossible, so this recovery is turned off for cars flying through the air. Cars that only flip over on the platform are still put back on their wheels. A car is **out** as soon as it drops 6 m below the platform's top surface, and a message in that car's colour appears, for example **"RED IS OUT!"**. The counter at the top of the screen shows how many cars are left.

**The AI drivers (`KnockoutAI`).** Each AI car repeats a simple loop:

1. **Choose a target.** Every few seconds it picks a car to attack. Closer cars are preferred, and a car that is already being chased by other AI cars is less attractive. In the first version the AI preferred to attack the player, so all five cars ganged up on the player and never fought each other. Spreading the attacks makes the AI cars crash into each other too, which makes the fight feel alive.
2. **Aim ahead.** It steers towards where the target is *going*, not where it is now, so it actually hits moving cars.
3. **Protect itself.** It predicts where it will be about one second from now. If that point is too close to the edge, it stops attacking, brakes and turns back towards the middle. Without this, the AI cars drove off the edge on their own.
4. **Get unstuck.** If it hasn't moved for a while (for example pressed against another car), it reverses for a moment. If its target is behind it, it does a quick reverse turn.

The AI cars are slower than the player (about 65 km/h against 94 km/h), which gives the player a fair chance even when several cars attack together.

![Knockout ramming](Screenshots/55_knockout_ramming.png)

**The end.** When only the player is left, the screen shows **YOU WIN!**. If the player falls, it shows **YOU'RE OUT!** with their final place (for example "6th of 6"). Both screens have **PLAY AGAIN** and **MAIN MENU** buttons. The chosen mode is remembered when the scene restarts, so PLAY AGAIN starts a new Knockout match straight away.

![Knockout — you're out](Screenshots/56_knockout_youre_out.webp)

Source: `Assets/_Project/Scripts/GameModes/Knockout/` (`KnockoutMode`, `KnockoutAI`, `KnockoutBumper`)

### 6.10 Fixing the sound

At one point the game had **no sound at all**, and Unity's Console kept repeating *"There are no audio listeners in the scene"*. In Unity, sounds are only heard through an **Audio Listener**, which works like the player's ears and is normally attached to the camera. Our scene had no listener of its own: the `AudioManager` script added one a moment after the game started, and only if it could find the main camera. When that failed, there were no "ears", so nothing could be heard.

Our first fix made the script add the listener earlier and try other cameras, but the problem stayed. So we used a more reliable fix: the listener is now **saved permanently on the main camera inside the scene**, so it exists before any script runs. The script still checks every frame and switches the listener back on if anything disables it, and it prints one line in the Console at start-up (which object has the listener, the volume and whether sound is muted). That line makes any future sound problem easy to diagnose. It also clears a "paused" audio state that could be left over if the game was stopped while paused.

Later the game went silent again except for some sounds. The diagnostic line in the Console showed `muted True`: the **"Mute all sound"** option had been switched on, and because settings are saved between sessions, the game stayed silent. The option was a small box with a large *invisible* click area, so it was easy to turn on by accident. We unmuted it once automatically, replaced it with a clear **ON / OFF** button in Options, and added a "SOUND MUTED" label on the HUD so the game is never silent without saying so.

### 6.11 Brightness and picture quality

Players found the night city **too dark** to drive in comfortably, so we added a **Brightness** slider in a new **DISPLAY** tab in Options.

Our first attempt changed the scene's **ambient light** (the soft light that reaches every surface, even in shadow), but it had **no visible effect**. The reason is that URP uses ambient lighting that was **baked** (pre-calculated and stored) when the scene was built, so changing the colours while the game runs doesn't reach the screen.

The working version uses **post-processing**, which means effects applied to the finished image after the 3D scene is drawn, the same way a camera's settings change a photo. We create a global **Volume** in code that holds these effects:

- **Post Exposure (brightness):** like a camera's exposure, it brightens or darkens every pixel. The slider goes from 1 stop darker to 2.5 stops brighter, and the default is about 1.7× brighter than the original night.
- **Bloom:** very bright pixels (headlights, street lights, sirens, neon, shiny reflections) spread a soft glow around them, which is what makes lights look bright at night.
- **Tone mapping (Neutral):** squeezes very bright values back into the range a screen can show, so strong lights don't turn into flat white patches.
- **Contrast and saturation:** slightly raised so the picture looks rich instead of washed out.
- **Vignette:** slightly darker screen corners that draw the eye to the centre, where the car is.

The setting is saved with `PlayerPrefs` like the other options. Because post-processing only works when the camera allows it, the script also switches it on for the main camera.

The difference is clear in the start menu: the streets, buildings and trees are now readable, while the scene still looks like night, and the red police light glows on the road thanks to bloom.

![Brighter start menu](Screenshots/57_brighter_start_menu.png)

### 6.12 Making the cars look 3D

The cars looked **flat, almost like a 2D game**. The car models use one **matte** material (smoothness 0.3, not metallic), so light spreads evenly over the body without any highlights, and the eye can't read the car's curves.

Real car paint is glossy and reflects its surroundings, so we gave every car (player, police, traffic and Knockout cars) a copy of its material with **high smoothness (0.82)** and **some metallic (0.45)**. Glossy surfaces show sharp **specular highlights**, the bright spots where a light reflects towards the camera. These highlights move over the body as the car turns, which shows its shape. Tyres and lights are skipped so they don't turn into shiny metal, and the original material files are left unchanged.

Glossy paint also needs something to reflect, or it just reflects the dark sky. We added a **realtime reflection probe**: a hidden camera that captures the surroundings into a **cube map** (six images: up, down, left, right, front and back). The probe follows the main camera, so the cars reflect the real street lights and buildings around them. To keep it fast, it uses a low resolution (128 pixels per face) and updates only one face per frame.

In the result below, the blue car's body now shows bright highlights and darker sides, so its shape reads as a real 3D object. The brighter picture also shows the road surface, the lane markings and the street lights clearly.

![Brighter picture and glossy car](Screenshots/58_brighter_glossy_car.png)

Source: `Assets/_Project/Scripts/Core/SceneBrightness.cs`, `Assets/_Project/Scripts/VFX/CarShine.cs`

### 6.13 The Knockout arena, modelled in Blender

The Knockout first used a plain grey box as its platform (section 6.9). We replaced it with our own 3D model, made in **Blender**, designed as a **floating ship** high above the city.

**Building it with code.** Instead of modelling every piece by hand, we wrote a **Python script** that uses Blender's `bpy` API to build the arena from basic shapes (boxes, cylinders, a cone and flat rings), join them into one object and export it. This has two advantages: the model can be rebuilt in seconds after any change, and every size comes from exact numbers. That matters here because the deck has to match the game's physics floor exactly. The script also saves a `.blend` file, so the arena can still be opened and edited by hand in Blender.

**What the arena is made of:**

- **The deck:** a 44 × 44 m slab with bevelled edges. Its top surface is at the model's origin, which is how the game knows where the floor is.
- **Hazard stripes:** yellow and black tiles around the edge, the universal sign for "danger, edge here".
- **Neon trim:** cyan along the top edge and pink along the bottom edge, so the platform's outline is visible in the dark.
- **Panel lines:** a grid of thin dark grooves every 5.5 m, so the deck reads as metal plates joined together instead of one flat surface.
- **Guide lights:** small cyan lights every 4 m just inside the stripes, like runway lights, showing the player where the edge is.
- **The centre emblem:** two neon rings and a cross.
- **The hull:** an upside-down pyramid under the deck, with metal beams along its four edges and a metal frame under the deck's rim.
- **Engines:** a large engine at the bottom of the hull, and an engine pod under each corner tower, all with glowing orange nozzles.
- **Corner towers:** four light pylons standing *outside* the deck, so they never block a car, each joined to the deck corner by two symmetric arms.

**The first version had mistakes**, which we found by looking at the model from different angles. Some hull beams were tilted too far and came up **through the deck**, showing as a diagonal bar and grey squares on the floor. The corner engines sat **inside the hull** where nobody could see them, and each tower had only one arm. We fixed the beams by building each one *from one point to another* (from under the deck edge down to the engine), so they always follow the hull. We moved the engines under the towers, gave each tower two arms, and added the panel lines and guide lights. After each change, the script also **renders test images** from above, below and at a corner, so mistakes can be caught before the model goes into the game.

![First version of the arena](Screenshots/59_blender_arena_top.webp)
![First version: the hull from below](Screenshots/60_blender_arena_hull.webp)
![Final arena](Screenshots/61_blender_arena_final.png)
![Final arena: the hull, towers and engine pods](Screenshots/62_blender_arena_final_side.png)

**From Blender to Unity.** Blender and Unity use different axes (in Blender **Z** points up, in Unity **Y** points up) and can use different units. The script exports an **FBX** file with settings that convert both, so one Blender unit becomes one metre in Unity and the model arrives the right way up, with no rotation or scaling needed. Colours made in Blender, and especially glowing (emissive) materials, don't carry over to Unity's render pipeline reliably. So the game gives each part its real look **by the material's name**: for example, every material called `NeonCyan` becomes glowing cyan, `Metal` becomes shiny metal and `Deck` becomes glossy dark grey. The model is only what the player sees: the physics floor is still the invisible 44 m box, so the decorations can never change how the cars drive.

**In the game.** With the night lighting and bloom from section 6.11, the neon edges, guide lights and corner towers glow in the dark, and the edge of the platform is easy to see from anywhere on the deck. The first in-game test showed that the centre emblem glowed so strongly that, close up, it hid the cars driving over it. So we gave the emblem its own materials (`Emblem`, `EmblemCyan`) with a much softer glow than the edge neon, which needs to stay bright because it marks the danger zone.

![Arena in game: the start](Screenshots/63_arena_ingame_start.png)
![Arena in game: the centre emblem (before softening its glow)](Screenshots/64_arena_ingame_emblem.webp)
![Arena in game: the fight near the edge](Screenshots/65_arena_ingame_fight.png)

After softening it, the emblem still marks the centre clearly, but the cars on top of it stay visible:

![Softer emblem at the start](Screenshots/67_arena_softer_emblem_start.png)
![Softer emblem during the fight](Screenshots/66_arena_softer_emblem_fight.png)

Files (arena): `Blender/build_knockout_arena.py` (the script), `Blender/KnockoutArena.blend` (editable model), `Assets/_Project/Resources/Knockout/KnockoutArena.fbx` (used by the game)

### 6.14 Our own cars, modelled in Blender

Even with glossy paint (section 6.12), the Asset Store cars still looked flat, and every car in the game was the same model. We replaced **every car** (the player, the police, the traffic and the Knockout rivals) with **eight cars of our own**, all made in Blender by one Python script (`Blender/build_cars.py`). Their proportions are inspired by well-known sports-car **styles**, but the designs are original, with no real brand names or logos:

| In the game | Style it is inspired by | Used for |
|---|---|---|
| **Spider** | Italian open-top supercar | The player only (red) |
| **Sedan** | Big American four-door muscle sedan | The police (black) |
| **GT** | Wide Japanese GT coupe | Traffic and Knockout |
| **RS** | Sleek German performance coupe | Traffic and Knockout |
| **Roadster** | Small German two-seat roadster | Traffic and Knockout |
| **Muscle** | American fastback pony car (stripes, bonnet scoop) | Traffic and Knockout |
| **Viper** | American supercar with a huge bonnet | Traffic and Knockout |
| **Light** | Tiny, very low British lightweight | Traffic and Knockout |

The player's car was chosen to be the most striking one, and nobody else in the game drives it.

**First attempt: why it looked 2D.** Our first car was made by drawing the side outline of a car and **extruding** it straight across. The result had perfectly flat sides, like a cardboard cut-out, so it looked two-dimensional from most angles.

**Lofting: building the body from cross-sections.** The new cars are built the way boats and aircraft are designed: along the car's length we place about ten **cross-sections** ("stations"), each with its own width, bottom height and top height. Each cross-section is a **superellipse**, a shape between a circle and a rectangle, where one number controls how square or round it is. Blender connects neighbouring sections into one continuous curved skin (a **loft**), and a **Subdivision Surface** modifier smooths it further by splitting every face and averaging the corners. Changing just the station numbers gives each car its personality: a long low bonnet, a cabin set far back, a tall boxy sedan, and so on. Raising the bottom of the stations above each axle creates **real wheel arches** in the body itself.

![First lofted cars](Screenshots/70_cars_lofted_v1.png)
![First lofted cars in the game](Screenshots/68_cars_first_lofted_ingame.png)

**Details that catch the light.** The first lofted cars were curved but still plain. What makes a shape read as 3D is how light and shadow change across it, so we added:

- **Shoulders ("tumblehome"):** the upper half of each cross-section curves inwards, like a real car body, with a slight bulge at mid-height that creates a bright highlight line along the side.
- **Raised wheel-arch flares:** a curved lip around the top of each wheel (half of a torus).
- **Door shut lines and side vents:** thin dark grooves and intakes on the sides.

![Cars with shoulders, flares, door lines and vents](Screenshots/71_cars_details_v2.png)

**The "wow" details.** Finally we added the details that make game cars look exciting:

- **Clear-coat paint:** the body uses URP's *Complex Lit* shader with a **clear coat**, a second, perfectly glossy transparent layer on top of the metallic colour, like the lacquer on real car paint. It adds sharp mirror-like reflections over the softer metallic shine.
- **LED light strips** above the headlights and a **full-width tail-light bar**, both strongly emissive so they glow through the bloom effect.
- **Neon underglow:** a glowing sheet under each car plus a real point light that lights the ground. The player glows cyan (it stands out against the red paint) and Knockout rivals glow in their own colour. Police and traffic get none, so the city doesn't look cheap.
- **Ten-spoke sports rims** over a dark wheel barrel, with **red brake calipers** visible through the spokes.

![Multi-spoke rims, LED strips and underglow](Screenshots/72_cars_rims_leds_underglow.png)
**Texture realism: baked ambient occlusion and metallic flakes.** The cars still looked too clean and evenly lit, like a drawing. Real objects are darker where little light can reach them: in gaps, under the wheel arches, and on the lower body near the road. This effect is called **ambient occlusion (AO)**: for every point, how much of the surrounding sky it can "see". Computing it properly in real time is expensive, so we **bake** it in Blender. The script gives each car body an automatic UV layout (Smart UV Project, which unfolds the 3D surface into flat islands on a square texture), adds a temporary ground plane, and uses the Cycles path tracer to store the AO of every point in a 1024 × 1024 texture. In the game, this texture is plugged into the material's **occlusion map**, so every car gets soft contact shadows that match its shape.

![Baked AO texture of the Spider](Screenshots/83_spider_ao_bake.png)

In the image above, the white areas are open to the sky (the bonnet and the boot seen from above), and the dark areas are hidden (the underside, the inside of the wheel arches, around the seats).

We also gave the paint **metallic flakes**: a small generated **normal map** in which each pixel's surface direction is tilted slightly at random. A normal map changes how light reflects without changing the shape, so the paint's highlights break up into tiny sparkles, like the aluminium flakes in real metallic paint. Finally, the reflection probe's resolution was doubled (256 pixels per face) for sharper reflections in the clear coat.

**Surface textures for the other parts.** Only the paint had detail, so the dark trim, tyres and rims still looked like flat plastic. We generate three more textures in code, each with a **normal map** computed from a height pattern (the surface slope is the difference between neighbouring heights):

- **Carbon fibre** on the trim (splitter, diffuser, side skirts, spoiler legs): a 2×2 twill weave, where strands alternate direction in a diagonal checker pattern and each strand is rounded across its width, so the weave catches the light.
- **Rubber grain** on the tyres: fine random bumps and a matte, slightly lighter black, so the tyres read as rubber.
- **Brushed metal** on the rims and exhausts: fine parallel scratches that stretch the highlights, like machined alloy.

**In the game (`CarSkins.cs`).** Every car is given its body automatically: the old model is only hidden, so physics, colliders, siren lights and AI stay exactly the same. The script finds the headlight and tail-light materials to turn each model the right way round, scales it to the car's collider, and gives every material its real look by name. It also spins the four wheels: the angle a wheel turns is the distance travelled divided by its radius (in radians). Traffic cars get a random style and colour; Knockout rivals keep their colour so the player can still tell them apart.

Problems found by rendering test images before going into Unity, and fixed: wheel spokes that flew away from the car (a rotation applied around the wrong point), black boxes over the wheels, side mirrors floating in the air once the body narrowed at the top, an open-top windscreen lying almost flat, and a chrome strip that came out as a white plate.

### 6.15 Knockout timer, leaderboard and fair falls

**A one-minute match.** A Knockout match now lasts **60 seconds**. A clock under the title counts down from 1:00 and turns red and pulses in the last 10 seconds. The match ends when the time is up, when only one car is left, or when the player falls.

**Leaderboard.** At the end, a table ranks all six cars. Every rival gets a made-up **driver name** (shuffled each match, never repeated), a small colour chip matching its car, and its **result**: "SURVIVED" or "WINNER" for cars still on the platform, or **"OUT AT 0:34.2"**, the time after GO when it fell. Cars still on the platform are ranked first (the one nearest the centre is safest), then the fallen cars, with the last one to fall placed highest. The player's row is highlighted. The title says **YOU WIN!**, **YOU SURVIVED!** (still on the platform when time ran out) or **YOU'RE OUT!**.

**Making the AI fall too.** In testing, only the player ever fell. The AI drivers looked ahead for the edge from far away and braked early, and, unlike the player, they **kept steering and braking even right after being rammed**, so a hit could never push them off. Now a rammed AI car loses control for the same short moment as the player (it slides with the hit), and its edge awareness is shorter (it looks 0.75 s ahead instead of 1.3 s, and keeps 3 m from the edge instead of 6 m). The AI fights more like a human driver and can be knocked off.

**Fixing a passive AI.** After that change the AI cars stopped attacking and just waited to be pushed. The cause was in the stun timer: it only counted down while the car's wheels were on the ground, so cars that were bumped into the air stayed "stunned", and therefore without control, for much too long. The timer now always counts down, and an AI car only gives up control while it is actually sliding fast from a hit. The AI was also made more aggressive: it is a little faster, and when it gets within 12 m of its victim it **charges** at 25% more speed to land a real hit.

![The match clock](Screenshots/84_knockout_timer.webp)
![Leaderboard after a win](Screenshots/85_leaderboard_win.webp)
![Leaderboard after falling](Screenshots/86_leaderboard_out.webp)

**A full-screen results screen.** The first leaderboard was a small table over the game, which looked plain. It became a full-screen results screen: a dark violet-to-black gradient backdrop with thin pink and cyan neon lines; a large title that shrinks into place; a **podium** for the top three, with gold, silver and bronze cards of different heights (first place tallest, in the middle), each showing the place, the car's colour, the driver's name and the result; and bars for the other places, each with a stripe in the car's colour. The player's entry has a pulsing cyan glow wherever it is. The title, the podium cards, the bars and the buttons appear **one after another** with an ease-out animation, a curve that moves quickly at first and slows down at the end, which feels smooth. The buttons were restyled too: a yellow PLAY AGAIN and a dark violet MAIN MENU.

![Full-screen results with the podium](Screenshots/87_results_screen_podium.png)

### 6.16 One neon style for the whole game

The new Knockout results screen looked so much better than the rest of the interface that we rebuilt **every screen** in the same style. All the shared pieces live in one helper class, UI/NeonUI.cs, so every screen looks consistent:

- **Colours:** neon pink and cyan for accents, yellow for the main action, gold for records, red for failure, green for success.
- **Typography:** the Impact headline font for titles, buttons and numbers, always with a dark outline so it reads over any background.
- **Backdrop:** a violet-to-black gradient with a pink neon line at the top and a cyan one at the bottom. The start menu uses a lighter version so the city flying past stays visible.
- **Cards:** dark violet panels with a coloured top edge (and optionally a colour bar at the bottom), and a pulsing glow for whatever is highlighted.
- **Buttons:** a yellow primary button and dark violet secondary buttons, with a glow when the mouse is over them.
- **Animation:** every screen remembers when it opened. Titles shrink into place while fading in, and buttons, cards and list rows slide and fade in one after another (a small delay each), all using the same **ease-out** curve. The timing uses unscaled time, so the pause menu animates even though the game itself is frozen.

**Intro screen.** When the game starts, a short intro plays before the start menu: on a black screen, a pink and a cyan neon line sweep in from opposite sides, the title "MIDNIGHT PURSUIT" shrinks into place over a pulsing glow, then the team's names fade in, centred at the bottom of the screen like game credits, followed by a pulsing "PRESS ANY KEY". It has no time limit: it stays on screen until the player clicks or presses a key, and then fades into the start menu. It only plays once per session, not after Retry or Main Menu. In testing it **vanished about a second after pressing Play** in Unity. Two things caused it: the skip listened to *any* key or mouse event the Game view received, and the Unity editor sends the Game view an event of its own when it takes focus on Play; and the clock started during the heavy first frames (scene loading, shader compiling), before anything was on screen. Now the clock only starts once five smooth frames have passed, and only a real key press or click, read directly from the keyboard and mouse through the Input System, can skip it, and never in the first 1.5 seconds.

Screens rebuilt in this style: the **start menu**, the **mode select** cards (each mode's colour on its edges, glowing on hover), **How to Play**, **Options** (pink tabs, pink-to-cyan sliders), the **pause menu** (a side panel that slides in from the right), the Chase's **BUSTED** screen (a card with the escape time in large cyan numbers and a pulsing gold "NEW RECORD!"), and the **speedometer** (a big number with a small cyan "KM/H" and a bar that fills from cyan to pink as speed rises).
After the first test we made the main-menu buttons bigger (wider and taller, with larger text) so they read as the main thing on the screen, and hid the in-game HUD behind the full-screen BUSTED and results screens, because the escape timer was showing through behind the title.

![Start menu](Screenshots/88_neon_start_menu.webp)
![Mode select](Screenshots/89_neon_mode_select.webp)
![How to Play](Screenshots/90_neon_how_to_play.webp)
![Options: sound](Screenshots/91_neon_options_sound.webp)
![Options: display](Screenshots/92_neon_options_display.webp)
![Options: controls](Screenshots/93_neon_options_controls.webp)
![The new speedometer in the Chase](Screenshots/94_neon_speedometer.webp)

### 6.17 A neon city for the Chase

We considered building a new city for the Chase, but the police and traffic AI are tuned to the existing city's roads and NavMesh, and a new city of the same size would take a very long time. Instead we gave the existing city the game's neon look **without changing the map itself** (`VFX/CityAtmosphere.cs`):

- **Wet roads.** Every asphalt material is replaced at runtime by a copy that is **darker and much smoother**, like a road after rain. A smooth surface reflects its surroundings, so the street lights, headlights and neon signs now appear as reflections on the road (captured by the camera-following reflection probe from section 6.12). The original material files are not changed.
- **Neon signs.** About 95 glowing signs (words such as MOTEL, DINER, ARCADE, RAMEN) in pink, cyan, violet, orange and green are placed on building walls along the roads. To find good spots, the script picks random points on the road network (the NavMesh), casts a ray sideways at sign height, and accepts the hit only if it is a wall (its surface faces sideways, not up) and not too close to another sign. Each sign is a glowing frame on a dark panel with a 3D word, facing the street, and one in three has a coloured light that tints the wall and the road. A fixed random seed places the signs in the same spots every time.
- **Violet fog** in the distance, matching the interface colours, which gives the long streets depth.
- **Brighter street lights**: the city's own lamps are 60% brighter and reach 20% further (the cars' own lights are left alone).

![The neon city: wet roads, signs and the new minimap](Screenshots/95_neon_city_wet_roads.webp)

### 6.18 Effects and gameplay for the Chase

**Driving effects** (`VFX/CarEffects.cs`, `VFX/CarFx.cs`), all built in code:

- **Skid marks:** while the tyres slide (drifting with the handbrake, sliding sideways, or braking hard at speed), each rear wheel leaves a dark ribbon on the road using a `TrailRenderer` laid flat on the ground. The ribbons fade after five seconds.
- **Tyre smoke:** a particle system at each rear wheel puffs grey smoke while sliding. More slide means more smoke, and the puffs grow and fade as they rise. (The first version showed the puffs as **squares**: URP's particle shader needs its transparency set up in the editor, so when created in code it ignored the texture's soft edges. We switched to the simpler sprite shader, which always blends by the texture's transparency.)
- **Nitro flames:** while nitro is active, short, fast particles shoot out of the exhaust (blue-hot at the start, then orange, then red as they fade), with a flickering orange light.
- **Police glow:** each police car has two low coloured lights, red and blue, that flash alternately onto the wet road around it.
- **Camera shake** (`VFX/CameraShake.cs`): every crash adds "trauma", and the shake strength is trauma squared, so small bumps barely shake while big crashes shake hard. The movement uses Perlin noise, which gives a smooth, natural shake instead of random jitter, and it fades away over time.
- **Speed lines** (`UI/SpeedLines.cs`): above about 170 km/h, thin white streaks rush outwards around the edges of the screen, drawn with OpenGL lines (`GL.LINES`). They get longer, brighter and more numerous with speed, and the middle of the screen stays clear.

**Wanted level, helicopter and near misses** (`Gameplay/WantedSystem.cs`, `Gameplay/PoliceHelicopter.cs`):

![Wanted stars under the timer, with the neon minimap](Screenshots/96_chase_stars_minimap.webp)

- **Wanted level:** one more star every 40 seconds of escape time, up to five. The stars sit under the timer and are drawn with OpenGL: each star is a fan of 10 triangles whose points alternate between an outer and an inner radius. The newest star pops in bigger. Each star makes all police 6% faster, and at three and five stars an extra interceptor joins the chase.
- **Police helicopter:** at two stars (after 40 seconds) a helicopter flies in from behind. It is built from simple shapes in code (body, cockpit glass, white stripe, tail, skids, two spinning rotors and flashing lights). It follows the player about 32 m up, leaning into its speed like a real helicopter, and points a **searchlight** at the car: a real spot light that lights up the car and the road, plus a see-through light-cone mesh (also generated in code) so the beam is visible in the night air. Its rotor sound is generated in code like the other sounds (see below).

**Fixing the helicopter after testing.** In the first version the helicopter flew *behind* the player, so the camera (which also sits behind the car) ended up **inside the searchlight cone**: a large pale-blue cylinder covered the middle of the screen, and the helicopter itself was out of view. It now flies **ahead of the car and off to one side**, so it is visible in front of the player and its beam comes down diagonally onto the car. It is 1.6 times bigger, has a glowing blue stripe, brighter flashing lights and a soft light underneath so it shows at night. The beam is narrower, and its cone mesh uses **vertex colours** that fade from bright at the lamp to almost invisible at the ground. While it is chasing, a pulsing red **"POLICE HELICOPTER"** warning card stays in the top-left corner, showing how far away it is.

![The searchlight covering the screen (before the fix)](Screenshots/97_helicopter_beam_problem.webp)
![Five stars, the minimap and the police](Screenshots/98_five_stars_helicopter.webp)
![The helicopter warning card and its searchlight](Screenshots/100_helicopter_warning.webp)

The beam still looked solid in that test, for the same reason as the square smoke (the URP particle shader created in code ignores transparency), so it was switched to the sprite shader too, which follows the fading vertex colours. In that same test the helicopter itself could not be seen: at 28 m it was above the top of the camera's view, and at full speed it fell about 70 m behind. It now flies lower (11 m) and about 28 m ahead, which puts it in the middle of the view, leads the car by its speed, and can fly faster than any car. A red **target bracket** labelled HELI is drawn over it on screen: its world position is projected to the screen with the camera's view and projection transform, and when it is off screen the bracket sticks to the screen edge in its direction.

![The helicopter in view, with its searchlight on the car](Screenshots/101_helicopter_in_view.webp)
![The HELI marker and the warning card](Screenshots/102_helicopter_marker.webp)
- **Near miss:** passing very close beside a traffic car at speed without touching it gives **+2 seconds** of escape time and a "NEAR MISS!" message. The car's position is checked in the player's local space, to know whether it is beside or behind, and a touch during the pass cancels the bonus.

### 6.20 Race mode (by Chantal) joins the game

The **Race** mode was built by Chantal on her own branch (`feature/chantal-race`), in her own scene and in its own folder (`Scripts/GameModes/Race/`): a route of checkpoints through the city with a start grid and a finish line, a **3 - 2 - 1 - GO!** countdown, AI rival cars that drive the route, a race HUD (position, time and speed), a minimap zoomed to the race area, and a finish screen with a leaderboard and the best time. Her `RaceManager` replaces the chase HUD in the race scene, so the police, the wanted level and the helicopter are not part of the race.

**Merging without conflicts.** Before merging, we compared her branch with ours from the point where they split. Because every team member worked only in their own scene and their own folder (the rules from the start of the project), she had **only added new files** and had not changed any file we had changed, so Git merged everything with **no conflicts**. The merge was done on a separate branch (`feature/merge-race`), so the main work stayed safe until it was tested.

**Fitting it into the game:**

- Her scene was copied as `Scenes/Mode_Race.unity` and added to the **Build Settings** together with the city scene. The RACE card on the mode select screen checks whether the mode's scene is in the Build Settings, so it became playable without changing the menu code (section 6.8).
- The Chase and the Knockout now name their scene (`City_Chase`). A mode chosen from the scene it runs in simply starts, and a mode chosen from another scene loads its own scene. So choosing Chase or Knockout from the race's menu goes back to the city.
- Our shared look was added to the race with a few lines in `RaceManager`: our Blender cars, the neon city with wet roads and signs, brightness and post-processing, glossy reflections, the driving effects and speed lines. Her race logic (checkpoints, countdown, rivals, leaderboard) was not changed.
- Several of our scripts find "the player" as the car that is not police, traffic or a Knockout rival. Her **rival cars** would have matched that too (all getting the player's Spider), so race rivals are now excluded as well.

**Matching the race to the game's style.** Before merging into the main branch, the race's interface was brought into the same neon style as the rest of the game:

- **Minimap:** the race now uses the game's neon OpenGL minimap (section 3.2) instead of its own, with the **race route** added on top: a yellow line joins the checkpoints in order, each checkpoint is a small square (the finish line is white), the next checkpoint to drive through pulses bigger and sticks to the rim when it is out of range, and the rival cars show as pink dots.
- **Results screen:** rebuilt like the Knockout results, with a full-screen gradient, a big FINISH! that shrinks into place, then a podium for the top three (gold, silver and bronze cards of different heights), bars for the other places, the player's entry glowing cyan, each car's finish time (or RACING... for cars still driving), a pulsing gold NEW RECORD!, and RACE AGAIN / MAIN MENU buttons, all sliding in one after another. Chantal's logic (finishing order, times and the saved best time) is unchanged; only the drawing was replaced.
- **Race HUD:** the same neon speedometer as the Chase, and the race position in a dark card with a yellow edge. While the results are on screen, the race HUD and the minimap hide, so they no longer show through behind it.

![The race with the neon HUD and the route on the minimap](Screenshots/103_race_neon_hud_minimap.webp)
![The race results podium](Screenshots/104_race_results_podium.webp)

### 6.19 A sunset sky for the Knockout

The Chase keeps its midnight sky, but the Knockout, high above the city, is fought at **sunset**.

**First attempt: a green sky.** We first used Unity's built-in procedural sky, which simulates how sunlight scatters in the atmosphere. To push it towards orange we tinted it reddish, but in that shader the tint works the opposite way, and the sky came out **bright green**.

![The green sky bug](Screenshots/69_green_sky_bug.webp)

**Our own painted sky.** So we paint the sky ourselves in code, pixel by pixel, into a 1024 × 512 **equirectangular** texture (a 360° × 180° panorama, where each row is an elevation angle and each column a compass direction), shown with Unity's *Panoramic* skybox:

- a vertical **colour gradient**: deep violet straight up, then purple, magenta, orange, and hot yellow at the horizon, blended smoothly between these colour stops;
- the **sun**: a wide warm glow plus a small bright disc, computed from the angle between each pixel's direction and the sun's direction (a dot product raised to a high power);
- **clouds**: thin horizontal bands of Perlin noise just above the horizon, lit orange on the side facing the sun and purple on the other side;
- a dark plum haze **below the horizon**.

We previewed the texture with the same maths outside Unity before using it:

![The painted sunset sky texture](Screenshots/73_sunset_sky_texture.png)

To match the sky, the main light becomes a low **orange sun** about 8° above the horizon with soft shadows, the ambient light uses three bands (purple from above, orange from the horizon, dark plum from below), and warm orange **fog** fades the distance. The glossy clear-coat cars reflect this sky, which is a big part of why they look solid and three-dimensional.

The final result in the game: the sunset sky with clouds, the low sun, the neon arena, and the cars with their LED lights, light bars, multi-spoke rims and coloured underglow.

![Knockout at sunset: the new cars](Screenshots/74_knockout_sunset_cars.webp)
![Knockout at sunset: the fight](Screenshots/75_knockout_sunset_fight.png)
**Second version of the sky.** In the game, two things still looked weak: below the horizon there was only a **flat pink band**, and the top of the sky looked hot pink instead of deep blue, because the brightness setting washed it out. We improved the painter:

- a **six-colour gradient** with a darker top (night blue, indigo, magenta, coral, orange, yellow), so the sky keeps its depth after the brightness boost;
- **fBm clouds** (fractal Brownian motion): several layers of Perlin noise added together, each twice as detailed and half as strong, which gives natural, wispy shapes instead of flat stripes. The cloud edges facing the sun get a bright rim;
- a **sea of clouds below the horizon**: the noise is sampled on a flat plane under the viewer, by dividing each direction by how far it points downwards. This gives correct **perspective**, so the cloud puffs get smaller and closer together towards the horizon, like looking down from a plane. Puff tops are lit orange on the sun's side and pink-violet on the other, the gaps between them are deep shadow, and far away they melt into the glowing horizon haze;
- a **smaller sun**, so the bloom effect no longer turns it into a large white blob;
- **double the resolution** (2048 × 1024) for sharper clouds.

![Second sunset sky: gradient, fBm clouds and a sea of clouds below](Screenshots/76_sunset_sky_v2_cloud_sea.png)
**Third version: designing for what the camera actually sees.** In the game, the second version still looked wrong. The sky was all pink, there was still a flat pink band below the horizon, and the whole Knockout had become darker. Looking closely at the screenshot explained all three:

- The driving camera only sees a **narrow strip of sky**, from just below the horizon to about 25° above it. The gradient had been spread over the whole sky, so the visible strip contained only magenta and coral, and the blue was too high to ever be seen. We **squeezed the colour stops into the visible strip** (sine of the elevation from 0 to 0.42) and moved the clouds down with it.
- That change exposed a bug: above the highest colour stop the code fell back to the **horizon** colour, so the upper sky would have turned yellow. Above the top stop it now uses the night-blue colour.
- The "haze" that blends the sea of clouds into the horizon was so strong that, in the strip the camera sees, it **covered the clouds completely**. It is now limited to a thin glow right at the horizon.
- The sunset **ambient light** we had added was much dimmer than the city's lighting, which made everything darker even with the Brightness setting. We raised the ambient colours and the sun, and made the arena deck a lighter grey.

The preview below shows the sky the way the game camera sees it, including the game's brightness boost.

![The problem in the game: pink sky, flat band, too dark](Screenshots/77_sky_v2_ingame_problem.webp)
![Third version, seen from the game camera](Screenshots/78_sky_v3_camera_view.png)
**Fourth version: a deeper, darker sunset.** In the game, the third version worked (blue at the top, a visible sea of clouds), but it was too bright and candy-coloured, and the clouds showed thin vertical streaks right at the horizon. The streaks come from the perspective trick: very close to the horizon, a tiny step on screen jumps a long way across the cloud plane, so the noise gets stretched. We darkened every colour stop (deep night blue, indigo, dark magenta, crimson, burnt orange, deep gold), darkened the clouds below, and widened the horizon glow just enough to hide the stretched area.

![Third version in the game](Screenshots/79_sky_v3_ingame.webp)
![Fourth version, darker, seen from the game camera](Screenshots/81_sky_v4_darker_camera_view.png)

**Keeping the rest of the game bright.** At the same time we noticed that the **main menu and the city had become darker** again. The cause was the post-processing added for the cars (section 6.11): **tone mapping** compresses the brightness range and pulls mid-tones down, extra **contrast** darkens shadows, and the **vignette** darkens the edges, and these apply to the whole game. We raised the default exposure to make up for it (about 2.3× instead of 1.7×) and softened the contrast and vignette. Because the sunlit Knockout arena is much brighter than the night city, the Knockout lowers the exposure by its own offset, so each mode gets the right brightness from the same slider.

![The menu after tone mapping: too dark](Screenshots/80_menu_too_dark_after_tonemapping.webp)
**Trying a real photo (HDRI).** We also tried replacing the painted sky with a real 360° sunset photograph, a free CC0 **HDRI** from Poly Haven ("the sky is on fire"). An HDRI stores real light values instead of normal colours, so a bright sun stays much brighter than the clouds. The problem was that the photo was taken on a seafront: its lower half shows pavement, a railing, buildings and a mountain, which would look wrong under an arena floating in the sky. We wrote a Blender script that kept the real sky, erased a lamp post, mirrored the real clouds downwards over the buildings and added our sea of clouds below. But the strongest sunset colours in that photo sit in a thin band just above the horizon, exactly where the buildings were, so hiding the buildings also removed the best part of the sunset. The result was paler than our painted sky and showed stretching artefacts, so we **kept the painted sky**. The lesson: for a scene above the clouds, an HDRI needs a clean horizon (open sea or sky only).

![HDRI attempt: paler, with artefacts](Screenshots/82_hdri_attempt.png)

### 6.21 Police mode (by Adham): the basic mode

Adham built the fourth mode, **"You are the Police"**: the roles of the Chase are reversed, the player drives a police car with a siren and has to arrest the cars running away before the 3-minute timer runs out.

**How it works (Adham's scripts in `GameModes/Police`):**
- **`FleeingCar`** – the AI of the car running away. It looks at where the police car is and picks the road that leads away from it, and drives with the same `SimpleCarController` as every other car (the AI "presses the keys").
- **`ArrestMeter`** – the reverse of the Chase's BUSTING meter. It fills fast while the police car touches or rams the fleeing car, slowly while it stays close, and drains when the car gets away. It measures the real gap between the two car bodies with `Collider.ClosestPoint` (the same method as `PoliceChaseAI`). When it is full the car is **ARRESTED!**.
- **`FleeingCarSpawner`** – one fleeing car at a time, from spawn points 50–250 m away from the player, so a new car never appears on top of you.
- **`PoliceModeManager`** – the round timer, the score (best score saved with `PlayerPrefs`), the arrow around the police car that points at the fleeing car, the end screen, and the cyan TIME pickup (+5 s).
- **`PoliceSiren` / `PoliceSirenSound` / `PoliceMusic`** – the flashing siren lights, the siren sound and the background music.

In this first version, one fleeing car drove at a time among the normal traffic, the round lasted 3 minutes, and the HUD was plain Unity GUI text.


### 6.22 Police mode: integration and redesign (Malak)

Everything below was added on top of the basic Police mode from 6.21: joining it to the game, the shared neon look, and the gameplay changes after each play test.

**Joining it to the game.** The Police branch was merged into a feature branch first; it touched none of the existing files, so there were no conflicts. Then, like the Race:
- The Police work scene became **`Mode_Police`** and was added to Build Settings, so the mode select unlocks it automatically and loads it. "Main Menu" on the end screen goes back to the city.
- The mode now adds our shared look: Blender cars (`CarSkins`; the player's car gets the **police** body because it has the siren), the neon city, brightness, car reflections, driving effects, camera shake, speed lines and the OpenGL minimap.
- `FleeingCar` is not treated as the player by the scripts that look for the player (skins, wanted system, minimap, speed lines).
- The HUD and end screen were redrawn with **`NeonUI`**: a neon card for the time / cars caught / speed, an ARREST bar that turns from cyan to pink (and glows when it is almost full), a big "ARRESTED!" title, and a results screen with the same backdrop and buttons as the Race and the Knockout.

![Police mode with the neon HUD: ARRESTED!](Screenshots/105_police_neon_hud_arrested.webp)


**Changes after the first play test.** With one fleeing car among many traffic cars it was hard to tell which car to chase, so:
- **Six cars to arrest** drive at the same time. When one is arrested a new one replaces it. The scene has only four spawn points, so the extra cars are placed on a free spot of the road **NavMesh** (`NavMesh.SamplePosition`) near a spawn point, never on top of another car or next to the player.
- **No traffic and no wanted stars** in this mode: the only other cars on the road are the ones to arrest.
- The cars to arrest are **pulsing pink squares on the GL minimap**, and stay on its rim when they are far away. The arrow and the ARREST bar follow the **nearest** one.
- The **timer moved to the top centre** ("TIME LEFT", big neon digits, red and pulsing in the last 10 s), like the other modes. The corner card now shows CAUGHT, WANTED (cars still running) and the speed.

![Six cars to arrest as pink squares on the minimap](Screenshots/106_police_six_cars_minimap.webp)


**Second play test.**
- New cars appeared close behind other cars, so the spawner now picks a **random triangle of the road NavMesh** (`NavMesh.CalculateTriangulation`) that is 60–250 m from the player and at least 60 m from every other car to arrest. The cars are spread over the whole city.
- The ARREST meter now fills in **0.5 s** of contact (it was 3 s), so a good ram is enough.
- The speedometer moved to the **bottom right** with the same neon look as the other modes.
- **A target with bonus:** the mission is to arrest **4 cars** ("CAUGHT 2 / 4"). Reaching it shows "TARGET REACHED!", and the round goes on: every extra car counts as a **bonus** (+1, +2…). The results say **MISSION COMPLETE** or **MISSION FAILED**, and the best score counts all the cars.

**Third play test.**
- The round is now **1 minute** (3 minutes was too long for 4 cars).
- The corner card was redrawn: **"WANTED CARS"** with four boxes that turn green one by one as you arrest them ("2 / 4"), and **"EXTRA CAUGHT: 0"** under it for the cars caught after the target. The number of cars still running was moved out of the card.
- The results screen shows the wanted cars, the extra cars, the total caught and the best score, in the same neon card style.

![The WANTED CARS card with its boxes](Screenshots/107_police_wanted_cars_card.webp)
![TARGET REACHED! after the wanted cars](Screenshots/108_police_target_reached.webp)


**Fourth play test.**
- The police car was too slow to catch the cars, so in this mode its top speed is **~310 km/h** (the other modes use 180 km/h) with a stronger launch. `SimpleCarController.SetPlayerSpeed` changes it only for this mode.
- **Back into the chase after an arrest:** 1.5 s after "ARRESTED!", the police car is moved **25 m behind the nearest car still running**, on the road NavMesh, facing it, with its speed reset. There is no long drive across the city between two arrests.
- The "CARS ON THE RUN" line under the minimap was removed. The pink squares on the minimap are enough.
- **Bug: the police car respawned inside a building.** The baked NavMesh also covers some building floors, so a NavMesh point is not always a road. Two fixes:
  1. Each fleeing car leaves a **trail** (a point every 0.25 s once it has moved 2 m, the last ~15 s). The police car respawns on this trail, about 25 m behind the car, because the car really drove there.
  2. A spot is only accepted if it is **open road**: a raycast straight up must hit nothing (no roof above), and `Physics.OverlapBox` the size of the car must touch nothing but cars. New cars to arrest are checked the same way, so they can't spawn inside buildings either. If no safe spot is found, the police car stays where it is.

![Bug: the police car respawned inside a building](Screenshots/109_bug_police_respawn_inside_building.webp)



**Fifth play test.**
- The 3-2-1-GO! in this mode is now started by `PoliceModeManager` itself, after the round is set up, so nothing in the scene start can reset or skip it.
- The **camera view button** (bottom left, also the C key) was missing here, because it belonged to the Chase HUD that is switched off in this mode. It now appears in this mode too, with the same icon.

**Sixth play test.**
- **The 3-2-1-GO! was still wrong here.** The Police scene was made from a work scene that still holds the Chase HUD (`RaceHUD`). It was switched off in `Start`, but its `Awake` still ran first: it reset the game state to the menu and added the Chase's own systems (wanted stars, traffic, pickups and a second countdown). This fought with the Police mode's start. In the Police scene `RaceHUD` now does nothing at all.
- **Never alone for long.** If no car to arrest is within 100 m and no ARREST meter is filling for **12 s** (5 s was too quick: the player had no time to learn the road), the police car is moved behind the nearest car still running. This uses the same trail and open-road check as after an arrest.

**Harder.** The target is now **5 cars**, and the fleeing cars drive at up to ~170 km/h (they used to drive at ~145 km/h).

![Police: GO! with 5 wanted cars](Screenshots/121_police_go.webp)
![TARGET REACHED! with 5/5](Screenshots/122_police_target_reached_5.webp)
![MISSION COMPLETE](Screenshots/123_police_mission_complete.webp)
![MISSION FAILED](Screenshots/124_police_mission_failed.webp)


### 6.23 XP for the Chase and the Knockout

The Chase and the Knockout now give **XP** at the end of a run, shown on a green card next to the results. Each line slides in, the **TOTAL** counts up, and the XP is added to the player's **career XP**. Career XP is kept in memory only, so it **starts again at level 1 every time the game starts** (every Play in Unity). It is reset with `RuntimeInitializeOnLoadMethod`, which also works when Unity skips the domain reload. Career XP gives a **level**: level 2 needs 1000 XP and every level after that needs 500 XP more ("LEVEL UP!" shows when a run crosses a level). One shared class, `XPReward`, builds the lines, saves the XP once and draws the card with `NeonUI`.
- **Chase:** 10 XP per second escaped, +300 XP for a new record.
- **Knockout:** 500 / 300 / 200 XP for 1st / 2nd / 3rd place (100 XP otherwise), +150 XP if the car is still on the platform at the end.

![Chase: BUSTED with the XP card](Screenshots/110_chase_busted_xp_card.webp)
![Knockout results with the XP card](Screenshots/111_knockout_results_xp_card.png)



### 6.24 One countdown for every mode, a harder Chase, and menu fixes

- **3 - 2 - 1 - GO! everywhere.** Chantal's Race countdown (big Impact numbers that punch in, red - red - yellow then a green GO!, a low beep on each number and a high beep on GO, both generated in code) is now a shared component, `ModeCountdown`. In the Chase and the Police mode it starts whenever a run starts (PLAY, Retry, or a scene loaded from the mode select) and **freezes the game** with `Time.timeScale = 0` until GO, so the police, the fleeing cars and the timers all wait. It runs on unscaled time, and the pause menu still works during it. The Knockout keeps its own countdown logic but now uses the same look and beeps.

![Chase: the countdown](Screenshots/118_chase_countdown.webp)
![Chase: GO!](Screenshots/119_chase_go.webp)
![Knockout: the same countdown look](Screenshots/120_knockout_countdown.webp)

- **A harder Chase.** A new wanted star comes every **25 s** (it was 40 s), each star makes the police **8 %** faster (it was 6 %), and every star after the first brings **more police cars**: +1 at 2 and 3 stars, +2 at 4 and 5 stars ("+1 POLICE CAR" message).
- **"Main Menu" from the pause menu** in the Race or Police scene used to reload that same scene, which started the mode again. It now loads the city scene, where the main menu is.
- **The police drove in a line next to the player.** With the extra police cars they all matched the player's speed side by side and never hit. Now, when close, a police car gets 20 % more top speed to really catch up. There are two kinds of police, chosen per car: **rammers** aim straight at the player, and **cutters** aim far ahead of the player to get in front and block. A police car right beside the player **slams its wheel towards them** (side slam). Close range also starts at 45 m instead of 28 m.
- **Nobody came near the player for the first 30 s.** Police cars could stay far away on a long road path, and the "respawn behind the player" only happened in strict cases. Now:
  - There is a **pressure rule**: a police car more than 90 m away for 3 s is moved back behind the player, on the road. After 6 s it also accepts spots the camera can see.
  - Catch-up speed starts at 20 m (up to 1.6× when far).
  - The old 3 s start delay is gone (the countdown is the head start now).
  - After a ram the police turn around faster (60 m range, 1.2 s cooldown), so they come back instead of "hit and run".
- **The siren was heard for a second at the start and then never again.** The police were simply too far (the siren faded out at 150 m). Sirens now carry **400 m** and are partly 2D (`spatialBlend` 0.6), so the chase is always audible. `CarAudio` also restarts any engine or siren loop that has stopped.
- **Police join over time, from anywhere.** The chase starts with **1 police car**, and **one more joins every 15 s** (up to 10), each with a "+1 POLICE CAR" message. This replaced the police that used to join with the wanted stars. The stars still make the police faster and bring the helicopter. New police cars don't appear right behind the player: each one is placed on a **random road 60–110 m away, in any direction** (ahead, a side street or behind). The spot must be on the road NavMesh, joined to the player by road, and open road (no roof, room for the car), and the car faces along the road towards the player. The first police car also starts like this at GO, so it comes out of a street instead of waiting behind the player.
- **More pressure in long chases.** After a long run the police were still mostly behind the player. Now:
  - A police car more than 60 m away for 2 s is brought back. **Cutters** come back **ahead** of the player, on the road the player is driving along, facing them like a roadblock. **Rammers** come back behind.
  - Close up, the police get 35 % more top speed.
  - The police brake less for corners (they slow down to 72 km/h at most, it was 50).
  - Each wanted star makes them 12 % faster (it was 8 %).
- **Bug: the police turned away when they saw the player.** Two of the changes above worked against each other:
  - Cutters aimed far ahead of the player even when coming at them head-on (a roadblock), so they steered away from the player.
  - The turn-around (brake, then a reverse 3-point turn) started as soon as the player was behind a police car within 60 m, so after every pass the police stopped and reversed.
  Now cutters only aim ahead when driving the same way as the player (otherwise straight at them), and the turn-around only starts within 25 m (cooldown 2 s). Further away the police just follow the road path back to the player.
- **The siren in the intro and the menu.** The siren was heard for a moment when Play was pressed and then went silent, because sirens were muted outside the game itself. They now also play in the intro and the menu, more softly (half volume), as part of the mood.
- **Staying next to the police is no longer safe.** In our first presentation, the player could drive right beside the police and never get caught, because only real contact filled the BUSTED meter. Now a police car within 2.5 m of a slow player (under ~30 km/h) also fills it, at 60 % of the contact speed. The meter also drains more slowly between hits, so repeated rams add up.
- **"POLICE IS COMING!!"** now only shows when police cars that were far away (80 m+) come close. It no longer shows at the start, where the police are lined up next to the player, and no message is drawn over the 3-2-1-GO!.

![Bug: the warning drawn over the countdown](Screenshots/112_bug_countdown_under_warning.webp)

- **The police still didn't chase hard: they rarely switched to ramming.** Ramming starts only when the police can "see" the player. That check was a raycast at 0.8 m height, so kerbs, low rails, hedges and road bumps counted as blocking the view. The police kept following the road path and braking for corners, even right next to the player. The check is now done at roof height (1.6 m) and ignores the ground. Ramming starts at 60 m with a clear view, and always under 15 m. The wall "whiskers" were raised to 1.2 m as well, so guard rails and kerbs no longer make the police steer away and brake.
- **Police piled up on one spot, or appeared on pavements and inside buildings.** Several police cars far away could all respawn in the same physics step on the same road spot. They landed on top of each other and flew apart. Some spots were on pavements or building floors, because the NavMesh reaches a little past the road. Now:
  - Only **one police car respawns at a time** (1.2 s apart), each at its own random distance (±8 m) and lane (±4 m).
  - A spot is refused if another police car is within 15 m.
  - Every respawn spot (and every fleeing car's spot in the Police mode) must be **real road**: a raycast down finds the mesh under the spot, the triangle it hit gives the sub-mesh, and its material must be asphalt. This is the same rule the NavMesh baker uses for roads (material name starts with "asphalt", not the "square" paving).
- **Police that keep hitting.** Under 35 m a police car now aims straight at the player and its top speed is capped at the player's speed + 12 m/s, so it stays on the player instead of flying past after a hit. It hits and pushes again and again. If the player still gets behind it, it turns around within 40 m (cooldown 1.5 s) and comes back.
- **Police "next to" the player but never reaching them.** On the minimap the police were right beside the player, but they were on the road **under the flyover** (or above it), so they could never reach the player. Distance was measured flat on the map, so they never counted as "far" and were never brought back. Now the height gap counts heavily: every metre above 2 m adds 15 m to the police's "reach distance". Police on another level are brought back onto the player's road, and they don't try to ram through a bridge.

![Police on the road under the flyover: close on the map, unreachable](Screenshots/113_chase_police_under_flyover.webp)

- **Pursuit assist.** Under 50 m an extra pull towards the player (12–28 m/s², stronger the closer it gets) is added on top of the car physics. Arcade racing games use the same trick, so the police really reach the player and hit them instead of trailing behind.
- **Bug: the police were never brought back, so the player drove alone.** Every respawn spot had to pass many checks: on the NavMesh, same level, joined by road, out of view, open sky, room for the car, asphalt, no police nearby. On many roads (under lamp arms, on meshes whose materials could not be read) every try failed, so the respawn silently did nothing. Now there is a fallback that always works: the game records the **player's own trail** (a point every 0.3 s once the player has moved 3 m). If no other spot passes, the police car is put on a trail point 30–70 m behind the player, facing along the road. The road is right because the player just drove there. New police cars use the same fallback.
- **F3 shows a police debug list:** each police car's distance, what it is doing ("Ramming player", "Following streets", "Back on the player's tail"...) and its BUSTED meter. With it we can see why a chase goes quiet.

![The F3 police debug list](Screenshots/114_police_debug_f3.png)

- **The helicopter** now joins after **15 s** of escape time (it used to come with the second wanted star).

![The helicopter tracking the player](Screenshots/115_chase_helicopter.webp)

- **Calm traffic.** Traffic cars used to pick destinations in any direction, so they made U-turns, weaved and drove back the way they came. Now each picks a far destination (150–300 m) inside a narrow cone ahead (±25°, ±60° if nothing is found), and only takes a route whose first stretch goes the way it is already facing. Traffic drives straight along the road.
- **Bigger UI.** The menus, cards and HUD looked small and left a lot of empty screen. All our neon UI is sized from the screen height. The reference height went from 1080 px to 900 px, so everything is drawn **20 % bigger** at any resolution. The built game already starts in full-screen (Player Settings → Fullscreen Window).

![The main menu with the bigger UI](Screenshots/116_main_menu_bigger_ui.webp)

- **Mode order.** The mode select now lists **Chase, Knockout, Race, You are the Police**, so the Knockout comes second.

![The mode select in the new order](Screenshots/117_mode_select_new_order.webp)

- **Text turned into a white block under the mouse.** Unity's label style has its own *hover* text colour. Our outlined text draws the same label 8 times in black and once in colour, so under the mouse all 9 copies became white. Every style now uses the same colour for hover as for normal.

---

## 7. Code structure

All game code is in `Assets/_Project/Scripts/`, grouped into folders by what it does:

| Folder | Scripts | Purpose |
|---|---|---|
| `Car/` | `SimpleCarController`, `ChaseCamera` | Car physics (throttle, steering, grip, downforce, nitro, acceleration curve, auto-recover), camera views |
| `AI/` | `PoliceChaseAI`, `PoliceSpawner`, `TrafficCar`, `TrafficManager` | Police pathfinding, ramming and busting, interceptors and the warning, civilian traffic |
| `Audio/` | `ProcAudio`, `AudioManager`, `CarAudio` | Generated sounds, listener and volume, each car's engine/siren/crash sounds |
| `VFX/` | `Sparks`, `CarShine`, `CityAtmosphere`, `CarEffects`, `CarFx`, `CameraShake` | Crash sparks, glossy car paint with realtime reflections, wet roads, neon signs and fog |
| `GameModes/Race/` | `RaceManager`, `RaceRoute`, `RaceCheckpoint`, `RaceStartGrid`, `RaceRival`, `RaceRivalSpawner`, `RaceHUDView`, `RaceRouteHUD`, `RaceMinimap`, `RaceResults` | Race mode (by Chantal): route and checkpoints, countdown, AI rivals, race HUD, minimap and leaderboard |
| `Gameplay/` | `Pickup`, `PickupSpawner`, `WantedSystem`, `PoliceHelicopter` | Power-ups and messages, wanted level and near misses, the police helicopter |
| `UI/` | `RaceHUD`, `MainMenu`, `NeonUI`, `GLMinimap` | HUD, menus/options/mode select, shared neon UI style, OpenGL minimap |
| `Core/` | `GameState`, `GameSettings`, `GameModes`, `SceneBrightness` | Game flow (Menu → Playing ⇄ Paused → Busted), saved settings, list of game modes, brightness and post-processing |
| `GameModes/Knockout/` | `KnockoutMode`, `KnockoutAI`, `KnockoutBumper` | Knockout arena, countdown, eliminations and result screen; rival AI; ramming pushes |
| `Editor/` | `CarModelSwapper`, `CityChaseSetup`, `PoliceNavMeshBaker`, `TestTrackBuilder` | Editor tools for building the scenes |

`RaceHUD` adds all the runtime systems automatically when the game starts (the OpenGL minimap, audio, pickups, traffic, police spawner and menus), so a scene only needs the player car, a police car and the HUD, and everything else sets itself up. This makes it easy to create new scenes for the other game modes.

---

## 8. Third-party assets

- ICONIC – Sports Car FREE Vol.02 (player and traffic cars)
- Police Car & Helicopter (police interceptor)
- Demo City by Versatile Studio (city map)
- Low Poly Street Pack

All code, sounds and effects were written for this project. The Knockout arena was modelled by us in Blender.
