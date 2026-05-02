# Cricket Scorer

[![CI](https://github.com/m1ckr1sk/cricket-scorer/actions/workflows/ci.yml/badge.svg)](https://github.com/m1ckr1sk/cricket-scorer/actions/workflows/ci.yml)

Cricket Scorer is a small full-stack application with:

- an ASP.NET Core API in `api`
- xUnit integration tests in `api-integration-test`
- a React frontend in `front-end/cricket-scores`
- MySQL schema assets in `database`

## Repository layout

| Path | Purpose |
| --- | --- |
| `api` | .NET 10 Web API listening on `http://localhost:4000` |
| `api-integration-test` | End-to-end API tests that call the running service |
| `docs` | Technical notes that define implementation direction for the product |
| `front-end/cricket-scores` | React app for live scores and team management |
| `database` | Schema scripts and local database helper assets |

## Prerequisites

- .NET SDK 10
- Node.js 20 with npm
- Docker Desktop or another MySQL 8 compatible instance

The repository pins the expected .NET SDK in `global.json`.

## Quick start

1. Start MySQL on port `12345`.
2. Apply the schema in `database/objects/V1_0_0_0__scorer.sql`.
3. Run the API from `api`.
4. Run the frontend from `front-end/cricket-scores`.

### Start MySQL with Docker

```powershell
docker run --name cricket-scorer-mysql `
  -e MYSQL_ROOT_PASSWORD=root `
  -e MYSQL_DATABASE=CRICKET_SCORE `
  -e MYSQL_USER=SCORER_ADMIN `
  -e MYSQL_PASSWORD=SCORER_ADMIN `
  -p 12345:3306 `
  -d mysql:8.4
```

Wait for the container to become healthy, then load the schema:

```powershell
Get-Content -Raw .\database\objects\V1_0_0_0__scorer.sql |
  docker exec -i cricket-scorer-mysql mysql -uSCORER_ADMIN -pSCORER_ADMIN CRICKET_SCORE
```

### Run the API

```powershell
dotnet run --project .\api\WebApi.csproj
```

The API is configured via `api/appsettings.json` and listens on `http://localhost:4000`.

### Run the frontend

```powershell
Set-Location .\front-end\cricket-scores
npm ci
npm start
```

The frontend defaults to `http://localhost:4000`. Override that with `REACT_APP_API_BASE_URL` if needed.

## Validation commands

### Frontend

```powershell
Set-Location .\front-end\cricket-scores
npm ci
$env:CI = 'true'
npm run test:ci
npm run build
```

### API build

```powershell
dotnet build .\api\WebApi.sln --nologo
```

### API integration tests

The integration tests expect:

- MySQL to be running on `127.0.0.1:12345`
- the `CRICKET_SCORE` schema to exist
- the API to already be running on `http://localhost:4000`

Then run:

```powershell
dotnet test .\api-integration-test\APITest.sln --nologo
```

## Continuous integration

GitHub Actions is configured in `.github/workflows/ci.yml` to:

1. install Node.js and .NET
2. provision MySQL 8
3. apply the schema script
4. run frontend tests and production build
5. start the API
6. execute the .NET integration tests

## Domain model guidance

The core scoring implementation direction is documented in `docs/core-scoring-domain-model.md`. It defines the recommended match, innings, and ball-event model, plus the current repository gaps that future scoring work should address.

## Product brief

The product brief and high-level roadmap are documented in `BRIEF.md`.

## Current follow-up items

- Keep the repo on the latest .NET 10 SDK patch as new servicing releases arrive.
- `AutoMapper` 13.0.1 and transitive packages pulled in by `MySql.Data` 8.4.0 still report restore advisories and should be reviewed separately.
