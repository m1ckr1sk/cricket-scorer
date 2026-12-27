# Contributing to Cricket Scorer

Thanks for contributing to Cricket Scorer.

This guide explains how to set up the project, how to structure changes, and what maintainers expect in pull requests.

## Development setup

### Prerequisites

- .NET SDK 10
- Node.js 24 with npm
- Docker Desktop or another PostgreSQL 17 compatible environment

The repository pins:

- .NET via `global.json`
- Node.js via `.nvmrc`

### Recommended local setup

From the repository root:

```powershell
Copy-Item .\.env.example .\.env
# Edit .\.env and replace the placeholder secret values first.
docker compose up --build
```

This starts:

- PostgreSQL as the internal `db:5432` service on the Compose network
- the API on `http://localhost:4000`
- the frontend on `http://localhost:3000`

The Compose database is intentionally not published to the host. If you explicitly need direct host access to PostgreSQL, run it outside the default Compose stack.

The API seeds local development accounts on startup:

- `admin` / `admin123!`
- `scorer` / `scorer123!`

To stop the stack:

```powershell
docker compose down
```

To reset the database as well:

```powershell
docker compose down -v
```

### Running services manually

If you are not using Docker Compose:

1. Start PostgreSQL with the `cricket_score` database and `scoreradmin` user.
2. Apply every file in `database\objects`, in order.
3. Run the API:

```powershell
$env:Accounts__UseDevelopmentPasswords = 'true'
dotnet run --project .\api\WebApi.csproj
```

4. Run the frontend:

```powershell
Set-Location .\front-end\cricket-scores
nvm use 24
npm ci
$env:REACT_APP_API_BASE_URL = 'http://localhost:4000'
npm start
```

Use the header sign-in form before exercising `POST`, `PUT`, or `DELETE` flows.

## Branching workflow

- Branch from `main`.
- Use a short, issue-based branch name where possible.
- Current repository convention is:

```text
issue-<number>-short-description
```

Examples:

- `issue-20-align-match-schema-with-cricsheet`
- `issue-22-add-contributing-guide`

Keep each branch focused on a single issue or tightly related change.

## Coding and formatting conventions

### General

- Keep changes scoped and surgical.
- Follow the existing naming, structure, and formatting in the area you touch.
- Update documentation when behavior, setup, or workflow changes.
- Avoid unrelated cleanup in the same branch.

### Backend

- Follow the current ASP.NET Core patterns in `api`.
- Keep model, service, repository, and controller responsibilities separated.
- Reuse existing helpers and validation patterns where possible.
- Prefer explicit validation over silent fallbacks.

### Frontend

- Follow the existing React + TypeScript patterns in `front-end\cricket-scores`.
- Keep component logic consistent with existing naming and state patterns.
- Do not introduce a new frontend stack or tooling without discussion.
- The frontend is organised into feature folders under `src/features/`. New screens or components should be placed in the appropriate feature folder (`live-scoring`, `match-setup`, `reference-data`) or in a new folder that represents a clearly bounded feature.
- Shared API helpers live in `src/shared/api/index.ts` and auth utilities in `src/shared/auth/`. Prefer extending these over adding feature-level copies.
- `src/App.tsx` is an intentionally thin shell (router, top navigation, auth state). Keep it that way — route additions belong in `src/app/routes.tsx`.

### Database and schema

- Keep schema changes aligned with repository code and tests.
- If you change the schema, also review:
  - API models and repositories
  - integration tests
  - seed data
  - setup documentation

### Current project-specific note

The repository currently has both:

- a setup-oriented flat match summary used by the UI
- a Cricsheet-aligned match document used for schema compatibility work

If you touch match data, be explicit about which surface you are changing and keep them aligned where required.

## Validation

Run the relevant checks for the files you changed.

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

### API

```powershell
dotnet build .\api\WebApi.sln --nologo
```

### Unit tests

```powershell
dotnet test .\api-unit-test\UnitTest.csproj --nologo
```

### Integration tests

Make sure PostgreSQL is running on `127.0.0.1:12345` and the API is already available on `http://localhost:4000`, then run:

```powershell
dotnet test .\api-integration-test\APITest.sln --nologo
```

## Commit messages

Use short, imperative commit messages that describe the outcome of the change.

Good examples:

- `Add contributing guide`
- `Fix CI API startup`
- `Align schema with Cricsheet`

Try to avoid vague messages such as `Updates` or `Fix stuff`.

## Pull requests

When opening a PR:

1. Use a clear title.
2. Summarize the change in a few bullets.
3. Link the issue in the PR body when applicable, for example:

```text
Closes #22
```

4. Mention any schema, seed data, CI, or environment changes explicitly.
5. Keep PRs reviewable in size when possible.

### Review expectations

- Make sure the relevant checks pass before asking for review.
- Respond to review comments with follow-up commits instead of mixing unrelated changes.
- If you make a behavior tradeoff, document it in the PR.

## Issue reporting

When reporting a bug or requesting a feature, include:

- a clear summary
- the affected area (`api`, `front-end`, `database`, CI, docs, etc.)
- steps to reproduce, if it is a bug
- expected behavior
- actual behavior
- any relevant logs, screenshots, or sample payloads

For schema or API changes, include example requests or JSON where helpful.

## Code of conduct

There is currently no `CODE_OF_CONDUCT.md` in this repository.

Until one is added, keep interactions respectful, constructive, and focused on improving the project.
