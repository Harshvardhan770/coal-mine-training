# CoalMineVR — Complete Project Context & Technical Architecture

> **Comprehensive Technical Context, Architecture, Implementation Details, and Roadmap**  
> *Project Name:* Coal Mine AR/VR Safety Training & Skill Assessment System  
> *Repository:* `CoalMineVR`  
> *Academic Affiliation:* Department of Computer Science & Engineering (Artificial Intelligence and Machine Learning), Vishwakarma Institute of Technology (VIT), Pune  
> *Project Guide:* Prof. Kalyani Ghuge  
> *Domain Problem Statement:* SIH 2022 Problem Statement **NC737** (Ministry of Coal / Coal India Limited) & Directorate General of Mines Safety (DGMS) Standards  
> *Project Team:*
> - Bramha Vinayak Gulavani (Roll No. 12520068)
> - Krushnansh Sanjay Meher (Roll No. 1252030009)
> - Harshvardhan Shivaji Dhere (Roll No. 1252030014)
> - Atharv Dilip Rahate (Roll No. 1252030026)

---

## 1. Executive Summary & Purpose

Underground coal mining is among the most hazardous industrial environments globally, fraught with risks including roof falls, strata collapses, toxic/explosive gas outbursts (methane $CH_4$, carbon monoxide $CO$), coal dust explosions, and misfired blasting rounds. Standard physical mock drills are expensive, dangerous, logistically complex, and unable to safely reproduce true life-or-death decision pressure.

**CoalMineVR** is a comprehensive, multi-platform XR training and assessment ecosystem designed to bridge this critical safety gap. Delivered as a native Android application paired with an industrial web analytics platform, it provides:
1. **Interactive AR Safety Gear & Hazard Signage Inspection**: Uses augmented reality target recognition to inspect essential personal protective equipment (PPE) and mine hazard signs, complete with animated 3D holograms, interactive quizzes, and competency scoring.
2. **Immersive VR Mine Disaster Drills**: Features a zero-asset procedural simulation engine generating high-stakes hazard scenarios:
   - **Scenario 1: Roof Fall, Toxic Gas Outburst & Blackout Evacuation** (incorporating strata sounding, cave-in retreat, self-rescuer respirator donning, and zero-visibility smoke maze escape).
   - **Scenario 2: Controlled Underground Blasting & Misfire Lockdown Protocol** (circuit galvanometer testing, sentry post clearance, detonation execution, and DGMS misfire cool-down protocols).
3. **Trainer Dashboard & Cloud Analytics**: A full-stack telemetry platform (Node.js/Express, MongoDB, React, Tailwind CSS, Recharts) that collects training session metrics, evaluates trainee performance against DGMS benchmarks, and provides actionable safety insights.

---

## 2. Complete Technology Stack

| Layer | Component | Technologies & Versions | Purpose & Capabilities |
|---|---|---|---|
| **XR Engine** | Game Engine & Pipeline | Unity 6 (`6000.5.10f1` / `6000.x`), Universal Render Pipeline (URP 17.5.0) | Cross-platform rendering, custom procedural shaders, high-performance mobile graphics. |
| **Mobile Runtime** | Target Platform | Android 10+ (API Level 29+), IL2CPP, ARM64 | Optimized for modern Android smartphones (tested on Samsung Galaxy S24 FE). |
| **AR Subsystem** | Computer Vision | Unity AR Foundation 6.5.0, ARCore XR Plugin 6.5.0 | 2D image target tracking, camera pass-through rendering, surface plane detection. |
| **VR Subsystem** | Interaction & VR | XR Interaction Toolkit 3.5.1, OpenXR Plugin 1.17.1, Unity Input System 1.20.0 | Touchscreen virtual joystick, touch-drag look, device gyroscope/IMU sensor tracking. |
| **UI & Audio** | In-Engine Presentation | TextMesh Pro, Procedural Synthesis | Zero-texture UI drawing, procedural brushed metal shaders, synthesized tones & alarms. |
| **Client Data Layer**| Sync & Persistence | C# `UnityWebRequest`, Local JSON Serialization | Offline-first local disk logging (`Application.persistentDataPath`), asynchronous HTTP POST sync. |
| **Backend API** | REST Microservice | Node.js, Express 5.3.0, Mongoose 9.11.4, CORS, Dotenv | Ingestion of trainee session records, health checks, aggregation for the dashboard. |
| **Database** | Session Persistence | MongoDB (Local `127.0.0.1:27017` / MongoDB Atlas Cloud) | Document schema storing scores, pass/fail status, trainee IDs, modes, and timestamps. |
| **Trainer Dashboard**| Web Front-end | React 19.3.1, Vite 8.3.4, Tailwind CSS 4.3.3, Lucide React 1.61.0, Recharts 3.10.1 | Industrial supervisory console with live telemetry, pass-rate trends, and filterable tables. |

