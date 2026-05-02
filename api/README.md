# Cricket Scorer API

## Run locally

```powershell
dotnet run --project .\WebApi.csproj
```

The API listens on `http://localhost:4000`.

## Prerequisite

- .NET SDK 10

## Configuration

Database settings are read from `appsettings.json`:

- server: `127.0.0.1`
- port: `12345`
- database: `CRICKET_SCORE`
- user: `SCORER_ADMIN`
- password: `SCORER_ADMIN`

The API expects the MySQL schema in `..\database\objects\V1_0_0_0__scorer.sql` to be applied before startup.

## Build

```powershell
dotnet build .\WebApi.sln --nologo
```
