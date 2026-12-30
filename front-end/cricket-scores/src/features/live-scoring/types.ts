import { Match } from '../../shared/api';

export type { Match };

export interface LivePlayerOption {
  playerId: number;
  playerName: string;
}

export interface LiveBatterState extends LivePlayerOption {
  runs: number;
  balls: number;
  fours: number;
  sixes: number;
  strikeRate: number;
  isOnStrike: boolean;
  hasBatted?: boolean;
  isOut: boolean;
  dismissal?: string;
}

export interface LiveBowlerState extends LivePlayerOption {
  overs: string;
  maidens: number;
  runsConceded: number;
  wickets: number;
  economy: number;
  isCurrent: boolean;
}

export interface LivePartnership {
  batters: string;
  runs: number;
  balls: number;
}

export interface LiveFallOfWicket {
  wicketNumber: number;
  score: number;
  playerName: string;
  over: string;
}

export interface LiveInningsSummary {
  inningsId: number;
  inningsNumber: number;
  battingTeamName: string;
  bowlingTeamName: string;
  runs: number;
  wickets: number;
  overs: string;
  extras: number;
  isComplete: boolean;
}

export interface LiveInningsState extends LiveInningsSummary {
  currentRunRate: number;
  requiredRunRate?: number;
  requiresBowlerSelection: boolean;
  legalBallsInCurrentOver: number;
  striker?: LiveBatterState;
  nonStriker?: LiveBatterState;
  currentBowler?: LiveBowlerState;
  previousBowlerId?: number;
  currentPartnership?: LivePartnership;
  battingScorecard: LiveBatterState[];
  bowlingScorecard: LiveBowlerState[];
  fallOfWickets: LiveFallOfWicket[];
  recentDeliveries: string[];
}

export interface LiveScoreResponse {
  match: Match;
  homeTeamName: string;
  awayTeamName: string;
  canStartInnings: boolean;
  canStartNextInnings: boolean;
  canUndo: boolean;
  endedEarly?: boolean;
  lastDeliveryId?: number;
  targetRuns?: number;
  currentInnings?: LiveInningsState;
  innings: LiveInningsSummary[];
  availableBatters: LivePlayerOption[];
  availableBowlers: LivePlayerOption[];
}

export interface WicketDetails {
  dismissalType: string;
  /** The event the wicket fell on. "Wicket" is a legal ball. */
  ball: 'Wicket' | 'Wide' | 'NoBall' | 'Bye' | 'LegBye';
  runs: number;
  noBallAdditionalType: 'Runs' | 'Byes';
  isNonStrikerOut: boolean;
  nextStriker: '' | 'notOut' | 'incoming';
  fielderId: string;
  secondFielderId: string;
}

export interface PendingDelivery {
  /** Kept when a failed delivery is sent again, so the API can tell that it is the same one. */
  requestId: string;
  /** The last delivery when this one was chosen, so that a ball someone else has scored since is not scored twice. */
  afterDeliveryId: number;
  eventType: string;
  label: string;
  runs?: number;
  noBallAdditionalType?: 'Runs' | 'Byes';
}

export interface InningsScorecardSummary {
  inningsId: number;
  inningsNumber: number;
  battingTeamName: string;
  bowlingTeamName: string;
  runs: number;
  wickets: number;
  overs: string;
  extras: number;
  isComplete?: boolean;
  battingScorecard: LiveBatterState[];
  bowlingScorecard: LiveBowlerState[];
  fallOfWickets: LiveFallOfWicket[];
}

export interface MatchKeyPerformers {
  topScorer?: LiveBatterState;
  bestBowling?: LiveBowlerState;
}

export interface MatchSummaryResponse {
  match: Match;
  homeTeamName: string;
  awayTeamName: string;
  innings: InningsScorecardSummary[];
  keyPerformers: MatchKeyPerformers;
}