---

## 3. Repository Directory Tree

```
CoalMineVR/
├── .git/                                   # Git version control metadata
├── .gitattributes                          # Git LFS configuration for binaries
├── .gitignore                              # Comprehensive Unity & Node ignore patterns
├── .vscode/                                # VS Code project settings & launch configs
├── Assembly-CSharp.csproj                  # Generated C# runtime project file
├── Assembly-CSharp-Editor.csproj           # Generated C# editor project file
├── CoalMineVR.slnx                         # Visual Studio solution file
├── README.md                               # Initial project README documentation
├── context.md                              # Complete technical context and architecture (This file)
│
├── Assets/                                 # Unity project assets and source code
│   ├── ARImages/                           # Reference targets for AR Image Tracking
│   │   ├── CoalMineVRAppIcon.jpg           # Official app branding icon
│   │   ├── DangerSignImage.png             # Target: Underground Danger Sign
│   │   ├── EscapeRouteImage.jpg            # Target: Emergency Escape Route signage
│   │   ├── GasDetectorImage.jpg            # Target: Multi-Gas Atmospheric Detector
│   │   ├── Helmetimage.jpg                 # Target: Miner Safety Helmet
│   │   ├── MaskImage.jpg                   # Target: Gas Mask / Self-Rescuer
│   │   ├── MineAnchorMarker.png            # Physical tracking target for AR-anchored VR walk
│   │   ├── RoofSignImage.jpg               # Target: Fragile / Loose Strata Warning sign
│   │   └── Testing.jpeg                    # Development test target
│   │
│   ├── Prefabs/                            # Reusable Unity prefabs
│   │   ├── Canvas.prefab                   # World-space UI billboard canvas template
│   │   └── Cube.prefab                     # Early AR plane placement test prefab
│   │
│   ├── Resources/                          # Runtime-loaded resource files
│   │   ├── PerformanceTestRunInfo.json     # Performance test metadata
│   │   └── PerformanceTestRunSettings.json # Performance test runner configuration
│   │
│   ├── Scenes/                             # Unity scenes listed in Build Profiles
│   │   ├── MainMenu.unity                  # Scene 0: Industrial Mine Dispatch Console
│   │   ├── ARMode.unity                    # Scene 1: AR Safety Gear & Signage Inspection
│   │   ├── VRMode.unity                    # Scene 2: Scenario 1 - Roof Fall & Toxic Gas Drill
│   │   └── BlastingMode.unity              # Scene 3: Scenario 2 - Controlled Blasting Drill
│   │
│   ├── Scripts/                            # C# source scripts (Core Game Logic)
│   │   ├── BackendSync.cs                  # Offline-first session saver & HTTP sync manager
│   │   ├── BlastingSimulationManager.cs    # Scenario 2 engine: Circuit, Sentries, Detonation, Misfire
│   │   ├── ImageTargetHandler.cs           # AR engine: Image tracking, 3D hologram, UI, quizzes
│   │   ├── MainMenuController.cs           # Main menu controller, procedural styling, mode dialogs
│   │   ├── MineSimulationManager.cs        # Scenario 1 engine: Procedural mine, cave-in, gas, debrief
│   │   ├── PlaceObjectOnPlane.cs           # Plane detection prototype (historical)
│   │   └── SmokeMazeController.cs          # Zero-visibility coal dust maze & escapeway chevrons
│   │
│   ├── Settings/                           # URP render pipeline assets & image tracking libraries
│   │   ├── MineAnchorMarkerLibrary.asset   # XR Reference Image Library for physical walking anchor
│   │   ├── Mobile_Renderer.asset           # URP renderer with AR Background Renderer Feature
│   │   └── UniversalRP-HighQuality.asset   # URP graphics configuration
│   │
│   ├── TextMesh Pro/                       # TextMesh Pro font assets, shaders, style sheets
│   ├── TutorialInfo/                       # Unity template tutorial scripts & assets
│   ├── XR/                                 # OpenXR & ARCore loaders and runtime settings
│   └── XRI/                                # XR Interaction Toolkit settings
│
├── Builds/                                 # Compiled installation packages
│   └── CoalMineVR-Test.apk                 # Compiled Android APK (47.8 MB, ARM64)
│
├── Packages/                               # Unity Package Manager manifest & lock
│   ├── manifest.json                       # Package dependencies (ARCore, OpenXR, URP, Input System)
│   └── packages-lock.json                  # Exact resolved package versions
│
├── ProjectSettings/                        # Unity project global configurations
│   ├── EditorBuildSettings.asset           # Scene build order index (0:MainMenu, 1:AR, 2:VR, 3:Blasting)
│   ├── GraphicsSettings.asset              # Always-included shaders (URP Lit, Unlit, Sprites)
│   ├── ProjectSettings.asset               # Application ID, orientation, bundle version
│   └── TagManager.asset                    # Physics layers and tags
│
└── TrainerDashboard/                       # Full-Stack Supervisor Telemetry Platform
    ├── .env                                # Backend environment configuration
    ├── .env.example                        # Example environment template
    ├── .gitignore                          # Node & frontend build ignore rules
    ├── package.json                        # Backend npm dependencies (Express, Mongoose, CORS)
    ├── package-lock.json                   # Backend lockfile
    ├── server.js                           # Express REST API server & MongoDB connection
    │
    └── frontend/                           # React + Vite Single Page Application
        ├── index.html                      # HTML entry point with industrial styling
        ├── package.json                    # Frontend dependencies (React 19, Tailwind, Recharts)
        ├── package-lock.json               # Frontend lockfile
        ├── vite.config.js                  # Vite configuration & proxy definitions
        ├── public/                         # Public assets & icons
        └── src/                            # React application source code
            ├── App.jsx                     # Core industrial monitoring dashboard UI
            ├── App.css                     # Component style overrides
            ├── index.css                   # Tailwind CSS imports & base styles
            ├── main.jsx                    # Application DOM mounting script
            └── assets/                     # Dashboard branding graphics
```

