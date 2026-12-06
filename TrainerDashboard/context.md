# CoalMineVR — Trainer Dashboard & Telemetry Backend Context

This document provides a complete technical overview of the `TrainerDashboard` subsystem in the **CoalMineVR** project (`C:\Users\Bramha\CoalMineVR\TrainerDashboard`). It is designed to be self-contained so any developer or AI assistant can immediately understand its purpose, architecture, database schema, API contract, frontend UI, Unity integration, and future extension points.

---

## 1. Purpose

**TrainerDashboard** is the telemetry backend, MongoDB persistence layer, and web-based analytics dashboard for the **CoalMineVR** Unity VR/AR coal mine safety training simulator.

It enables safety trainers and supervisors to:
- Receive training session results automatically from Unity VR headsets and AR mobile/tablet clients (`POST /api/sessions`).
- Persist trainee evaluation records in MongoDB (`coalminevr` database).
- Monitor trainee performance, pass/fail compliance (70% safety threshold), VR vs. AR hardware distribution, and chronological score trends in an industrial dark-themed React dashboard.
- Poll for live updates during active training trials (`LIVE SYNC: ON (5s)`).

---

## 2. Directory Structure

```text
TrainerDashboard/
├── .env                          # Local environment config (ignored by git)
├── .env.example                  # Example environment variables (PORT, MONGODB_URI)
├── .gitignore                    # Ignores node_modules/, .env, logs
├── package.json                  # Backend dependencies & scripts (CommonJS)
├── package-lock.json
├── server.js                     # Express API server + Mongoose Session schema/model
└── frontend/
    ├── .gitignore
    ├── .oxlintrc.json            # Oxlint configuration
    ├── index.html                # HTML entry (dark mode, Google Fonts: Chakra Petch, Inter, JetBrains Mono)
    ├── package.json              # Frontend dependencies & Vite scripts (ESM)
    ├── package-lock.json
    ├── README.md                 # Default Vite + React template notes
    ├── vite.config.js            # Vite config (port 5173, /api & /health proxy to localhost:3000)
    ├── public/                   # Static icons (favicon.svg, icons.svg)
    ├── dist/                     # Pre-built production bundle
    └── src/
        ├── main.jsx              # React 19 root mount
        ├── index.css             # Tailwind v4 @theme tokens, custom scrollbars, hazard-stripes, glow utilities
        ├── App.css               # Minimal placeholder CSS
        ├── App.jsx               # Complete dashboard UI, API fetching, demo fallback, charts & table
        └── assets/               # Template SVG/PNG assets
```

---

## 3. Tech Stack

### Backend (`TrainerDashboard/`)
- **Runtime:** Node.js (CommonJS, `"type": "commonjs"`)
- **Framework:** Express `^5.3.0`
- **ODM / Database:** Mongoose `^9.11.4` + MongoDB
- **Middleware:** `cors` `^2.8.6`, `express.json()`, custom request timestamp logger
- **Env Management:** `dotenv` `^18.0.9`

### Frontend (`TrainerDashboard/frontend/`)
- **Framework:** React `^19.3.1` + Vite `^8.3.4` (`@vitejs/plugin-react`)
- **Styling:** Tailwind CSS `^4.3.3` (`@tailwindcss/vite`)
- **Charts:** Recharts `^3.10.1` (`ComposedChart`, `Bar`, `Line`, `PieChart`, `Pie`, `ReferenceLine`)
- **HTTP Client:** Axios `^1.20.0`
- **Icons:** Lucide React `^1.61.0`
- **Linter:** Oxlint `^1.88.0`

---

## 4. End-to-End Architecture & Data Flow

```text
┌─────────────────────────────────────┐
│   Unity VR/AR Client (Assets/Scripts)│
│  - MineSimulationManager.cs         │
│  - BlastingSimulationManager.cs     │
│  - ImageTargetHandler.cs            │
│  - MainMenuController.cs            │
│              │                      │
│              ▼                      │
│        BackendSync.cs               │
│  1. Appends offline_scores.json     │
│  2. HTTP POST /api/sessions         │
└──────────────┬──────────────────────┘
               │ JSON Payload
               ▼
┌─────────────────────────────────────┐
│   Express API Server (server.js)    │
│  - Port: process.env.PORT || 3000   │
│  - Validates via Mongoose Schema    │
└──────────────┬──────────────────────┘
               │
               ▼
┌─────────────────────────────────────┐
│   MongoDB (coalminevr.sessions)     │
│  - Indexed on { timestamp: -1 }     │
└──────────────┬──────────────────────┘
               │ GET /api/dashboard/results
               ▼
┌─────────────────────────────────────┐
│   React Dashboard (App.jsx)         │
│  - Vite Dev Server (port 5173)      │
│  - Falls back to DEMO_SESSIONS if   │
│    backend is offline or DB empty   │
└─────────────────────────────────────┘
```

