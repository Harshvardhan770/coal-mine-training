# CoalMineVR — Scenario 2: Controlled Blasting & Misfire Protocol (`scenario2.md`)

This document provides a complete technical and functional reference for **Scenario 2** (`S02_BLASTING`) in **CoalMineVR**, covering the Unity scene, procedural 3D world, 5-phase drill flow, scoring ledger, UI/HUD, procedural audio/haptics, and backend telemetry integration.

---

## 1. Overview & Purpose

**Scenario 02: Controlled Blasting & Misfire Protocol** trains underground coal mine operators in safe shotfiring procedures and post-blast misfire handling aligned with **Directorate General of Mines Safety (DGMS)** standards.

Key architectural traits:
- **Zero-Asset Procedural Engine:** The entire 3D mine tunnel, coal face, drill holes, cables, galvanometer, sentry posts, warning siren, firing shelter, exploder, dust particles, textures, sprites, UI panels, and synthesized audio clips are generated at runtime in C#—no external 3D models, textures, or audio files are required.
- **Mobile-First Touch & Look Controls:** Designed for portrait orientation (`forcePortrait = true`) with drag-to-look camera rotation and tap-to-interact raycasting (`110`-unit minimum touch targets on a `1080×1920` reference canvas).
- **Offline-First Telemetry:** Saves results locally to `PlayerPrefs` and dispatches scores via `BackendSync` to the `TrainerDashboard` backend.

---

## 2. Related Files

