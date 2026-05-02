# Project Brief: Cricket Scoring Application

## 1. Project Overview

**Product Name:** Cricket-Scorer

**Mission:** To provide a high-performance, intuitive digital interface for cricket enthusiasts and officials to manage and score matches with professional-grade accuracy and ease.

## 2. Target Audience

- **Local Club Scorers:** People responsible for official scoring in local or amateur leagues.
- **Cricket Enthusiasts:** Fans who want to keep detailed track of informal or friendly matches.
- **Tournament Organizers:** Users managing small to mid-scale cricket tournaments.

## 3. Core User Flows

### A. Game Initialization

- **Match Configuration:** Define match name, type (T20, ODI, Test, etc.), number of overs, venue, date, and start time.
- **Team Management:** Set up Home and Away teams, including full Playing XI rosters with captaincy and wicket keeper designations.

### B. Live Match Scoring

- **Real-time Ball-by-Ball Tracking:** Log runs (0, 1, 2, 3, 4, 6), extras (Wide, No Ball, Leg Bye, Bye), and wickets.
- **Dynamic Stats Update:** Instant calculation of Strike Rate (SR), Economy Rate (ECO), Current Run Rate (CRR), and Required Run Rate (RRR).
- **Match State Management:** Easy access to "End Over", "Drinks Break", "Partnership", and "Fall of Wicket" events.

### C. Post-Match Analysis

- **Match Summary:** High-level overview of the result and key performers.
- **Detailed Scorecard:** Full breakdown of batting and bowling performances for both innings.
- **Data Visualization:** Graphical representation of the match, including Run Rate Progress and Wagon Wheels for key batsmen.

## 4. Visual Identity & Design System (PitchPerfect)

- **Primary Palette:** Deep Emerald and Stadium Green (#0B3D2E) to evoke a professional pitch feel.
- **Accent Colors:** Vibrant Gold and Red for high-priority actions and state changes (e.g., Wickets).
- **Typography:** Lexend — a clean, modern sans-serif optimized for legibility and numerical clarity.
- **Theme:** Dark Mode by default to reduce eye strain during long scoring sessions and provide a sleek, "pro-broadcast" aesthetic.

## 5. Key Features

- **Smart Validation:** Prevents match start until team rosters are complete.
- **Undo Functionality:** Quick correction of scoring errors via "Undo Last".
- **Dynamic Dashboard:** Prioritizes the current batsman and bowler for rapid focus.
- **Advanced Stats:** Automatically calculates DLS (Duckworth-Lewis-Stern) parameters (planned).

## 6. High-Level Roadmap

### Phase 1 - Platform Foundation

- Consolidate the current API, database, frontend, and test setup into a stable development baseline.
- Strengthen documentation, CI, environment setup, and core data models for Teams, Players, and Matches.
- Establish the initial scoring domain boundaries so later features build on a clear match state model.
- Align the match data shape with the Cricsheet JSON standard so external datasets and cricket tooling can interoperate cleanly with the platform.

### Phase 2 - Match Setup MVP

- Expand match configuration to cover format, overs, venue, date, start time, and toss context.
- Add full team selection workflows for Playing XI setup, captaincy, wicket keeper assignment, and roster validation.
- Improve the pre-match user experience so scorers can set up a fixture quickly and confidently, including the dark wireframe-aligned setup experience described in the PitchPerfect design system.

### Phase 3 - Live Scoring MVP

- Deliver ball-by-ball scoring for runs, extras, wickets, and over progression.
- Surface the live match dashboard with current batters, bowler, score, overs, partnerships, and fall-of-wicket context.
- Add scorer safeguards such as undo, confirmation flows, and validation for illegal match states.
- Build the live-scoring write model around the Cricsheet-style innings, overs, and deliveries hierarchy so scored matches can be exported and reasoned about consistently.

### Phase 4 - Scorecards and Match Summary

- Generate complete batting, bowling, innings, and match summary views from recorded events.
- Support post-match review with key performers, result context, and structured scorecards for both teams.
- Prepare the reporting layer so completed matches are useful beyond live scoring.

### Phase 5 - Insights and Historical Data

- Introduce the historical archive for past matches, player trends, and seasonal statistics.
- Add richer analytics such as run-rate progression and other visual summaries that support analysis.
- Create the foundations for player profiles and longer-term performance tracking.

### Phase 6 - Product Expansion

- Add tournament-oriented workflows for organizing multiple fixtures and surfacing standings context.
- Explore live sharing and cloud sync so matches can be followed across devices and by remote viewers.
- Extend the experience with a mobile-friendly scoring flow and companion app capabilities.

## 7. Longer-Term Opportunities

- **Historical Archive:** Dedicated view for past matches and seasonal player stats.
- **Mobile Companion App:** Optimized mobile interface for on-field scoring.
- **Cloud Sync:** Multi-device synchronization and live sharing of scorecards via web links.
- **Player Profiles:** Detailed career tracking for individual players.