---

## 4. In-Depth Component Architecture

### 4.1. Main Menu: Mine Dispatch Console (`MainMenuController.cs`)
- **Visual Design**: Procedural industrial aesthetic without requiring static image textures. Employs brushed-metal plates, simulated hairline machined edges, structural rivet heads, blueprint monitoring grid, and high-contrast safety yellow (`#FCC721`) accents.
- **Orientation & Layout**: Forced portrait mode adapted dynamically to `Screen.safeArea` to gracefully handle hardware notches, camera cutouts, and OS navigation gestures.
- **Dispatch Console Identity**: Displays operational state (`SYSTEM STATUS: ONLINE`, `OPR: EMP-1042`), station name (`SURFACE CONTROL ROOM`), and a real-time system clock.
- **Module Navigation**:
  - **AR Equipment Inspection**: Launches `ARMode` for PPE identification and safety quizzes.
  - **VR Disaster Drills Modal**: Allows trainers/trainees to select between:
    - *Scenario 01: Roof Fall & Toxic Gas*: Prompts a deployment dialog allowing choice between **Standard Virtual Movement** (on-screen virtual joystick + drag/gyro look) or **AR Marker Tracking** (`MineAnchorMarker.png` anchored walk).
    - *Scenario 02: Controlled Blasting*: Launches `BlastingMode` for pyrotechnic safety protocols.
