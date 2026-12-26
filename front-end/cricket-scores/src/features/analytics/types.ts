export interface PlayerBattingStats {
  playerId: number;
  playerName: string;
  clubName: string;
  matches: number;
  innings: number;
  notOuts: number;
  totalRuns: number;
  highScore: number;
  average: number;
  ballsFaced: number;
  strikeRate: number;
  fifties: number;
  hundreds: number;
  fours: number;
  sixes: number;
}

export interface PlayerBowlingStats {
  playerId: number;
  playerName: string;
  clubName: string;
  matches: number;
  overs: string;
  maidens: number;
  runsConceded: number;
  wickets: number;
  average: number;
  economy: number;
  bestBowling: string;
}

export interface SkippedMatch {
  matchId: number;
  name: string;
}

export interface PlayerAnalyticsResponse {
  batting: PlayerBattingStats[];
  bowling: PlayerBowlingStats[];
  skippedMatches?: SkippedMatch[];
}
