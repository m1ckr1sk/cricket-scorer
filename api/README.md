# Cricket Scorer API

## Current scope

The API currently supports:

- JWT login with `admin` and `scorer` roles
- club, team, and player CRUD operations
- match setup create, update, and read flows
- readiness validation for pre-match setup before scoring begins
- Cricsheet-aligned match document create, update, and read flows
- live ball-by-ball scoring with innings management and undo
- post-match scorecard and summary views derived from scored events

## Run locally

```powershell
dotnet run --project .\WebApi.csproj
```

The API listens on `http://localhost:4000`.

## Run with Docker Compose

From the repository root:

```powershell
Copy-Item .\.env.example .\.env
# Edit .\.env and replace the placeholder secret values first.
docker compose up --build api
```

The compose stack injects the database settings and JWT signing secret from `.env`, so the API connects to the `db` service on port `5432` instead of the local host override from `appsettings.json`.
PostgreSQL stays internal to the Compose network in this mode and is not published to the host by default.

## Prerequisite

- .NET SDK 10

## Configuration

Database settings are read from `appsettings.json` and can be overridden with environment variables:

- server: `127.0.0.1`
- port: `12345`
- database: `cricket_score`
- user: `scoreradmin`
- password: provide `DbSettings__Password` from your local environment or `.env`

CORS settings are also read from configuration:

- allowed frontend origins: `http://localhost:3000` by default
- override or extend with `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, and so on

JWT settings are also read from `appsettings.json` and support environment overrides:

- secret: provide `JwtSettings__Secret` from your local environment or `.env`
- issuer
- audience
- expiry minutes

When `Accounts__UseDevelopmentPasswords` is `true`, as it is in the `Development` environment and Docker Compose, the API creates two accounts on startup:

- `admin` / `admin123!`
- `scorer` / `scorer123!`

Otherwise it needs `Accounts__AdminPassword` and `Accounts__ScorerPassword`.

The API expects every file in `..\database\objects` to be applied, in order, before startup.

## Authentication endpoints

- `POST /auth/login` returns a bearer token for valid credentials.
- `POST /auth/password` changes the signed-in user's password.
- `GET /auth/me` returns the current authenticated username and role.

## Authorization rules

- `GET` endpoints remain public.
- `POST` and `PUT` endpoints require `admin` or `scorer`.
- `DELETE` endpoints require `admin`.

## Match setup endpoints

- `POST /match/setup` creates a match setup in one request.
- `GET /match/{id}/setup` returns the full setup, including selected players and validation state.
- `PUT /match/{id}/setup` updates fixture metadata, toss details, and both team selections.
  - Once scoring starts, the teams, players, toss and rules are locked, and `isLocked` is true in the response. The name, venue, date, start time, ball type, pitch and weather can still change, and the status is kept.
  - `PUT /match/{id}` follows the same rule. It cannot change the status.

## Cricsheet schema endpoints

- `POST /match/cricsheet` validates and stores a Cricsheet JSON document, in any `1.x` version of the format. Fields the app does not use, such as reviews and powerplays, are kept and returned when the match is read back.
- `GET /match/{id}/cricsheet` returns the Cricsheet document for a match: the one it was imported with, or one built from its deliveries if it is scored here. A match scored here can be imported again once it is finished or ended early.
  - Players who share a name are told apart with a number, for example `J Smith (2)`. Teams that share a name get their club's name in front.
  - `non_striker` is left out when the last batter is batting alone.
- `PUT /match/{id}/cricsheet` replaces the stored Cricsheet document for an imported match. It is refused for a match scored here.

The Cricsheet document models:

- `meta.data_version`, `meta.created`, and `meta.revision`
- `info` fields such as `balls_per_over`, `dates`, `teams`, `match_type`, `team_type`, `season`, `registry`, `players`, `toss`, and `outcome`
- `innings` with nested `overs`, `deliveries`, delivery `runs`, `extras`, and `wickets`

Sample Cricsheet payloads used by the integration suite live under `api-integration-test\Samples\Cricsheet`.

## Reference data endpoints

- `GET|POST|PUT|DELETE /club`
- `GET|POST|PUT|DELETE /team`
- `GET|POST|PUT|DELETE /player`
- `POST /player/bulk`

## Live scoring endpoints

- `GET /match/{id}/live` — returns the current scoring dashboard state including innings summary, active batters, current bowler, recent deliveries, and available player options.
- `POST /match/{id}/live/strike` — swaps the two batters at the crease, so the chosen one faces the next delivery. Undoing a delivery puts whoever faced it back on strike.
- `POST /match/{id}/live/innings` — starts the first or second innings with the chosen opening striker and non-striker. Repeating the request before the first ball changes nothing.
- `POST /match/{id}/live/delivery` — records the next ball event (runs, wide, no-ball, bye, leg-bye, or wicket) and advances the innings state. The bowler of the previous over cannot bowl the next one, and the bowler is fixed once an over's first delivery is recorded, including a wide or no-ball.
  - Send `afterDeliveryId`, the `lastDeliveryId` that the scorer was looking at (0 if there was none). If someone else has scored or undone a ball since, this one is refused with status 409.
  - Send a new UUID as `requestId` with each delivery, and the same one when trying again. A repeat is not scored: it returns the current state.
  - A no-ball counts as a ball faced by the batter; a wide does not. Byes and leg byes are not charged to the bowler, so they do not prevent a maiden.
  - `Runs` takes 0 to 6 runs.
  - A `Wicket` is a legal ball with a `dismissalType`. For a wicket off a wide, no-ball, bye or leg bye, send that event with a `dismissalType` instead. A batter can be stumped or out hit wicket off a wide, hit the ball twice off a no-ball, and run out or obstructing the field off anything.
  - `runs` with a run out or obstructing the field are the runs completed before the wicket. Other dismissals allow none.
  - `dismissedBatterId` says who is out, and is the striker if left out. The non-striker can only be run out, obstruct the field or retire.
  - `nextStrikerId` says who faces the next ball. Send it after a run out, because the runs do not show which end the wicket fell at.
  - `nextBatterId` is required when a batter is out or retires, unless the innings ends with that ball or nobody is yet to bat.
  - A `Wicket` with the dismissal type `Retired hurt` counts as neither a wicket nor a ball. The batter stays in the available batters and can be chosen again as `nextBatterId`. If only batters who retired hurt are left, leaving out `nextBatterId` means none can return: the innings ends, or the remaining batter carries on alone when last man standing is on.
- `POST /match/{id}/live/undo` — removes the most recently recorded delivery and reverts the innings state. If the match was ended early (`endedEarly` is true), it reopens the match instead and keeps every delivery. It is refused while the match is paused.
  - The body is optional. Send `deliveryId` (the response's `lastDeliveryId`) or `reopen: true` to say what to undo, so a repeated request does not undo anything else.
- `POST /match/{id}/live/control` — changes the match with an `action`:
  - `Pause` needs a `reason`, returned as `match.pauseReason`. Only matches in progress can be paused.
  - `Resume` returns the match to live play or the innings break, wherever it was paused.
  - `End` needs a `reason`, which becomes the result. A finished match refuses deliveries, strike changes and new innings.

The live response includes batter stats (runs, balls, fours, sixes, strike rate) and bowler stats (overs, maidens, runs conceded, wickets, economy).

## Match summary endpoint

- `GET /match/{id}/summary` — returns the full post-match scorecard and key performers for a completed or in-progress match.

The summary response structure:

| Field | Description |
| --- | --- |
| `match` | Full match entity including status and result string |
| `homeTeamName`, `awayTeamName` | Team display names |
| `innings[].battingScorecard` | Per-batter: name, dismissal, R, B, 4s, 6s, SR. In batting order, then those who have not batted (`hasBatted` is false) |
| `innings[].bowlingScorecard` | Per-bowler: name, O, M, R, W, ECO |
| `innings[].fallOfWickets` | Wicket number, score, player name, and over at fall |
| `innings[].extras` | Total extras for the innings |
| `keyPerformers.topScorer` | Batter with most runs across all innings |
| `keyPerformers.bestBowling` | Bowler with most wickets (runs conceded as tiebreaker) |

The summary data is derived deterministically from the `BallDelivery` event stream via `LiveScoringEngine`, so it stays consistent with the live scoring dashboard.



- `Draft` - required fixture fields or squad selections are still incomplete.
- `TeamsReady` - the core fixture and squads are in place, but the full start conditions are not yet met.
- `ReadyToStart` - the match has enough validated setup data to move into live scoring.

## Setup validation summary

The match setup flow currently validates:

- match name, format, overs, venue, date, and start time
- different home and away teams
- every team belonging to a valid club
- every player belonging to a valid club
- exactly 11 selected players in each Playing XI
- selected players belonging to the same club as the team they are representing
- exactly one captain and one wicket keeper per side
- toss winner limited to one of the participating teams
- toss decision present before a match is considered ready to start

The Cricsheet schema flow validates:

- required `meta`, `info`, and `innings` structure
- a Cricsheet JSON `1.x` version, with `actual_delivery` on every delivery from `1.2.0`
- ISO date formatting for `meta.created` and `info.dates`
- team, player, registry, toss, and outcome consistency
- innings/overs/deliveries hierarchy
- delivery run totals and extras breakdowns
- wicket participants and fielder references

## Build

```powershell
dotnet build .\WebApi.sln --nologo
```

## Unit tests

The scoring rules are covered here. No database or running API is needed.

```powershell
dotnet test ..\api-unit-test\UnitTest.csproj --nologo
```

## Integration tests

```powershell
dotnet test ..\api-integration-test\APITest.sln --nologo
```

The integration suite now covers both:

- login and route authorization behaviour
- the existing setup-oriented match endpoints
- the Cricsheet-aligned document endpoints with valid and invalid sample JSON files

## Intentional transitional design

The existing setup endpoints still return the flat match summary used by the current UI. For an imported match, the Cricsheet-aligned document is stored alongside that summary so the application can add schema compatibility now without forcing an immediate rewrite of the setup frontend and legacy summary list.