- **System Hardening**: Double-tap Android back key prevention against accidental app termination; animated toast notifications; automated `EventSystem` injection.

---

### 4.2. AR Mode: Equipment & Hazard Inspection (`ImageTargetHandler.cs`)
- **AR Tracking Pipeline**: Implements `ARTrackedImageManager` from AR Foundation 6. Tracks six distinct domain-specific targets:
  1. `Helmetimage.jpg` (**Safety Helmet**): Head protection against rockfall impacts.
  2. `MaskImage.jpg` (**Gas Mask / Self-Rescuer**): Respiratory seal and filter maintenance.
  3. `DangerSignImage.png` (**Danger Sign**): Hazard demarcation and supervisor escalation.
  4. `RoofSignImage.jpg` (**Roof Collapse Warning**): Strata instability recognition and retreat.
  5. `EscapeRouteImage.jpg` (**Emergency Escape Route**): Intake airway evacuation path memorization.
  6. `GasDetectorImage.jpg` (**Multi-Gas Atmospheric Detector**): Detection of $CH_4$, $CO$, and $O_2$.
- **Interactive 3D Hologram**: Scanning the gas detector spawns an interactive 3D model featuring an oscillating LCD readout for methane, carbon monoxide, and oxygen, accompanied by a blinking alert LED. Trainees tap the hologram to calibrate the device.
- **Augmented UI Reticle**: Four dynamic corner brackets and an animated vertical scan line replace static viewfinders.
- **Quiz Engine**:
  - Automatically activates after a short acquisition delay ($2.5\text{ s}$).
  - Presents DGMS-aligned safety questions with randomized answer positioning.
  - Generates procedural audio tones (lock-on chirp, selection tap, correct chime, error buzz) and device haptics.
- **Gear Checklist & Completion Modal**: A slide-out drawer tracks inspection status across all items (`Not Seen`, `Inspected`, `Passed`, `Failed`). Upon inspecting all equipment, a debrief summary calculates percentage score and rating, invoking `BackendSync.cs`.

---

### 4.3. VR Scenario 01: Roof Fall & Toxic Gas (`MineSimulationManager.cs` & `SmokeMazeController.cs`)
- **Zero-Asset Procedural World Generation**: Generates 3D tunnel drifts, cross-cuts, wooden timber sets, steel roof bolts, iron haulage rails, ventilation gates, and particulate dust entirely through C# math and procedural meshes at runtime.
- **Multi-Method Movement Engine**:
  - Virtual floating joystick (left half of screen) for forward, backward, and strafe motion.
  - Drag-to-look (right half of screen) coupled with real-time phone gyroscope / IMU tracking.
  - Desktop developer controls: WASD/arrows movement, mouse look, and developer debug teleport GUI.
  - Physical room-scale walking via AR marker tracking (`PlayerPrefs: CMVR_UseMarker`).
