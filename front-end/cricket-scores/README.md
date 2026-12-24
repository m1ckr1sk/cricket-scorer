# Cricket Scorer frontend

## Current UI

The frontend currently provides:

- a live scores landing page at `/`
- a live scoring console at `/live-scoring/:matchId`
- a branded dark match setup workspace at `/match-setup`
- a club directory at `/clubs`
- a club detail workspace at `/clubs/:clubId`
- a nested team/player management flow at `/clubs/:clubId/teams/:teamId`

The setup experience now follows the wireframe direction in `front-end\wireframes`, with a dark emerald theme, a branded top navigation, a game configuration panel, and side-by-side home and away Playing XI selection panels.

## Source structure

```
src/
├── App.tsx                          # App shell: router, top navigation, auth state
├── app/
│   └── routes.tsx                   # Centralised route definitions
├── shared/
│   ├── api/index.ts                 # apiBaseUrl, buildHeaders, apiRequest, Match type
│   └── auth/
│       ├── index.ts                 # AuthSession type, canWrite/canDelete helpers, storage utilities
│       └── AuthPanel.tsx            # Header sign-in / sign-out panel
└── features/
    ├── live-scoring/                # LiveScores, LiveScoringDashboard, MatchSummariesList, MatchSummaryPage, types
    ├── match-setup/                 # MatchSetup component, helper functions, types
    └── reference-data/              # ClubsWorkspace component, Club/Team/Player types
```

Each feature folder is self-contained: types, pure helper functions, and React components all live together under their feature boundary. Shared API and auth utilities are placed under `shared/` so features can import them without circular dependencies.

## Scripts

```powershell
npm start
npm run lint
npm run test:ci
npm run build
```

## API configuration

Production-style builds default to `/api` so the frontend can sit behind a same-origin reverse proxy.

For local `npm start` development, set `REACT_APP_API_BASE_URL` to point at the API directly before starting the dev server.

The app is built with [Vite](https://vite.dev) and tested with [Vitest](https://vitest.dev). The dev server always uses port 3000, because the API only allows cross-origin requests from there.

## Local setup

```powershell
nvm use 24
npm ci
$env:REACT_APP_API_BASE_URL = 'http://localhost:4000'
npm start
```

The frontend expects Node.js 24, matching the repository `.nvmrc` and CI configuration.

For local development, start the API first so the live scores, match setup, and club hierarchy pages can load data.

Create, update, and delete actions now use JWT bearer auth. Sign in from the header before making setup changes.

## Run with Docker Compose

From the repository root:

```powershell
docker compose up --build frontend
```

The compose stack builds the frontend with `REACT_APP_API_BASE_URL=/api` and proxies `/api` to the `api` service before serving the app on `http://localhost:3000`.

Default local/dev accounts:

- `admin` / `admin123!`
- `scorer` / `scorer123!`

## Match setup behavior

The setup flow lets scorers:

- create or load a fixture
- set match type, overs, venue, date, and start time
- assign home and away teams
- manage clubs as the parent context for both teams and players
- capture toss winner and toss decision
- select both Playing XIs
- only pick players from the selected team's club
- assign one captain and one wicket keeper per side
- review readiness feedback before live scoring starts

The live scoring console lets scorers:

- start each innings with the opening batters
- record runs, simple extras, and wickets ball by ball
- review the current score, overs, batters, bowler, partnership, and fall of wicket context
- undo the latest delivery when a common scoring mistake needs correcting

## Current boundary

The frontend still works with the setup-oriented match summary model. The newer Cricsheet-aligned match document endpoints are currently API-only and are exercised by the backend integration tests rather than through a dedicated UI screen.

## Tests

`npm run test:ci` runs the Jest suite once without watch mode, which matches CI.
