import { Player, Team } from '../reference-data/types';
import {
  MatchSetupFormState,
  MatchSetupRequest,
  MatchSetupResponse,
  MatchSetupSelectionRequest
} from './types';

export function formatMatchDate(value?: string): string {
  if (!value) {
    return 'No date set';
  }

  const parsedDate = new Date(value);
  return Number.isNaN(parsedDate.getTime()) ? value : parsedDate.toLocaleDateString();
}

export function extractDatePart(value?: string): string {
  return value ? value.slice(0, 10) : '';
}

export function extractTimePart(value?: string): string {
  if (!value) {
    return '';
  }

  const timeMatch = value.match(/T(\d{2}:\d{2})/);
  return timeMatch ? timeMatch[1] : value.slice(11, 16);
}

export function combineDateAndTime(date: string, time: string): string {
  return `${date}T${time}`;
}

export function getTeamName(teams: Team[], teamId?: number): string {
  return teams.find((team) => team.teamId === teamId)?.name ?? 'Unassigned team';
}

export function getTeamClubId(teams: Team[], teamId?: number): number | undefined {
  return teams.find((team) => team.teamId === teamId)?.clubId;
}

export function getEligiblePlayers(players: Player[], teams: Team[], teamId?: number): Player[] {
  const clubId = getTeamClubId(teams, teamId);
  return clubId ? players.filter((player) => player.clubId === clubId) : [];
}

export function createEmptyMatchSetupForm(): MatchSetupFormState {
  return {
    name: '',
    matchType: 'T20',
    oversPerInnings: '20',
    venue: '',
    date: '',
    startTime: '',
    homeTeamId: '',
    awayTeamId: '',
    tossWinnerTeamId: '',
    tossDecision: '',
    homeTeamPlayerIds: [],
    awayTeamPlayerIds: [],
    homeCaptainId: '',
    awayCaptainId: '',
    homeWicketKeeperId: '',
    awayWicketKeeperId: ''
  };
}

export function toMatchSetupFormState(response: MatchSetupResponse): MatchSetupFormState {
  const homePlayingXi = response.homeTeamSelections.filter((selection) => selection.isPlayingXi);
  const awayPlayingXi = response.awayTeamSelections.filter((selection) => selection.isPlayingXi);

  return {
    name: response.match.name ?? '',
    matchType: response.match.matchType ?? 'T20',
    oversPerInnings: response.match.oversPerInnings?.toString() ?? '20',
    venue: response.match.venue ?? '',
    date: extractDatePart(response.match.date),
    startTime: extractTimePart(response.match.startTime),
    homeTeamId: response.match.homeTeamId?.toString() ?? '',
    awayTeamId: response.match.awayTeamId?.toString() ?? '',
    tossWinnerTeamId: response.match.tossWinnerTeamId?.toString() ?? '',
    tossDecision: response.match.tossDecision ?? '',
    homeTeamPlayerIds: homePlayingXi.map((selection) => selection.playerId),
    awayTeamPlayerIds: awayPlayingXi.map((selection) => selection.playerId),
    homeCaptainId: homePlayingXi.find((selection) => selection.isCaptain)?.playerId.toString() ?? '',
    awayCaptainId: awayPlayingXi.find((selection) => selection.isCaptain)?.playerId.toString() ?? '',
    homeWicketKeeperId: homePlayingXi.find((selection) => selection.isWicketKeeper)?.playerId.toString() ?? '',
    awayWicketKeeperId: awayPlayingXi.find((selection) => selection.isWicketKeeper)?.playerId.toString() ?? ''
  };
}

export function buildSelectionRequests(
  playerIds: number[],
  captainId: string,
  wicketKeeperId: string
): MatchSetupSelectionRequest[] {
  return playerIds.map((playerId) => ({
    playerId,
    isPlayingXi: true,
    isCaptain: captainId === playerId.toString(),
    isWicketKeeper: wicketKeeperId === playerId.toString()
  }));
}

export function buildSetupRequest(form: MatchSetupFormState): MatchSetupRequest {
  return {
    name: form.name.trim(),
    matchType: form.matchType.trim(),
    oversPerInnings: Number(form.oversPerInnings),
    venue: form.venue.trim(),
    date: form.date,
    startTime: combineDateAndTime(form.date, form.startTime),
    homeTeamId: Number(form.homeTeamId),
    awayTeamId: Number(form.awayTeamId),
    tossWinnerTeamId: form.tossWinnerTeamId ? Number(form.tossWinnerTeamId) : undefined,
    tossDecision: form.tossDecision || undefined,
    homeTeamSelections: buildSelectionRequests(form.homeTeamPlayerIds, form.homeCaptainId, form.homeWicketKeeperId),
    awayTeamSelections: buildSelectionRequests(form.awayTeamPlayerIds, form.awayCaptainId, form.awayWicketKeeperId)
  };
}