- **5-Phase Emergency Evacuation Sequence**:
  1. **Phase 1: Shift Walk-In & Strata Sounding**:
     - Trainee walks down haulage drift to an inspection barrier.
     - **Check 1**: Use sounding rod on exposed roof strata. Trainee evaluates sound feedback (solid vs. drummy/loose) and chooses to advance or call for immediate roof support.
  2. **Phase 2: Strata Failure & Cave-In**:
     - Violent subterranean tremors shake the camera; particulate dust explodes from the ceiling.
     - Massive boulder collapse seals the haulage drift.
     - **Check 2**: Trainee has a critical $7\text{ s}$ window to retreat under timbered safety supports.
  3. **Phase 3: Toxic Gas Leak & Hypoxia Sprint**:
     - Ruptured strata releases lethal concentrations of methane ($CH_4$) and carbon monoxide ($CO$).
     - Main electrical circuit breaker trips, causing a lighting blackout; emergency klaxon sounds.
     - **Check 3**: Trainee must sprint to the refuge bay and don the self-contained self-rescuer before the $25\text{ s}$ hypoxia oxygen countdown elapses.
  4. **Phase 4: Zero-Visibility Smoke Maze (`SmokeMazeController.cs`)**:
     - Dense coal dust surge blinds the trainee.
     - Trainee must navigate by aligning with retro-reflective world-space green escape chevrons while monitoring an emergency air reserve gauge ($45\text{ s}$).
     - **Check 4**: At the T-junction cross-cut, trainee must determine the correct airway (fresh intake airway leading to shaft vs. toxic return airway).
  5. **Phase 5: Shaft Evacuation & DGMS Debrief**:
     - Trainee reaches the hoisting cage landing, rings the emergency shaft bell, and ascends to surface.
     - Evaluates 4 competency points ($25\text{ pts}$ each $\rightarrow 100\text{ pts}$ total), renders a DGMS safety certificate, and syncs results to the dashboard backend.

---

### 4.4. VR Scenario 02: Controlled Blasting (`BlastingSimulationManager.cs`)
- **Procedural Blasting Face Environment**: Dynamically generates blast face, shot holes, firing cables, galvanometer test bench, sentry roadblocks, and electronic exploder unit.
- **Structured 5-Stage Protocol**:
  1. **Circuit Continuity Test**: Trainee inspects the circuit resistance using an animated galvanometer needle ($4.2\,\Omega$ reading). Trainee must identify acceptable tolerance ($2\text{--}8\,\Omega$) and answer fault contingency questions.
  2. **Danger Sentry & Siren Clearance**: Trainee must clear 3 perimeter sentry posts stationed at roadway entries and sound the $300\text{ m}$ audible warning siren.
  3. **Pre-Firing Safety & Key Detonation**: Trainee inserts the exploder security key, confirms all pre-firing clearance checks, and turns the handle to initiate detonation.
  4. **Misfire Protocol Lockdown**:
     - Simulates an incomplete detonation (misfire).
     - Trainee must immediately disconnect and short-circuit the lead-in wires.
     - Enforces an accelerated mandatory cooling waiting period ($20\text{ s}$).
     - Trainee approaches face for inspection and answers DGMS misfire investigation protocols.
  5. **Competency Debriefing**: Calculates final score across an 8-item procedural ledger, issues PASS/FAIL status ($75\%$ threshold), and saves data locally and remotely.

---

### 4.5. Telemetry & Data Layer (`BackendSync.cs`)
- **Offline-First Resilience**: Designed specifically for low-connectivity underground or industrial field environments.
- **Local Persistence**: Whenever a session is finished, the session payload is appended as JSON Lines to `Application.persistentDataPath + "/offline_scores.json"`.
- **Remote Dispatch**: Asynchronously dispatches HTTP `POST` requests to the central Express server. If offline, the request fails gracefully without blocking the user or crashing the game.
- **Session Data Model**:
  ```json
  {
    "traineeId": "EMP-1042",
    "mode": "VR",
    "score": 75,
    "totalAnswered": 100,
    "deviceModel": "Samsung SM-S711B"
  }
  ```

---

### 4.6. Backend Service (`TrainerDashboard/server.js`)
- **Architecture**: Lightweight Node.js service running Express 5 and Mongoose 9.
- **Database Schema**:
  - `traineeId` (String, required, indexed)
  - `mode` (String, enum: `['AR', 'VR']`, required)
  - `score` (Number, min: 0, required)
  - `totalAnswered` (Number, min: 0, required)
  - `deviceModel` (String, default: `'Unknown Device'`)
  - `timestamp` (Date, default: `Date.now`, indexed descending)
