# Cricket Scorer

[![CI](https://github.com/m1ckr1sk/cricket-scorer/actions/workflows/ci.yml/badge.svg)](https://github.com/m1ckr1sk/cricket-scorer/actions/workflows/ci.yml)

Cricket Scorer is a small full-stack cricket scoring workspace with:

- an ASP.NET Core API in `api`
- xUnit unit tests in `api-unit-test` and integration tests in `api-integration-test`
- a React frontend in `front-end/cricket-scores`
- PostgreSQL schema assets in `database`

## Contributing

See `CONTRIBUTING.md` for development setup, validation commands, branch naming, commit message guidance, and PR workflow.

## Current MVP

- **Pre-match setup workflow:** create a fixture with match type, overs, venue, date, start time, home and away teams, toss winner, and toss decision.
- **Playing XI selection:** assign full home and away XIs, plus one captain and one wicket keeper per side, with readiness feedback before play starts.
- **Club-based setup model:** clubs own teams and players, and match selection is limited to players from each team's club.
- **Supporting management screens:** maintain Club, Team, and Player lists used by the setup flow.
- **JWT authn/authz:** write operations now require login, with `admin` and `scorer` roles and admin-only deletes.
- **Abuse protection:** built-in rate limiting on all write and login endpoints, a global 64 KB request body cap with a 5 MB override for Cricsheet imports, and `[MaxLength]` / `[Required]` constraints on all request models.
- **Live scores landing page:** list saved matches and their current status while the live scoring MVP is still being built.
- **Live scoring MVP:** launch a match-level scoring console, record ball-by-ball events, track score/overs/current players/bowler, undo mistakes, and complete a two-innings chase.
- **Post-match scorecards and summary:** view full batting and bowling scorecards for each innings (runs, balls, 4s, 6s, strike rate, overs, maidens, wickets, economy), fall of wickets, and key performer highlights (top scorer, best bowling figure) from the dedicated Summary navigation section.
- **API-backed validation:** setup create, update, and read endpoints are covered by integration tests and return `Draft`, `TeamsReady`, or `ReadyToStart`.
- **Cricsheet schema support:** dedicated API endpoints can now store and validate full Cricsheet-aligned match documents, including `meta`, `info`, `registry`, and `innings` data.
- **Cricsheet upload workflow:** scorers can upload a Cricsheet JSON file from the setup workspace, review a preview, and import it into the saved match list.

## Repository layout

| Path | Purpose |
| --- | --- |
| `api` | .NET 10 Web API listening on `http://localhost:4000` |
| `api-unit-test` | Fast tests of the scoring rules and other API code, with no database or running service |
| `api-integration-test` | End-to-end API tests that call the running service |
| `front-end/cricket-scores` | React app for live scores, branded match setup, and club-aware team/player management |
| `database` | Schema scripts and local database helper assets |

## API service boundaries

The match API keeps the existing `IMatchService` controller contract, but the implementation is now split into focused services:

- `MatchSetupService` handles match setup validation, squad selection, and readiness responses
- `LiveScoringService` starts innings, records and undoes deliveries, and pauses or ends a match
  - `LiveContextLoader` reads everything recorded about a match into a `LiveContext`
  - `DeliveryRules` builds and checks a delivery without a database, and `LiveScoringEngine` works out the score
  - `LiveResponseBuilder` builds the live and summary responses
- `CricsheetImportService` validates and stores imported Cricsheet documents
- `CricsheetExportService` returns the document of an imported match, or has `CricsheetExport` build one from the deliveries of a match scored here
- `MatchStatusService` handles match state and result transitions

## Prerequisites

- .NET SDK 10
- Node.js 24 with npm
- Docker Desktop or another PostgreSQL 17 compatible instance

The repository pins the expected .NET SDK in `global.json` and the frontend Node.js version in `.nvmrc`.

## Quick start

### Start the full stack with Docker Compose

```powershell
Copy-Item .\.env.example .\.env
# Edit .\.env and replace the placeholder secret values first.
docker compose up --build
```

The compose stack starts:

- PostgreSQL as the internal `db:5432` service on the Compose network
- the API on `http://localhost:4000`
- the frontend on `http://localhost:3000`

The database is not published to the host by default. If you explicitly need host access to PostgreSQL, start it separately with the standalone Docker command below or another local PostgreSQL instance.

To stop it:

```powershell
docker compose down
```

To reset the database as well:

```powershell
docker compose down -v
```

### Start services manually

1. Start PostgreSQL on port `12345` with the `cricket_score` database and `scoreradmin` user.
2. Apply every file in `database\objects`, in order. To run the API without the `Development` environment, also set `Accounts__UseDevelopmentPasswords=true`.
3. Run the API from `api`.
4. Run the frontend from `front-end\cricket-scores`.
5. Sign in from the frontend header before using create, update, or delete actions.
6. Open the setup workspace from the frontend navigation to configure clubs, teams, players, and both playing elevens.

### Start PostgreSQL with Docker

Copy `.env.example` to `.env` and replace the placeholder secret values before starting the stack or the API locally.

```powershell
$env:POSTGRES_PASSWORD = '<your local postgres password>'
$env:JWT_SIGNING_SECRET = '<your local jwt signing secret>'

docker run --name cricket-scorer-postgres `
  -e POSTGRES_DB=cricket_score `
  -e POSTGRES_USER=scoreradmin `
  -e POSTGRES_PASSWORD=$env:POSTGRES_PASSWORD `
  -p 12345:5432 `
  -d postgres:17
```

Wait for the container to become healthy, then load the schema:

```powershell
Get-Content -Raw .\database\objects\V1_0_0_0__scorer.sql |
  docker exec -i -e PGPASSWORD=$env:POSTGRES_PASSWORD cricket-scorer-postgres psql --host=localhost --username=scoreradmin --dbname=cricket_score --set=ON_ERROR_STOP=1
```

### Load UAT data

To reset the database and load a representative set of clubs, teams, players, match setups, and sample scorecard data for acceptance testing:

```powershell
.\database\load-uat-test-data.ps1
```

This uses `database\testinjection.sql` and replaces existing application data in the local schema.
When the compose stack is running, the same command will automatically target the compose-managed `db` service over the internal Docker network and reuse `POSTGRES_PASSWORD` from your shell environment.

### Run the API

```powershell
$env:DbSettings__Password = $env:POSTGRES_PASSWORD
$env:JwtSettings__Secret = $env:JWT_SIGNING_SECRET
dotnet run --project .\api\WebApi.csproj
```

The API reads non-secret defaults from `api\appsettings.json`, expects secrets from environment variables, and listens on `http://localhost:4000`.

### Match setup endpoints

The current MVP adds dedicated setup endpoints on top of the existing match CRUD routes:

- `POST /match/setup` - create a match with setup details and squad selections
- `GET /match/{id}/setup` - read the full setup for an existing match
- `PUT /match/{id}/setup` - update fixture details, team selections, and readiness state. Once scoring starts, only the name, venue, date, start time, ball type, pitch and weather can change

Supporting reference data endpoints include:

- `GET|POST|PUT|DELETE /club`
- `GET|POST|PUT|DELETE /team`
- `GET|POST|PUT|DELETE /player`
- `POST /player/bulk` - add up to 50 players to a club in one request, all or none

### Live scoring endpoints

- `GET /match/{id}/live` - return the live scoring dashboard state for a match
- `POST /match/{id}/live/innings` - start the first or second innings with the opening batters
- `POST /match/{id}/live/delivery` - record the next scoring event
- `POST /match/{id}/live/control` - pause, resume or end a match early
- `POST /match/{id}/live/undo` - remove the most recent recorded delivery, or reopen a match that was ended early

### Match summary endpoint

- `GET /match/{id}/summary` - return the full post-match scorecard and key performers for a match

The summary response includes:

- match metadata and result string
- home and away team names
- per-innings batting scorecard: player name, dismissal, runs, balls, fours, sixes, strike rate
- per-innings bowling scorecard: player name, overs, maidens, runs conceded, wickets, economy
- per-innings fall of wickets: wicket number, score at fall, player name, over
- per-innings extras total
- key performers across all innings: top scorer and best bowling figure

### Authentication

- `POST /auth/login` returns a JWT bearer token. Rate-limited to **10 requests per minute per IP address**.
- `GET /auth/me` returns the authenticated user summary.
- `POST /auth/password` changes the signed-in user's password. The new one must be 12 to 72 characters. Existing sign-ins stay valid until they expire.
- `POST` and `PUT` routes require either the `admin` or `scorer` role. Rate-limited to **30 requests per minute per authenticated user**.
- `DELETE` routes require the `admin` role. Rate-limited to **30 requests per minute per authenticated user**.

The API creates an `admin` and a `scorer` account on startup. It takes their passwords from `Accounts__AdminPassword` and `Accounts__ScorerPassword`, and does not start without them. Each configured password is applied once, so a password changed in the app is kept until the configured one changes.

Local development and CI set `Accounts__UseDevelopmentPasswords=true` instead, which uses these published passwords:

- `admin` / `admin123!`
- `scorer` / `scorer123!`

Never set `Accounts__UseDevelopmentPasswords` on a deployed copy.

### Abuse protection

Three layers of protection are applied to all API endpoints.

#### Rate limiting

The API uses ASP.NET Core's built-in rate limiting middleware with three fixed-window policies:

| Policy | Endpoints | Default limit | Window | Key |
| --- | --- | --- | --- | --- |
| `anonymous-write` | `POST /auth/login` | 10 requests | 60 s | Client IP |
| `authenticated-write` | All authenticated `POST` / `PUT` / `DELETE` | 30 requests | 60 s | Signed-in user |
| `read` | All `GET` requests for matches, clubs, teams, players and statistics | 600 requests | 60 s | Signed-in user, or client IP |

A live scoring page makes 12 requests a minute, so the `read` limit leaves room for about 50 viewers behind one address, such as a club's Wi-Fi.

Failed logins are also limited per account: 10 in 15 minutes, from any address. After that, the account cannot sign in until the 15 minutes are up, even with the right password. A successful login resets the count. Counts are kept in memory, so they restart with the API and would need shared storage if the API ran more than one replica.

The client IP comes from forwarded headers only when the sender is listed in `ProxySettings:TrustedNetworks`, a comma-separated list of addresses and networks. It is empty by default, so the headers are ignored. The Azure template sets it.

Requests that exceed the limit receive an HTTP **429** response:

```json
{ "message": "Too many requests. Please try again later." }
```

All limits are configurable via the `RateLimitSettings` section of `appsettings.json` (or environment variable overrides):

```json
"RateLimitSettings": {
  "AnonymousWritePermitLimit": 10,
  "AnonymousWriteWindowSeconds": 60,
  "FailedLoginPermitLimit": 10,
  "FailedLoginWindowSeconds": 900,
  "ReadPermitLimit": 600,
  "ReadWindowSeconds": 60,
  "AuthenticatedWritePermitLimit": 30,
  "AuthenticatedWriteWindowSeconds": 60
}
```

#### Request size limits

- **Global default:** Kestrel caps all request bodies at **64 KB**.
- **Cricsheet import endpoints** (`POST /match/cricsheet`, `PUT /match/{id}/cricsheet`): override raised to **5 MB** to accommodate full Cricsheet match documents.

nginx lets up to 5 MB through to the API, and the match setup page checks a Cricsheet file before sending it. If you change the 5 MB limit, change it in `MatchController.cs`, `nginx.conf` and `helpers.ts`.

Requests that exceed the limit receive an HTTP **413 Payload Too Large** response.

#### Model validation

All request models carry `[MaxLength]` and `[Required]` constraints that are enforced before the request reaches the service layer. Oversized or malformed fields receive an HTTP **400 Bad Request** with a standard `ValidationProblemDetails` body.

Text limits match the database columns:

| Field | Limit |
| --- | --- |
| Club, team, player, match and venue names | 100 characters |
| Match type | 20 characters |
| Reason for pausing or ending a match | 180 characters |
| Match result | 200 characters |

These fields only accept known values:

- **Toss decision:** `Bat`, `Bowl` or `Field`
- **Dismissal type:** `Bowled`, `Caught`, `Caught and bowled`, `LBW`, `Run out`, `Stumped`, `Hit wicket`, `Hit the ball twice`, `Obstructing the field`, `Timed out`, `Retired hurt`, `Retired not out` or `Retired out`

The match status cannot be set directly. It follows the match setup and the scoring.

Extra runs on one delivery are limited to 10, not counting the wide or no-ball itself. Fielders must be playing for the bowling side.

#### Deleting

Deleting a record that is in use returns **400** with the reason. Deleting one that does not exist returns **404**.

### Cricsheet schema endpoints

The API also supports a Cricsheet-aligned document model for scored matches:

- `POST /match/cricsheet` - validate and create a match from a Cricsheet-style JSON document
- `GET /match/{id}/cricsheet` - read the Cricsheet-style document for a match: the one it was imported with, or one built from its deliveries if it is scored here
- `PUT /match/{id}/cricsheet` - replace the stored Cricsheet-style document for an imported match

The Cricsheet document follows the `meta`, `info`, and `innings` hierarchy from Cricsheet JSON and is covered by integration tests that post sample JSON files through the API. The importer accepts every `1.x` version of the format, including the current `1.3.0`, and supports both Cricsheet's 8-character registry ids and UUID-style ids used by locally generated documents.

### Run the frontend

```powershell
Set-Location .\front-end\cricket-scores
npm ci
npm start
```

The frontend production build defaults to `/api`. For local `npm start` development, set `REACT_APP_API_BASE_URL=http://localhost:4000` before launching the dev server if you want the browser to talk to the API directly.

The current UI includes:

- `/` - live match list with links to live console and scorecard for completed matches
- `/live-scoring/:matchId` - ball-by-ball live scoring console
- `/match-summaries` - list of completed matches with links to scorecards
- `/match-summary/:matchId` - full post-match scorecard: batting table (R, B, 4s, 6s, SR), bowling table (O, M, R, W, ECO), fall of wickets, and key performer highlights
- `/match-setup` - dark, wireframe-aligned match setup workspace with Cricsheet JSON preview/import for scorers
- `/clubs` - list of clubs, and where to add one
- `/clubs/:clubId` - one club with its teams and players. A whole squad can be pasted in at once

The header includes a basic sign-in form so write actions keep working after the API auth lock-down.

The frontend source is organised into feature folders:

| Folder | Contents |
| --- | --- |
| `src/app/routes.tsx` | Centralised route definitions |
| `src/shared/api/` | API base URL, request helpers, shared `Match` type |
| `src/shared/auth/` | `AuthSession` type, `canWrite`/`canDelete` helpers, `AuthPanel` component |
| `src/features/live-scoring/` | `LiveScores`, `LiveScoringDashboard`, `MatchSummariesList`, `MatchSummaryPage`, types |
| `src/features/match-setup/` | `MatchSetup` component, helper functions, types |
| `src/features/reference-data/` | `ClubsPage` and `ClubPage` with their shared form parts, `Club`/`Team`/`Player` types |

`src/App.tsx` is an intentionally thin shell — router, top navigation, and auth state only. New routes belong in `src/app/routes.tsx` and new screens in the appropriate feature folder.

The current frontend does **not** yet provide a dedicated editor for the Cricsheet document model. The Cricsheet-aligned endpoints are currently API-first and validated through integration tests.

## Validation commands

### Frontend

```powershell
Set-Location .\front-end\cricket-scores
nvm use 24
npm ci
$env:CI = 'true'
npm run lint
npm run test:ci
npm run build
```

### API build

```powershell
dotnet build .\api\WebApi.sln --nologo
```

### API unit tests

These need no database or running API:

```powershell
dotnet test .\api-unit-test\UnitTest.csproj --nologo
```

### API integration tests

The integration tests expect:

- PostgreSQL to be running on `127.0.0.1:12345`
- the `cricket_score` database to exist
- the API to already be running on `http://localhost:4000`

Then run:

```powershell
dotnet test .\api-integration-test\APITest.sln --nologo
```

## Continuous integration

The tests are in `.github/workflows/tests.yml`. They run on every pull request, and again on `main` before each deploy. They:

1. install Node.js 24 and .NET 10
2. provision PostgreSQL 17
3. apply the schema script
4. run frontend tests and production build
5. run the .NET unit tests
6. start the API
7. execute the .NET integration tests, including Cricsheet sample validation

## Azure deployment

`.github/workflows/deploy-azure.yml` deploys `main` to Azure once the tests pass. Pull requests also get a what-if check of the Azure changes, from `.github/workflows/ci.yml`.

Deployment setup, required secrets, and the Azure resource layout are documented in `docs/deployment.md`.

## Domain model guidance

The core scoring implementation direction is documented in `docs/core-scoring-domain-model.md`. It defines the recommended match, innings, and ball-event model, plus the current repository gaps that future scoring work should address.

## Current Cricsheet alignment note

Live scoring writes only to the `Innings` and `BallByBall` tables. The Cricsheet document of a match scored here is built from those deliveries each time it is asked for, so the two cannot disagree. The `cricsheet_json` column holds the documents of imported matches. A match scored before this change may still have an old copy there, which is ignored.

The flat match summary fields (`Name`, `MatchType`, `Venue`, etc.) are used by the setup workflow and the frontend. Scorecards come from the `BallByBall` deliveries via `LiveScoringEngine`, or from the Cricsheet document for an imported match.

## Product brief

The product brief and high-level roadmap are documented in `BRIEF.md`.

## Current follow-up items

- Keep the repo on the latest .NET 10 SDK patch as new servicing releases arrive.
