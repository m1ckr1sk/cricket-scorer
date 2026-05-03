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
  venue: string;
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
  venue: string;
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
