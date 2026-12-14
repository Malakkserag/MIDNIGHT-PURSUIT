# MIDNIGHT PURSUIT — New Tasks

We have **two new game modes** to build. The three of you **split them between yourselves however you like**.

> 💡 Tip: the Race mode is bigger than the Police mode, so two people on Race and one on Police may work well.

---

## 🚀 Before you start: set up the project

### 1. Install (one time only)
- **Unity 6000.3.28f1** exactly, **no other version**. In Unity Hub: Installs → Install Editor → Archive.
- **Git**, **Git LFS** and **GitHub Desktop**.

### 2. Clone the repo
1. Open **GitHub Desktop** → File → Clone Repository.
2. Choose **`Malakkserag/MIDNIGHT-PURSUIT`**, or paste the URL: `https://github.com/Malakkserag/MIDNIGHT-PURSUIT`
3. Pick a folder on your computer and click **Clone**.
4. Open **Unity Hub** → Add → Add project from disk → select the project folder.
5. **The first open takes a long time** while Unity builds the `Library` folder. This is normal.

> If Windows shows a "Part of this app has been blocked" pop-up about Unity DLLs, it's harmless. **Don't turn off Windows security.**

### 3. Create your branch
1. In GitHub Desktop, make sure you're on `main` and click **Fetch origin**.
2. Current Branch → **New Branch**, named after you and your mode, for example:
   - `feature/habiba-race`
   - `feature/chantal-race`
   - `feature/adham-police`
3. **Do all your work on this branch, never on `main`.**

### 4. Open your own scene
- In Unity, go to `Assets/_Project/Scenes/Work/` and open **the city scene with your name**:
  - Habiba → `City_Habiba`
  - Chantal → `City_Chantal`
  - Adham → `City_Adham`
- Each one is a full copy of the real game city, with the roads, NavMesh, player car and police, so you can press **Play** and see your work in the real game.
- **Only work in your own scene.** Don't open or edit anyone else's scene or the main `City_Chase` scene.
- (The old `Sandbox_<name>` scenes are the small test map; you can use them for quick tests if you want.)

### 5. Daily workflow
1. **Fetch** → make sure you're on your own branch.
2. Work → press **Ctrl+S** to save the scene.
3. **Commit** with a clear message saying what you did, e.g. `Add race checkpoints`.
4. **Push origin**.
5. When a part is finished and working, open a **Pull Request** into `main`. Malak will review and merge it.

> ⚠️ **Save your scene and close Unity before switching branches.** Always commit each `.meta` file together with its asset, and never delete `.meta` files by hand.

---

## 🏁 Mode 1: Race

**Idea:** the player races against several AI cars. Everyone has to reach the finish line, and a leaderboard appears at the end.

### What's needed
1. **The race route**
   - Choose a route through the current city, with **checkpoints** that cars must pass in order.
   - A clear **start line** and **finish line**.
   - An on-screen **arrow** pointing the player to the next checkpoint.
   - If the player skips a checkpoint, show **"MISSED CHECKPOINT"**.

2. **The start**
   - All cars line up side by side on the start line.
   - A big countdown in the middle of the screen: **3 - 2 - 1 - GO!**
   - Nobody can move before GO.

3. **AI rival cars**
   - **3 to 5 AI cars** that drive through the checkpoints in order.
   - You can use `TrafficCar` and `PoliceChaseAI` as examples, since they already drive along the streets using the NavMesh.
   - Each car gets a **different colour** (the colour variants already exist for the traffic cars).
   - (Optional) If the player gets far ahead, the rivals speed up a little, and if the player falls behind, they slow down. This keeps the race close.

4. **HUD during the race**
   - The player's **current position** (1st / 2nd / 3rd …).
   - **Race time**.
   - (If there are laps) a **lap counter**, e.g. `LAP 2/3`.

5. **The finish**
   - When the player crosses the finish line, show a **leaderboard**: position, each car's name or colour, and its time.
   - Save the player's **best time** (like the best time in the chase mode).
   - **Restart** and **Main Menu** buttons.

---

## 🚓 Mode 2: You Are the Police

**Idea:** the roles flip. The player drives the **police car** and chases cars that are running away.

### What's needed
1. **The player's car**
   - The player drives the **police car** (the model already exists) with the same controls.
   - **Siren and police lights** on.

2. **The fleeing cars**
   - AI cars that **run away from the player** through the city streets.
   - They flee smartly: they keep away from the player, turn through the streets, and don't drive through buildings (they use the NavMesh).
   - Start with one fleeing car. Each time the player catches one, the next one appears.

3. **ARREST**
   - An **ARREST** meter fills while the player rams the fleeing car or stays close to it.
   - This is the **reverse** of the BUSTING meter in the chase mode.
   - When it's full, show **"ARRESTED!"** and the car stops.
   - If the car gets far away, the meter drains again.

4. **HUD during play**
   - The **ARREST meter**.
   - **Time left** (e.g. a 3-minute round).
   - **Number of cars caught**.
   - The fleeing car shows on the **radar and minimap**.

5. **The end**
   - When time runs out, show a screen with the **number of cars caught**.
   - Save the **best score**.
   - **Restart** and **Main Menu** buttons.

---

## 📌 Rules for everyone

1. **Work only in your own scene**: `City_Habiba`, `City_Chantal` or `City_Adham` in `Assets/_Project/Scenes/Work/`.
2. **Use your own branch**, e.g. `feature/habiba-race` or `feature/adham-police`.
3. **Put new code in your mode's folder:**
   - Race: `Assets/_Project/Scripts/GameModes/Race/`
   - Police: `Assets/_Project/Scripts/GameModes/Police/`
4. **Don't edit shared code** (the car, HUD, audio or existing AI) **without asking Malak first**. If you need something from existing code, copy it into your mode's folder or ask.
5. **Don't hard-code positions in scripts.** Start positions, checkpoints and the finish line must be **objects in the scene** (spawn points), so they can be moved or the map changed easily.
6. **Make prefabs** for anything reused (checkpoint, finish line, rival car …) in `Assets/_Project/Prefabs/`.
7. **Take screenshots** while you work, so they can go into the Project Document.
8. When you're done, open a **Pull Request** into `main`. Malak will review and merge it.