---

## 5. Backend & Database (`server.js`)

### Environment Variables (`.env` / `.env.example`)
- `PORT`: Server port. `server.js` defaults to `3000` if unset. *(Note: `.env.example` lists `PORT=5000`, whereas the frontend, Vite proxy, and Unity `BackendSync.cs` all default to `3000`.)*
- `MONGODB_URI`: MongoDB connection string. Defaults to `mongodb://127.0.0.1:27017/coalminevr`. Supports local MongoDB or MongoDB Atlas (`mongodb+srv://...`).

### Database Schema (`Session` Model)
Defined in `server.js` using `mongoose.Schema` with `{ versionKey: false }` and an index `{ timestamp: -1 }` for newest-first sorting:

| Field | Type | Required | Constraints / Defaults |
| :--- | :--- | :--- | :--- |
| `traineeId` | `String` | Yes | `trim: true` |
| `mode` | `String` | Yes | `enum: ['AR', 'VR']`, `uppercase: true`, `trim: true` |
| `score` | `Number` | Yes | `min: 0` |
| `totalAnswered` | `Number` | Yes | `min: 0` |
| `deviceModel` | `String` | No | `trim: true`, `default: 'Unknown Device'` |
| `timestamp` | `Date` | No | `default: Date.now` |

### API Endpoints

1. **`GET /health`**
   - Returns service health, Mongoose connection state (`disconnected`, `connected`, `connecting`, `disconnecting`), uptime in seconds, and ISO timestamp.
   - **200 Response:**
     ```json
     {
       "status": "ok",
       "message": "CoalMineVR Backend Service is healthy and operational",
       "database": "connected",
       "uptime": "42s",
       "timestamp": "2026-..."
     }
     ```

2. **`POST /api/sessions`**
   - Accepts a JSON payload from the Unity VR/AR client and saves a `Session` document.
   - **Request Body:**
     ```json
     {
       "traineeId": "EMP-1234",
       "mode": "VR",
       "score": 8,
       "totalAnswered": 10,
       "deviceModel": "Meta Quest 3",
       "timestamp": "2026-..." // optional
     }
     ```
   - **201 Response:** `{ "success": true, "message": "Training session recorded successfully", "data": <savedSession> }`
   - **400 Response:** `{ "success": false, "error": "Validation Error", "details": [...] }`
   - **500 Response:** `{ "success": false, "error": "Internal Server Error", "message": "Failed to record session" }`

3. **`GET /api/dashboard/results`**
   - Fetches all `Session` documents sorted by `timestamp: -1` (newest first).
   - **200 Response:** `{ "success": true, "count": <number>, "data": [<sessions>] }`
   - **500 Response:** `{ "success": false, "error": "Internal Server Error", "message": "Failed to retrieve dashboard results" }`

4. **404 Fallback**
   - Any unmatched route returns `404` with `{ "success": false, "error": "Route not found" }`.

### Lifecycle
- `startServer()` connects to MongoDB first, then starts Express listening on `PORT`. Exits with code `1` if MongoDB connection fails.
- `SIGINT` handler closes the Mongoose connection cleanly before exiting.

---

## 6. Frontend Dashboard (`frontend/src/App.jsx`)

### API Connection & Offline Fallback
- `API_BASE_URL` is `import.meta.env.VITE_API_URL || 'http://localhost:3000'`.
- `vite.config.js` also configures a dev proxy for `/api` and `/health` → `http://localhost:3000`.
- `fetchSessions()` calls `GET ${API_BASE_URL}/api/dashboard/results` with a `4000ms` timeout.
- **Fallback behavior:** If the backend is unreachable **or** the database returns an empty array (`[]`), the UI loads `DEMO_SESSIONS` (6 sample AR/VR records) and sets `isUsingDemo = true` so the dashboard remains inspectable offline.

### Dashboard Sections & Features
1. **Header & Controls:**
   - Branding (`CoalMineVR / Trainer Dashboard`) with industrial hazard-stripe top bar.
   - Connection badge: `API CONNECTED (PORT 3000)` (green) or `OFFLINE / DEMO TELEMETRY` (amber).
   - `LIVE SYNC` toggle: enables/disables silent polling every `5000ms`.
   - Manual `REFRESH` button and offline error banner.

2. **KPI Overview Cards (4 cards):**
   - **Total Sessions:** Count of recorded evaluations.
   - **Average Score:** Mean percentage across all sessions (`Math.round((score / totalAnswered) * 100)`), noting the `70%` benchmark.
   - **Pass Rate:** Percentage and count of sessions with `percentage >= 70`.
   - **Hardware Split:** Count of `VR` vs. `AR` sessions.

