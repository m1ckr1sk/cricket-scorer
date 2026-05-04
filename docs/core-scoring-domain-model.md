# Core scoring domain model

This note defines the recommended scoring domain model for Cricket Scorer so future API, database, and frontend work can build on a shared implementation direction.

## Goals

- make live scoring the core domain of the product
- define the minimum domain boundaries needed for match setup, scoring, and scorecards
- identify where the current repository already aligns with the model and where it does not

## Current implementation note

The repository now includes a **Cricsheet-aligned match document** stored alongside the existing flat setup summary:

- the setup UI and setup endpoints still use the summary fields on `Match`
- the new Cricsheet document captures `meta`, `info`, `registry`, and `innings` in the Cricsheet JSON v1.1.0 hierarchy
- this is an intentional transitional state so schema compatibility can land before the live-scoring UI and persistence are fully rewritten around the new structure

## Domain boundaries

The application should be treated as three connected domains:

| Domain | Responsibility | Primary outputs |
| --- | --- | --- |
| Match setup | Create the fixture, configure format/rules, and select the playing sides | Match metadata, team selection, toss/start readiness |
| Live scoring | Record every legal and illegal ball event, wicket, and innings transition | Ball event stream, current score, current batters/bowler, innings state |
| Reporting | Present scorecards, summaries, archive views, and analytics derived from scored events | Scorecards, match summary, trends, visualizations |

For the MVP, **live scoring should be the source of truth**. Scorecards and summaries should be derived from scored events, not treated as independent manually maintained records.

## Core aggregates and entities

### 1. Match

`Match` should be the aggregate root for the overall fixture.

Recommended fields:

- `MatchId`
- `Name`
- `Format` (T20, ODI, Test, custom)
- `ScheduledStart`
- `Venue`
- `OversPerInnings`
- `BallLimitPerOver`
- `HomeTeamId`
- `AwayTeamId`
- `TossWinnerTeamId`
- `TossDecision`
- `Status`
- `ResultSummary`

Responsibilities:

- track whether the match is still being configured, ready to start, in progress, completed, or abandoned
- define the rules that innings and scoring must follow
- coordinate which innings is active

### 2. Match team selection

The current `Team` and `Player` entities are reusable master data. Match-specific participation should be modeled separately.

Recommended match-scoped entities:

- `MatchTeam`
- `MatchSquadMember`

Recommended fields:

- `TeamRole` (`Home`, `Away`)
- `IsCaptain`
- `IsWicketKeeper`
- `IsInPlayingXi`
- `BattingOrder`
- `BowlingEligibility`

Responsibilities:

- connect reusable teams and players to a specific match
- validate that both sides have complete playing XIs before the match can start

### 3. Innings

`Innings` should be the aggregate root for active scoring state.

Recommended fields:

- `InningsId`
- `MatchId`
- `SequenceNumber`
- `BattingTeamId`
- `BowlingTeamId`
- `TargetRuns`
- `Runs`
- `Wickets`
- `CompletedOvers`
- `BallsIntoCurrentOver`
- `Extras`
- `CurrentStrikerPlayerId`
- `CurrentNonStrikerPlayerId`
- `CurrentBowlerPlayerId`
- `Status`

Responsibilities:

- own the current score and match context during play
- enforce over progression and innings completion rules
- anchor ball events, partnerships, and fall-of-wicket projections

### 4. Ball event

`BallEvent` should be treated as the atomic scoring record and the long-term source of truth.

Recommended fields:

- `BallEventId`
- `InningsId`
- `OverNumber`
- `BallNumberInOver`
- `DeliveryOrdinal`
- `StrikerPlayerId`
- `NonStrikerPlayerId`
- `BowlerPlayerId`
- `RunsOffBat`
- `ExtraType`
- `ExtraRuns`
- `IsLegalDelivery`
- `WicketType`
- `DismissedPlayerId`
- `FielderPlayerId`
- `CommentaryNote`
- `RecordedAt`
- `SequenceNumber`

Responsibilities:

- record every delivery attempt, including wides and no-balls
- preserve scoring history in order
- allow downstream scorecards and summaries to be rebuilt deterministically

### 5. Derived read models

These should be treated as projections, not primary write models:

- batting scorecard
- bowling scorecard
- partnership summary
- fall of wicket
- match summary

They may be cached in tables later for performance, but they should be derivable from `BallEvent` plus the surrounding match and innings state.

## State model

### Match states

Recommended initial states:

1. `Draft` - match metadata is incomplete
2. `TeamsReady` - squads and roles are complete
3. `ReadyToStart` - toss and opening selections are complete
4. `InProgress` - at least one innings has started
5. `InningsBreak` - one innings is complete but the match is not
6. `Completed` - result is final
7. `Abandoned` - started but not completed normally
8. `Cancelled` - never started

Recommended transitions:

