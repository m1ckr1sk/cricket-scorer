import { LiveBatterState, LiveScoreResponse } from './types';

/** How a batter's innings stands, for the batting card. */
export function describeBatter(batter: LiveBatterState, isInningsOver: boolean): string {
  if (batter.dismissal) {
    return batter.dismissal;
  }

  if (batter.isOut) {
    return 'Out';
  }

  if (batter.hasBatted === false) {
    return isInningsOver ? 'Did not bat' : 'Yet to bat';
  }

  return 'Not out';
}

export const isRetiredHurt = (state: LiveScoreResponse, playerId: number) => Boolean(
  state.currentInnings?.battingScorecard.some((batter) => batter.playerId === playerId && !batter.isOut && batter.dismissal)
);

// Sent as "no next batter", for when only batters who retired hurt are left and none can return.
export const NO_BATTER_AVAILABLE = 'none';