- **API Endpoints**:
  - `GET /health`: Service health, uptime, and database connection state (`connected`, `disconnected`, etc.).
  - `POST /api/sessions`: Ingestion endpoint for Unity client payloads with schema validation.
  - `GET /api/dashboard/results`: Returns all recorded sessions sorted newest first for dashboard telemetry.

---

### 4.7. Trainer Dashboard Frontend (`TrainerDashboard/frontend/`)
- **Architecture**: Single Page Application built with React 19, Vite, and Tailwind CSS.
- **Analytics Visualizations (Recharts)**:
  - *Composed Timeline Chart*: Combines daily training volume bars with a 70% passing threshold benchmark line.
  - *Mode Distribution Pie Chart*: Compares AR inspection sessions against VR emergency drills.
  - *Metric KPI Cards*: Total sessions completed, overall pass rate percentage, average score percentage, and active hardware breakdown.
- **Operational Features**:
  - Live auto-polling toggle with configurable frequency.
  - Multi-criteria filtering: search by Trainee ID / Employee code, filter by Mode (`ALL`, `VR`, `AR`), and filter by Status (`PASS`, `FAIL`).
  - Graceful fallback: If backend or database is unreachable, seamlessly switches to `DEMO_SESSIONS` telemetry with a persistent warning banner.

---

## 5. What Has Been Completed vs. What Is Remaining

### Completed Features & Milestone Achievements

| Subsystem | Completed Feature | Verification Status |
|---|---|---|
| **Main Menu** | Industrial Mine Dispatch Console v3 styling (brushed steel, yellow accents, safe-area layout) | Verified in Unity Editor & Android Build |
| **Main Menu** | Dynamic modal dialogs for VR scenario selection & AR marker walk option | Fully functional |
| **AR Mode** | 6 Image Target tracking (`Helmet`, `Mask`, `Danger`, `Roof`, `Escape`, `GasDetector`) | Verified on physical device (Galaxy S24 FE) |
| **AR Mode** | Animated 3D holographic Multi-Gas Detector with oscillating LCD & LED | Fully functional |
| **AR Mode** | Shuffled DGMS quiz engine, scoring logic, procedural audio feedback & haptics | Fully functional |
| **AR Mode** | Slide-out gear inspection checklist and final completion certificate modal | Fully functional |
| **VR Mode** | Zero-asset procedural mine generation (tunnels, timber sets, rails, particulate dust) | Fully functional |
| **VR Mode** | Scenario 1: Roof sounding test, cave-in tremor, toxic gas blackout, self-rescuer sprint | Fully functional |
| **VR Mode** | Smoke Maze: Zero-visibility coal dust storm, retro-reflective chevrons, air gauge | Fully functional |
| **VR Mode** | Cap-lamp navigation, T-junction airway choice, shaft cage evacuation & DGMS debrief | Fully functional |
| **VR Mode** | Dual control mode: Virtual on-screen joystick/gyro look OR physical AR marker walk | Fully functional |
| **VR Mode** | Scenario 2: Galvanometer circuit test, sentry roadblocks, firing key, misfire cooldown | Fully functional |
| **Data Layer**| Offline-first local JSON storage (`offline_scores.json`) & background HTTP sync | Fully functional |
| **Backend** | Express 5 + Mongoose REST API (`/health`, `/api/sessions`, `/api/dashboard/results`) | Tested & operational |
| **Dashboard** | React 19 + Vite + Tailwind + Recharts supervisory telemetry portal with filters | Fully functional with live API & demo fallback |
| **Build** | Compiled Android APK (`Builds/CoalMineVR-Test.apk`, 47.8 MB) | Build generated successfully |

---

