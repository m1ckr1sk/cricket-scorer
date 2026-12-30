import { LiveBatterState } from './types';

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