| File | Role |
| :--- | :--- |
| [`Assets/Scenes/BlastingMode.unity`](file:///C:/Users/Bramha/CoalMineVR/Assets/Scenes/BlastingMode.unity) | Unity scene containing `BlastingManager` (`BlastingSimulationManager`), `Main Camera`, and `Directional Light` (disabled at runtime by `SetupCamera()`). |
| [`Assets/Scripts/BlastingSimulationManager.cs`](file:///C:/Users/Bramha/CoalMineVR/Assets/Scripts/BlastingSimulationManager.cs) | Complete 1,867-line Scenario 2 simulation engine (world builder, state machine, quizzes, HUD, certificate, audio, haptics, sync). |
| [`Assets/Scripts/MainMenuController.cs`](file:///C:/Users/Bramha/CoalMineVR/Assets/Scripts/MainMenuController.cs) | Launches `BlastingMode` from the Dispatch Console (`blastingSceneName = "BlastingMode"`) and manages shared `PlayerPrefs` (`CMVR_TraineeId`, `CMVR_BackendUrl`). |
| [`Assets/Scripts/BackendSync.cs`](file:///C:/Users/Bramha/CoalMineVR/Assets/Scripts/BackendSync.cs) | Singleton (`DontDestroyOnLoad`) that persists offline logs/queues and `POST`s session results to `/api/sessions`. |

---

## 3. Inspector Configuration (`BlastingSimulationManager`)

### Session
- `traineeName` (`"OPERATOR"`): Neutral role label printed on the debrief certificate.
- `traineeId` (`"EMP-1042"`): Fallback ID; at `Start()`, reads `PlayerPrefs.GetString("CMVR_TraineeId", fallback)`.
- `mainMenuSceneName` (`"MainMenu"`): Target scene for returning to the Dispatch Console.
- `scenarioCode` (`"S02_BLASTING"`): Scenario identifier written to `PlayerPrefs` (`CMVR_LastScenario`) and passed to `BackendSync` via reflection.

### Blasting Parameters
- `circuitResistance` (`4.2f` Ω): Target resistance the galvanometer settles on.
- `okMinOhm` (`2f` Ω) / `okMaxOhm` (`8f` Ω): Approved DGMS circuit continuity tolerance band.
- `resistanceJitter` (`0.15f` Ω): Peak `±` ohm needle/readout jitter before settling.
- `cooldownSeconds` (`20f` s): Accelerated statutory waiting period after a misfire.
- `passPercent` (`0.75f`): Minimum pass threshold (`75%`, i.e., `6 / 8` points).

### Controls
- `lookSensitivity` (`0.12f`): Drag-to-look sensitivity (scaled by `1080f / Screen.width`).
- `forcePortrait` (`true`): Locks `Screen.orientation = ScreenOrientation.Portrait` on start.
- `enableHaptics` (`true`): Enables Android `VibrationEffect` waveform haptics.

---

## 4. Procedural 3D Environment (`BuildWorld`)

All geometry is built under a `BlastingWorld` root using Unity built-in primitive meshes (`Cube`, `Cylinder`, `Sphere`) and procedural Perlin-noise coal/floor textures (`NoiseTex`):

1. **Mine Tunnel Shell (`z = -14` to `16`):**
   - `Floor`, `WallL`, `WallR`, `Roof`, `BackWall`, `Face` (coal face at `z = 15.9`), 34 randomized rock `Lump`s on the ribs, timber sets (`Leg` + `Cap` every `4m`), steel rails (`RailL`, `RailR`), wooden ties, and 4 overhead `Lamp`s with `Point` lights (`range = 12`, `intensity = 3`).
   - Exponential squared fog (`density = 0.028`, temporarily thickened to `0.07` during detonation) and flat ambient lighting (`(0.13, 0.12, 0.11)`).
2. **Coal Face & Misfire Marker (`BuildFace`):**
   - `3×3` grid of drill `Hole`s on the face (`z = 15.38`) with orange leg wires converging into a central `Trunk` cable running back to the shelter (`z = -10.8`).
   - `MisfireMarker` placed on hole #3 (`(1.2, 1.6, 15.3)`), hidden until after detonation.
3. **Galvanometer (`BuildGalvanometer` at `(0.9, 0.95, 8)`):**
   - Steel stand, green meter body, illuminated dial with a green tolerance arc (`2–8 Ω` mapped via `OhmToAngle`: `0 Ω = +50°` to `12 Ω = -50°`), and animated `NeedlePivot`.
4. **Sentry Posts & Warning Siren (`BuildPostsAndSiren`):**
   - 3 sentry poles/flags (`A`, `B`, `C`) at `(-1.7, 0, -1)`, `(1.7, 0, 1.5)`, and `(-1.7, 0, 4)` with red flags that turn green when cleared.
   - `SirenHorn` mounted on `SirenBracket` at `(1.75, 2.2, 0.5)`.
   - All use oversized invisible `TapPad` box colliders (`pad = 0.8f`) for reliable mobile tapping.
5. **Firing Shelter & Exploder (`BuildShelter` at `z = -11.8`):**
   - Steel roof, yellow posts, timber bench, `Exploder` box, green `ShelterSign`, `KeySocket` + animated `FiringKey`, `HandlePivot` + `Handle` lever, and orange `Terminals` (`wiresObj`).
6. **Blast Dust (`BlastDust`):**
   - Non-looping `ParticleSystem` at `(0, 1.6, 14.5)` emitting `160` soft radial dust particles on detonation.

---

## 5. Five-Phase Drill Flow (`Phase` State Machine)

### Phase 1: `CircuitCheck` — Circuit Continuity
- **Camera:** `(0, 1.65, 3.5)`, facing forward toward the galvanometer and coal face.
- **Action:** Tap the glowing **Galvanometer** (`OnGalvTapped`).
- **Behavior:** `CircuitTest()` plays `cBuzz` + `Haptic.Probe`, sweeps the needle from `12 Ω` to `circuitResistance` over `1.8s`, then applies damped Perlin-noise jitter (`±0.15 Ω`) for `1.4s` before settling.
- **Grading:** Awards `L_CIRCUIT` if `circuitResistance` is within `[okMinOhm, okMaxOhm]` (`2–8 Ω`).
- **Quiz (`L_FAULT`):** *Circuit Tolerance* (or *Circuit Fault* if configured outside `2–8 Ω`). Tests understanding that continuity proves the circuit is intact, but the danger zone must still be cleared before connecting the exploder.

### Phase 2: `SirenClearance` — Sentry Clearance & Warning Siren
- **Camera:** Smoothly lerps to `(0, 1.65, -3)`.
- **Action 1:** Tap all 3 glowing **Sentry Posts (`A`, `B`, `C`)** (`OnPostTapped`). Each turns green, plays `cOk` + `Haptic.Clear`, and flashes green. Clearing all 3 awards `L_CLEAR`.
- **Action 2:** Tap the **Warning Siren** (`OnSirenTapped`). Plays looping `cSiren` + `Haptic.Alarm` with a pulsing red screen flash for `3.5s`.
  - *Violation check:* Tapping the siren before all 3 posts are clear triggers `Violation()`.
- **Quiz (`L_RADIUS`):** *Danger Radius (300 m)* — confirms personnel may re-enter only after the blast, all-clear, and post-blast inspection.

### Phase 3: `Detonation` — Arming & Firing from Shelter
- **Camera:** Moves to `(0, 1.62, -8.6)` and rotates `baseYawGoal = 180°` to face the firing shelter/exploder.
- **Action 1:** Tap **KeySocket** (`OnKeyTapped`) to insert `FiringKey` (`KeyRoutine`, plays `cClick` + `Haptic.KeyTurn`).
- **Quiz (`L_PREFIRE`):** *Pre-Firing Check* — confirms all persons are clear, sentries reported, and warning was given before firing.
- **Action 2:** Tap **Firing Handle** (`OnHandleTapped`).
- **Behavior (`Detonation`):**
  1. `3 - 2 - 1` big-text countdown (`0.9s` each) with `cTick` + `Haptic.Tick`.
  2. Handle rotates `55°`.
  3. Synchronized white/amber flash, `cBoom`, `Haptic.Detonation`, camera Perlin shake (`0.5f`), `160` dust particles, lamp flicker (`Flicker()`), and thickened fog (`0.07f`).
  4. **Misfire Trigger:** Red alarm flash (`cBad` + `Haptic.Alarm`), activates `MisfireMarker` on charge `#3`, and transitions to `Phase.Misfire`.

### Phase 4: `Misfire` — Lockdown, Cooling Period & Inspection
- **Action 1:** Tap **Terminals** (`OnWiresTapped`) to disconnect and short-circuit the lead-in wires (`shorted = true`, awards `L_SHORT`, plays `cOk` + `Haptic.Clamp`).
- **Waiting Period:** Starts `cooling = true` for `cooldownSeconds` (`20s`), displaying the `Cooldown` progress bar (`WAITING PERIOD  MM:SS`).
  - *Violation check:* Tapping the misfired hole before short-circuiting or before the cooldown finishes triggers `Violation()`.
- **Action 2:** Once cooldown completes (`cooled = true`), camera moves to `(0, 1.65, 8.5)` facing the coal face. Tap the red glowing **MisfireMarker** (`OnFaceTapped`).
- **Quiz (`L_MISFIRE`):** *Misfired Hole* — refuses drilling into or pulling wires from a misfired charge; requires following the approved misfire procedure under supervision.

### Phase 5: `Debrief` — DGMS Competency Certificate
- Awards `L_DISC` if `violations == 0`.
- Transitions to `Phase.Debrief` and opens the **DGMS Competency Assessment Certificate** (`ShowCert()`).

---

## 6. Scoring & Competency Ledger (8 Points Total)

Each item in `ledger` is worth `1` point (`Score()` sums `pts` out of `8`). Passing requires `pct >= 0.75f` (**6 / 8 = 75%**).

| Index | Code | Competency Label | How Awarded |
| :--- | :--- | :--- | :--- |
| `0` (`L_CIRCUIT`) | `B1` | Circuit continuity tested | Galvanometer settles inside `2–8 Ω` |
| `1` (`L_FAULT`) | `B2` | Fault / tolerance decision (2 - 8 ohm) | Phase 1 Quiz answered correctly |
| `2` (`L_CLEAR`) | `B3` | Danger zone cleared (3 sentry posts) | All 3 sentry posts tapped |
| `3` (`L_RADIUS`) | `B4` | Danger radius and warning siren | Phase 2 Quiz answered correctly |
| `4` (`L_PREFIRE`) | `B5` | Pre-firing safety confirmation | Phase 3 Quiz answered correctly |
| `5` (`L_SHORT`) | `B6` | Wires short-circuited after misfire | Exploder terminals tapped in Phase 4 |
| `6` (`L_MISFIRE`) | `B7` | Misfire approach decision | Phase 4 Quiz answered correctly |
| `7` (`L_DISC`) | `B8` | No procedure violations | `violations == 0` at drill completion |

---

## 7. HUD, Decision Cards & Certificate UI

- **Canvas:** `BlastingHUD` (`ScreenSpaceOverlay`, `sortingOrder = 100`, `1080×1920` reference resolution, `SafeArea` inset handling via `ApplySafeArea()`).
- **Industrial Palette:** Graphite (`#0D0F12`), Bevel (`#2A313D`), Amber (`#FCC721`), Telemetry Cyan (`#38BDF8`), Verified Green (`#2ED573`), Hazard Red (`#EB4D4B`), procedural hazard stripes (`StripeTex`), and corner rivets (`Rivets`).
- **HUD Elements:**
  - **TopBar:** Phase title, `SCENARIO 02 | BLASTING & MISFIRE | TRAINEE <ID>`, elapsed `MM:SS` timer, and live `SCORE X / 8`.
  - **Objective Plate:** Breathing amber outline (`UpdateObjectiveGlow`) that flares whenever `SetObjective()` is called.
  - **Blast Console (`Board`):** Live telemetry readout for `CIRCUIT`, `AREA`, `SIREN`, `EXPLODER`, `MISFIRE`, and `ERRORS`.
  - **MENU Button & Back Key:** Double-tap within `2s` (`"Tap MENU or BACK again to return to Dispatch"`) loads `MainMenu`.
  - **Crosshair & Raycast Hint (`hintT`):** Shows interactive object prompt when looking at a `Hot` collider.
  - **Cooldown Bar & Toast Notifications:** Animated fade-in/out status banners.
- **Decision Card (`BuildCard`):** Modal overlay with shuffled 3-option multiple-choice buttons (`cardMap` Fisher-Yates shuffle), immediate `CORRECT`/`INCORRECT` feedback + explanation (`why`), and `CONTINUE` button.
- **Certificate (`BuildCert`):** Tilted `PASS`/`FAIL` inked stamp, trainee/scenario/score/time/errors summary, `B1–B8` badge list, `SyncPill` status LED, `RETRY DRILL` button, and `RETURN TO DISPATCH` button.

---

## 8. Input, Audio, Haptics & Memory Hygiene

- **Input (`HandleInput`):** Uses Unity's new Input System (`Pointer.current`). Dragging beyond `20px` (`sqrMagnitude > 400f`) rotates `lookYaw` (`[-80°, 80°]`) and `lookPitch` (`[-40°, 40°]`). Releasing without dragging raycasts `Tap(pos)` up to `40m` against `hots`.
- **Button Spring (`PressFx`):** All UI buttons scale to `0.96×` on pointer down and spring back smoothly (`UpdatePressFx`).
- **Procedural Audio (`BuildAudio`, `22050 Hz`):** Synthesizes `click`, `ok`, `bad`, `tick`, `buzz`, `siren`, and `boom` (low-pass filtered noise + decaying `48 Hz` sub-bass sine).
- **Android Haptics (`Buzz`):** Uses `android.os.VibrationEffect.createWaveform` on API 26+ (and `vibrate(long[], int)` below API 26) for 10 distinct patterns (`Tick`, `Probe`, `Clear`, `KeyTurn`, `Detonation`, `Clamp`, `Invalid`, `Alarm`, `Success`, `Failure`), falling back to `Handheld.Vibrate()`.
- **Memory Hygiene:** Every runtime `Texture2D`, `Sprite`, `Material`, and `AudioClip` is registered via `Track()` / `TrackSprite()` into `runtimeAssets` and explicitly destroyed in `OnDestroy()`.

---

## 9. Persistence & Backend Sync

1. **Local `PlayerPrefs` Backup (`SyncResult`):**
   - `CMVR_Blasting_Score`, `CMVR_Blasting_Max`, `CMVR_Blasting_Pct`, `CMVR_Blasting_Pass`, `CMVR_Blasting_Time`, `CMVR_Blasting_TraineeId`, and `CMVR_LastScenario = "S02_BLASTING"`.
2. **Reflection Call to `BackendSync`:**
   - Locates `BackendSync.Instance` via reflection so `BlastingSimulationManager.cs` compiles even if `BackendSync` is absent.
   - Sets string fields/properties (`traineeId`, `scenario`, `mode`) if present, then prefers a 3-arg `SaveAndSyncScore(int, int, string)` overload (passing `scenarioCode`), falling back to `SaveAndSyncScore(int, int)`.
3. **`BackendSync.cs` Handling:**
   - Reads `CMVR_TraineeId` (default `"EMP-1042"`) and `CMVR_BackendUrl` (default `http://localhost:3000/api/sessions`).
   - Normalizes `mode` to `"AR"` or `"VR"` (in `BlastingMode`, `SaveAndSyncScore(sc, total, "S02_BLASTING")` normalizes `modeOverride` to `"VR"` because it does not equal `"AR"`).
   - Appends JSON to `offline_scores.json` and `offline_queue.jsonl`, then flushes the queue via `UnityWebRequest` `POST` to `/api/sessions`.
