# Cricket Scorer API

## Current scope

The API currently supports:

- club, team, and player CRUD operations
- match setup create, update, and read flows
- readiness validation for pre-match setup before scoring begins

## Run locally

```powershell
dotnet run --project .\WebApi.csproj
```

The API listens on `http://localhost:4000`.

## Run with Docker Compose

From the repository root:

```powershell
docker compose up --build api
```

The compose stack injects the database settings with container-friendly values, so the API connects to the `db` service on port `3306` instead of the local host override from `appsettings.json`.

## Prerequisite

- .NET SDK 10

## Configuration

Database settings are read from `appsettings.json` and can be overridden with environment variables:

- server: `127.0.0.1`
- port: `12345`
- database: `CRICKET_SCORE`
- user: `SCORER_ADMIN`
- password: `SCORER_ADMIN`

The API expects the MySQL schema in `..\database\objects\V1_0_0_0__scorer.sql` to be applied before startup.

## Match setup endpoints

- `POST /match/setup` creates a match setup in one request.
- `GET /match/{id}/setup` returns the full setup, including selected players and validation state.
- `PUT /match/{id}/setup` updates fixture metadata, toss details, and both team selections.

## Reference data endpoints

- `GET|POST|PUT|DELETE /club`
- `GET|POST|PUT|DELETE /team`
- `GET|POST|PUT|DELETE /player`

## Readiness states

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

## Build

```powershell
dotnet build .\WebApi.sln --nologo
```