3. **Analytics Charts (Recharts):**
   - **Trainee Score Performance Timeline (`ComposedChart`):** Chronological view (oldest to newest) combining bars (green `#4ADE80` for `>= 70%`, red `#F87171` for `< 70%`), a yellow trend `Line`, a dashed `ReferenceLine` at `70%`, and a custom hover tooltip.
   - **AR vs VR Deployment Ratio (`PieChart` Donut):** Displays VR (`#38BDF8`) vs. AR (`#FFD966`) split with total count overlay and percentage breakdown cards.

4. **Trainee Safety Assessment Log (Table):**
   - **Filters:** Text search (matches `traineeId` or `deviceModel`), Mode (`ALL` / `VR` / `AR`), Status (`ALL` / `PASS` ≥70% / `FAIL` <70%).
   - **Columns:** Trainee ID (with 2-char avatar badge), Mode badge, Raw Score (`score / totalAnswered`), Percentage (with progress bar), Status (`SAFETY QUALIFIED` vs. `NEEDS RETRAINING`), Device Model, Formatted Timestamp.
   - Rows below `70%` are highlighted with a red background tint and left border.

---

## 7. Unity Client Integration (`Assets/Scripts/`)

- **`Assets/Scripts/BackendSync.cs`**:
  - Singleton (`BackendSync.Instance`, `DontDestroyOnLoad`).
  - Default `backendUrl = "http://localhost:3000/api/sessions"`.
  - `SaveAndSyncScore(int finalScore, int totalQuestions)`:
    1. Builds `SessionData` (`traineeId`, `mode`, `score`, `totalAnswered`, `deviceModel = SystemInfo.deviceModel`).
    2. **Offline-first:** Appends JSON line to `Application.persistentDataPath + "/offline_scores.json"`.
    3. Sends `POST` request with `Content-Type: application/json` via `UnityWebRequest`.
- **Other Scripts Referencing `BackendSync` / Shared Keys:**
  - `MainMenuController.cs`: Manages `PlayerPrefs` keys `CMVR_TraineeId` and `CMVR_BackendUrl` (default `http://127.0.0.1:3000`) and updates `BackendSync` at runtime.
  - `MineSimulationManager.cs`, `BlastingSimulationManager.cs`, and `ImageTargetHandler.cs`: Call `BackendSync.Instance.SaveAndSyncScore(...)` at the end of training scenarios.

---

## 8. Running Locally

1. **Ensure MongoDB is running** locally on `127.0.0.1:27017` (or set `MONGODB_URI` in `TrainerDashboard/.env`).
2. **Start the Backend API:**
   ```powershell
   cd C:\Users\Bramha\CoalMineVR\TrainerDashboard
   npm install
   npm run dev   # or: npm start
   ```
3. **Start the Frontend Dashboard:**
   ```powershell
   cd C:\Users\Bramha\CoalMineVR\TrainerDashboard\frontend
   npm install
   npm run dev
   ```
4. Open `http://localhost:5173` in a browser.

---

## 9. Known Limitations & Future Work Ideas

- **Port Consistency:** `.env.example` specifies `PORT=5000`, while `server.js` (fallback), `vite.config.js` proxy, `App.jsx` (`API_BASE_URL`), and `BackendSync.cs` all target port `3000`. Keep `PORT=3000` in `.env` unless updating all clients.
- **`BackendSync.cs` Hardcoded Values:** `SaveAndSyncScore(int, int)` currently generates a mock `traineeId` (`"EMP-" + Random.Range(1000, 9999)`) and hardcodes `mode = "VR"`. Future work should read `PlayerPrefs.GetString("CMVR_TraineeId")` and accept `mode` (`"AR"`/`"VR"`) and `scenario` parameters (as anticipated by `BlastingSimulationManager.cs`).
- **Offline Queue Replay:** `BackendSync.cs` writes failed/offline sessions to `offline_scores.json` but does not yet automatically retry syncing them when connectivity returns.
- **Scenario / Module Tracking:** The `Session` schema does not yet store which training scenario (e.g., Blasting, Smoke Maze, Gas Detection) was completed. Adding an optional `scenario` field to `sessionSchema` and the dashboard table/filters is a natural next step.
- **Score Calculation Assumption:** `App.jsx` computes `percentage = Math.round((score / totalAnswered) * 100)`. In `DEMO_SESSIONS`, `score` is e.g. `95` with `totalAnswered: 10` (which yields `950%` if not normalized); real Unity payloads should send raw correct counts (`score <= totalAnswered`) or the backend/frontend should clarify score vs. percentage.
- **Production Serving & Auth:** `server.js` does not currently serve `frontend/dist` via `express.static`, and there is no authentication/CORS restriction on `/api/sessions` or `/api/dashboard/results`.
- **Data Management:** No pagination, date-range filtering, CSV/PDF export, or session deletion/reset endpoints exist yet.
