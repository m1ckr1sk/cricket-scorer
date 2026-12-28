import { Match } from '../../shared/api';

export interface MatchSelectionResponse {
  playerId: number;
  playerName?: string;
  isPlayingXi: boolean;
  isCaptain: boolean;
  isWicketKeeper: boolean;
}

export interface MatchSetupResponse {
  match: Match;
  homeTeamSelections: MatchSelectionResponse[];
  awayTeamSelections: MatchSelectionResponse[];
  canStart: boolean;
  isLocked?: boolean;
  validationErrors: string[];
}

export interface MatchSetupSelectionRequest {
  playerId: number;
  isPlayingXi: boolean;
  isCaptain: boolean;
  isWicketKeeper: boolean;
}

export interface MatchSetupRequest {
  name: string;
  matchType: string;
  oversPerInnings: number;
  playersPerSide: number;
  ballsPerOver: number;
  venue: string;
  gender: 'male' | 'female';
  ballType: 'Red' | 'White' | 'Pink';
  pitchCondition: 'Green' | 'Dry' | 'Dusty' | 'Flat';
  weatherPreset: 'Sunny' | 'Overcast' | 'Humid' | 'Windy';
  bowlerOverLimit?: number;
  wideRunsValue: number;
  noBallRunsValue: number;
  rebowlNoBalls: boolean;
  rebowlNoBallsInLastOverOnly: boolean;
  rebowlWides: boolean;
  rebowlWidesInLastOverOnly: boolean;
  maxBallsPerBatter?: number;
  maxRunsPerBatter?: number;
  lastManStanding: boolean;
  date: string;
  startTime: string;
  homeTeamId: number;
  awayTeamId: number;
  tossWinnerTeamId?: number;
  tossDecision?: string;
  homeTeamSelections: MatchSetupSelectionRequest[];
  awayTeamSelections: MatchSetupSelectionRequest[];
}

export interface MatchSetupFormState {
  name: string;
  matchType: string;
  oversPerInnings: string;
  playersPerSide: string;
  ballsPerOver: string;
  venue: string;
  gender: 'male' | 'female';
  ballType: 'Red' | 'White' | 'Pink';
  pitchCondition: 'Green' | 'Dry' | 'Dusty' | 'Flat';
  weatherPreset: 'Sunny' | 'Overcast' | 'Humid' | 'Windy';
  bowlerOverLimit: string;
  wideRunsValue: string;
  noBallRunsValue: string;
  rebowlNoBalls: boolean;
  rebowlNoBallsInLastOverOnly: boolean;
  rebowlWides: boolean;
  rebowlWidesInLastOverOnly: boolean;
  maxBallsPerBatter: string;
  maxRunsPerBatter: string;
  lastManStanding: boolean;
  date: string;
  startTime: string;
  homeTeamId: string;
  awayTeamId: string;
  tossWinnerTeamId: string;
  tossDecision: string;
  homeTeamPlayerIds: number[];
  awayTeamPlayerIds: number[];
  homeCaptainId: string;
  awayCaptainId: string;
  homeWicketKeeperId: string;
  awayWicketKeeperId: string;
}

export interface CricsheetMatchDocument {
  meta?: CricsheetMeta;
  info?: CricsheetInfo;
  innings: CricsheetInnings[];
}

export interface CricsheetMeta {
  data_version?: string;
  created?: string;
  revision?: number;
}

export interface CricsheetInfo {
  balls_per_over?: number;
  dates: string[];
  venue?: string;
  teams: string[];
  match_type?: string;
  event?: CricsheetEvent;
  toss?: CricsheetToss;
  outcome?: CricsheetOutcome;
  players: Record<string, string[]>;
  season?: string;
  team_type?: string;
}

export interface CricsheetEvent {
  name?: string;
}

export interface CricsheetToss {
  decision?: string;
  winner?: string;
}

export interface CricsheetOutcome {
  winner?: string;
  result?: string;
  by?: CricsheetOutcomeBy;
}

export interface CricsheetOutcomeBy {
  innings?: number;
  runs?: number;
  wickets?: number;
}

export interface CricsheetInnings {
  team?: string;
  overs: CricsheetOver[];
  forfeited?: boolean;
}

export interface CricsheetOver {
  over?: number;
  deliveries: CricsheetDelivery[];
}

export interface CricsheetDelivery {
  runs?: CricsheetRuns;
  wickets?: CricsheetWicket[];
}

export interface CricsheetRuns {
  total?: number;
}

export interface CricsheetWicket {
  kind?: string;
}

export interface CricsheetImportPreview {
  fileName: string;
  document: CricsheetMatchDocument;
  matchTitle: string;
  venue: string;
  matchType: string;
  dates: string[];
  tossSummary: string;
  resultSummary: string;
  teams: CricsheetImportTeamPreview[];
  innings: CricsheetImportInningsPreview[];
}

export interface CricsheetImportTeamPreview {
  name: string;
  players: string[];
}

export interface CricsheetImportInningsPreview {
  inningsNumber: number;
  teamName: string;
  overCount: number;
  deliveryCount: number;
  totalRuns: number;
  wickets: number;
}