- `Draft -> TeamsReady`
- `TeamsReady -> ReadyToStart`
- `ReadyToStart -> InProgress`
- `InProgress -> InningsBreak`
- `InningsBreak -> InProgress`
- `InProgress -> Completed`
- `ReadyToStart -> Cancelled`
- `InProgress -> Abandoned`

### Innings states

Recommended initial states:

1. `NotStarted`
2. `Active`
3. `OverBreak`
4. `Completed`
5. `Closed`

For the MVP, `OverBreak` can remain implicit in the UI if needed, but `NotStarted`, `Active`, and `Completed` should be explicit.

## Scoring workflow

### Pre-match

1. Create the match and its rules.
2. Assign both participating teams.
3. Confirm playing XIs and match roles.
4. Capture toss outcome and starting sides.
5. Move the match to `ReadyToStart`.

### During live scoring

1. Open the current innings.
2. Record one `BallEvent` at a time.
3. Recalculate innings totals, striker rotation, bowler rotation, and wicket state.
4. Publish derived scorecard and dashboard projections.
5. Close the innings when wickets, overs, declaration, or target conditions are met.

### Post-match

1. Finalize the result.
2. Generate scorecards and summary views.
3. Archive the match for historical and analytical features.

## MVP implementation boundaries

The initial live-scoring implementation should include:

- match setup sufficient to define format, venue, date, overs, and participating sides
- playing XI selection with captain and wicket keeper designation
- one active innings at a time
- ordered `BallEvent` writes for runs, extras, wickets, and over progression
- undo of the most recent scoring action
- derived scoreboard, partnership, and fall-of-wicket views
- end-of-innings and end-of-match completion rules

The following should remain outside the first scoring slice unless needed immediately:

- DLS calculation
- wagon wheels and advanced graphics
- tournament tables
- cloud sync and shared spectator views
- mobile-specific optimized workflows

## Gap analysis against the current repository

| Area | Current state | Gap to close |
| --- | --- | --- |
| Match model | `Match` stores setup summary fields and an attached Cricsheet JSON document | No gap — the Cricsheet document is now the primary write model for live scoring |
| Team setup | `Team` and `Player` exist as standalone records | Missing match-specific squad selection, captaincy, wicket keeper, and batting order |
| Live scoring source of truth | Live scoring writes every delivery and innings event to both the `BallDelivery`/`MatchInnings` tables and the Cricsheet JSON document simultaneously. The Cricsheet document is kept in sync on `StartInnings`, `RecordDelivery`, and `UndoLastDelivery` | Still need to fully migrate scorecard derivation to read from the Cricsheet document rather than the `BallDelivery` table |
| Scorecards | Batting and bowling scorecards are derived from the `BallDelivery` event stream via `LiveScoringEngine` and exposed at `GET /match/{id}/summary` | No gap — fours, sixes, maiden overs, fall of wickets, and key performers are all computed from scored events. Future step: derive from the Cricsheet document directly |
| Match state transitions | Match status transitions (`Draft` → `TeamsReady` → `ReadyToStart` → `Live` → `InningsBreak` → `Completed`) are enforced by the service layer, now split across `MatchSetupService`, `LiveScoringService`, `CricsheetService`, and `MatchStatusService` behind the existing `MatchService` facade | No explicit state machine entity yet; transitions still rely on coordinated application-service logic rather than a dedicated domain state machine |
| Frontend | Scorecard and summary pages are implemented at `/match-summaries` and `/match-summary/:matchId` | Remaining gaps: richer analytics such as run-rate progression charts and player history views |
| API surface | Live scoring endpoints exist; `GET /match/{id}/summary` exposes the full post-match scorecard | Still need task-oriented live-scoring enhancements such as declaration, DLS, and innings-break management |

## Recommended next implementation slices

1. ✅ Promote the Cricsheet-aligned document from stored schema representation to the primary live-scoring write model. *Live scoring now writes every innings, delivery, and undo event to the Cricsheet JSON document in addition to the `BallDelivery`/`MatchInnings` tables. The match outcome is also written to the Cricsheet document when scoring completes.*
2. ✅ Introduce match-specific team selection and roster validation that map cleanly into `info.players` and `registry.people`. *(selection model exists; Cricsheet document is now initialised from the playing XI on innings start)*
3. ✅ Add innings and ordered delivery write workflows around a single active innings flow.
4. ✅ Build derived scoreboard and scorecard projections from the Cricsheet-style delivery stream. *(batting, bowling, fall-of-wickets, and key performers are derived from `BallDelivery` events via `LiveScoringEngine` and exposed at `GET /match/{id}/summary`)*
5. Migrate scorecard and summary derivation to read directly from the Cricsheet document rather than the `BallDelivery` table, completing the transition to a single source of truth.
6. Layer richer reporting and history features on top of the event-backed model, including run-rate progression charts, player career stats, and tournament context.