### Remaining Work & Future Roadmap

| Priority | Feature / Task | Current Status | Description & Recommended Next Steps |
|---|---|---|---|
| **High** | **In-App Trainee Identification** | Partially hardcoded (`EMP-1042` / random) | Add an input field on the Main Menu allowing trainees to enter their actual Mining Employee ID or badge number prior to launching drills. |
| **High** | **Automated Offline Sync Queue Replay** | Append-only offline log | Implement an automated background routine in `BackendSync.cs` that reads stored records from `offline_scores.json` and flushes unsent records when connectivity is restored. |
| **Medium** | **In-App Backend IP Configuration** | Hardcoded/Inspector `localhost` URL | Provide a settings modal on the Main Menu where the trainer can type the local PC Wi-Fi IP (e.g. `http://192.168.1.5:3000`) without recompiling the app. |
| **Medium** | **Stereoscopic VR Mode (Google Cardboard / Mobile VR Headset)** | Monoscopic phone look | Add a dual-viewport split-screen stereoscopic camera option for phone-holder VR headsets. |
| **Medium** | **Additional Hazard Scenarios** | 2 Scenarios Completed | Implement Scenario 3: *Underground Inundation / Water Inrush* and Scenario 4: *Conveyor Belt Friction Fire*. |
| **Low** | **Production Deployment & Dockerization** | Local development | Add `Dockerfile` and `docker-compose.yml` to bundle MongoDB, Express API, and the React frontend for automated one-click cloud deployment. |

---

## 6. How to Run, Test, and Deploy

### 6.1. Running the Unity Project
1. Open **Unity Hub** $\rightarrow$ **Add project from disk** $\rightarrow$ select `c:\Users\Bramha\CoalMineVR`.
2. Ensure **Unity 6000.5.10f1** (or compatible Unity 6) is selected with **Android Build Support** (NDK & OpenJDK).
3. Open `Assets/Scenes/MainMenu.unity`.
4. In **Project Settings** $\rightarrow$ **Editor Build Settings**, ensure scenes are registered in order:
   - Index 0: `Assets/Scenes/MainMenu.unity`
   - Index 1: `Assets/Scenes/ARMode.unity`
   - Index 2: `Assets/Scenes/VRMode.unity`
   - Index 3: `Assets/Scenes/BlastingMode.unity`
5. Press **Play** in the Unity Editor to test using keyboard/mouse (WASD to walk, mouse to look, F or Click to interact).

### 6.2. Building & Deploying to Android Phone
1. Connect an ARCore-supported Android device with **USB Debugging** enabled.
2. In Unity, go to **File $\rightarrow$ Build Profiles**.
3. Select **Android** platform $\rightarrow$ select target device under **Run Device**.
4. Click **Build And Run** (output APK will be stored in `Builds/`).

### 6.3. Running the Backend Service
```bash
cd TrainerDashboard
# Install dependencies (first time only)
npm install

# Start in development mode (auto-reload)
npm run dev

# Or start in production mode
npm start
```
*Health Check*: Open `http://localhost:3000/health` in your browser.

### 6.4. Running the Trainer Dashboard Frontend
```bash
cd TrainerDashboard/frontend
# Install dependencies (first time only)
npm install

# Start Vite development server
npm run dev
```
*Dashboard URL*: Open `http://localhost:5173` in your browser.

---

## 7. Compliance & Regulatory References
- **SIH 2022 Problem Statement NC737**: Augmented and Virtual Reality Based Safety Training in Underground Coal Mines (Coal India Limited).
- **DGMS (Directorate General of Mines Safety) Circulars & Coal Mines Regulations (CMR 2017)**:
  - *CMR 123 & 124*: Precautions against noxious and inflammable gases ($CH_4$, $CO$).
  - *CMR 104*: Support of workings and systematic strata testing.
  - *CMR 160--175*: Handling of explosives, danger zones, sentry clearance, and misfire safety waiting periods.

