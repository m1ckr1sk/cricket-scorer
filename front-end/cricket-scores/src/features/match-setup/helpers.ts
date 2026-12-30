import { Player, Team } from '../reference-data/types';
import {
  CricsheetDelivery,
  CricsheetImportInningsPreview,
  CricsheetImportPreview,
  CricsheetMatchDocument,
  MatchSetupFormState,
  MatchSetupRequest,
  MatchSetupResponse,
  MatchSetupSelectionRequest
} from './types';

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
    playersPerSide: '11',
    ballsPerOver: '6',
    venue: '',
    gender: 'male',
    ballType: 'Red',
    pitchCondition: 'Green',
    weatherPreset: 'Sunny',
    bowlerOverLimit: '',
    wideRunsValue: '1',
    noBallRunsValue: '1',
    rebowlNoBalls: true,
    rebowlNoBallsInLastOverOnly: false,
    rebowlWides: true,
    rebowlWidesInLastOverOnly: false,
    maxBallsPerBatter: '',
    maxRunsPerBatter: '',
    lastManStanding: false,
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

  const rules = response.match.matchRules;

  return {
    name: response.match.name ?? '',
    matchType: response.match.matchType ?? 'T20',
    oversPerInnings: response.match.oversPerInnings?.toString() ?? '20',
    playersPerSide: (rules?.playersPerSide ?? 11).toString(),
    ballsPerOver: (rules?.ballsPerOver ?? 6).toString(),
    venue: response.match.venue ?? '',
    gender: rules?.gender ?? 'male',
    ballType: rules?.ballType ?? 'Red',
    pitchCondition: rules?.pitchCondition ?? 'Green',
    weatherPreset: rules?.weatherPreset ?? 'Sunny',
    bowlerOverLimit: rules?.bowlerOverLimit?.toString() ?? '',
    wideRunsValue: (rules?.wideRunsValue ?? 1).toString(),
    noBallRunsValue: (rules?.noBallRunsValue ?? 1).toString(),
    rebowlNoBalls: rules?.rebowlNoBalls ?? true,
    rebowlNoBallsInLastOverOnly: rules?.rebowlNoBallsInLastOverOnly ?? false,
    rebowlWides: rules?.rebowlWides ?? true,
    rebowlWidesInLastOverOnly: rules?.rebowlWidesInLastOverOnly ?? false,
    maxBallsPerBatter: rules?.maxBallsPerBatter?.toString() ?? '',
    maxRunsPerBatter: rules?.maxRunsPerBatter?.toString() ?? '',
    lastManStanding: rules?.lastManStanding ?? false,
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
    playersPerSide: Number(form.playersPerSide) || 11,
    ballsPerOver: Number(form.ballsPerOver) || 6,
    venue: form.venue.trim(),
    gender: form.gender,
    ballType: form.ballType,
    pitchCondition: form.pitchCondition,
    weatherPreset: form.weatherPreset,
    bowlerOverLimit: form.bowlerOverLimit ? Number(form.bowlerOverLimit) : undefined,
    wideRunsValue: Number(form.wideRunsValue) || 1,
    noBallRunsValue: Number(form.noBallRunsValue) || 1,
    rebowlNoBalls: form.rebowlNoBalls,
    rebowlNoBallsInLastOverOnly: form.rebowlNoBalls ? false : form.rebowlNoBallsInLastOverOnly,
    rebowlWides: form.rebowlWides,
    rebowlWidesInLastOverOnly: form.rebowlWides ? false : form.rebowlWidesInLastOverOnly,
    maxBallsPerBatter: form.maxBallsPerBatter ? Number(form.maxBallsPerBatter) : undefined,
    maxRunsPerBatter: form.maxRunsPerBatter ? Number(form.maxRunsPerBatter) : undefined,
    lastManStanding: form.lastManStanding,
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

export function isJsonFile(file: File): boolean {
  return file.name.toLowerCase().endsWith('.json') || file.type.toLowerCase().includes('json');
}

/** The most the API accepts. Also set in nginx.conf and MatchController.cs. */
const maxCricsheetBytes = 5 * 1024 * 1024;

/** Measures what would be sent, which is smaller than the file if that is spaced out for reading. */
export function checkCricsheetSize(fileName: string, document: CricsheetMatchDocument) {
  const bytes = new Blob([JSON.stringify(document)]).size;
  if (bytes > maxCricsheetBytes) {
    throw new Error(`${fileName} is too large to import. Matches can be up to 5 MB.`);
  }
}

export function readTextFile(file: File): Promise<string> {
  if (typeof file.text === 'function') {
    return file.text();
  }

  return new Promise((resolve, reject) => {
    const reader = new FileReader();

    reader.onload = () => {
      if (typeof reader.result === 'string') {
        resolve(reader.result);
        return;
      }

      reject(new Error('The selected file could not be read as text.'));
    };

    reader.onerror = () => {
      reject(reader.error ?? new Error('The selected file could not be read.'));
    };

    reader.readAsText(file);
  });
}

export function parseCricsheetJson(text: string): CricsheetMatchDocument {
  let parsed: unknown;

  try {
    parsed = JSON.parse(text);
  } catch {
    throw new Error('The selected file is not valid JSON.');
  }

  if (!parsed || typeof parsed !== 'object') {
    throw new Error('The selected file must contain a Cricsheet JSON object.');
  }

  const document = parsed as CricsheetMatchDocument;

  if (!document.info || !Array.isArray(document.info.teams) || !Array.isArray(document.innings)) {
    throw new Error('The selected file does not look like a Cricsheet match document.');
  }

  return document;
}

export function buildCricsheetImportPreview(fileName: string, document: CricsheetMatchDocument): CricsheetImportPreview {
  const info = document.info;
  const teams = info?.teams ?? [];
  const eventName = info?.event?.name?.trim();
  const matchTitle = eventName
    ? `${teams[0] ?? 'Unknown Team'} vs ${teams[1] ?? 'Unknown Team'} - ${eventName}`
    : teams.length === 2
      ? `${teams[0]} vs ${teams[1]}`
      : fileName;

  return {
    fileName,
    document,
    matchTitle,
    venue: info?.venue?.trim() || 'Venue not supplied',
    matchType: info?.match_type?.trim() || 'Unknown match type',
    dates: info?.dates ?? [],
    tossSummary: buildTossSummary(document),
    resultSummary: buildResultSummary(document),
    teams: teams.map((teamName) => ({
      name: teamName,
      players: info?.players?.[teamName] ?? []
    })),
    innings: (document.innings ?? []).map((innings, index) => buildInningsPreview(innings, index + 1))
  };
}

function buildTossSummary(document: CricsheetMatchDocument): string {
  const toss = document.info?.toss;

  if (!toss?.winner && !toss?.decision) {
    return 'Toss details not supplied';
  }

  if (!toss?.winner) {
    return `Toss decision: ${toss.decision}`;
  }

  return `${toss.winner} won the toss${toss.decision ? ` and chose to ${toss.decision.toLowerCase()}` : ''}`;
}

function buildResultSummary(document: CricsheetMatchDocument): string {
  const outcome = document.info?.outcome;

  if (!outcome) {
    return 'Result not supplied';
  }

  if (outcome.winner) {
    if (outcome.by?.innings === 1 && outcome.by.runs) {
      return `${outcome.winner} won by an innings and ${outcome.by.runs} runs`;
    }

    if (typeof outcome.by?.runs === 'number') {
      return `${outcome.winner} won by ${outcome.by.runs} runs`;
    }

    if (typeof outcome.by?.wickets === 'number') {
      return `${outcome.winner} won by ${outcome.by.wickets} wickets`;
    }

    return `${outcome.winner} won`;
  }

  return outcome.result?.trim() || 'Result not supplied';
}

function buildInningsPreview(
  innings: CricsheetMatchDocument['innings'][number],
  inningsNumber: number
): CricsheetImportInningsPreview {
  const deliveries = (innings.overs ?? []).flatMap((over) => over.deliveries ?? []);

  return {
    inningsNumber,
    teamName: innings.team?.trim() || `Innings ${inningsNumber}`,
    overCount: innings.overs?.length ?? 0,
    deliveryCount: deliveries.length,
    totalRuns: deliveries.reduce((total, delivery) => total + (delivery.runs?.total ?? 0), 0),
    wickets: deliveries.reduce((total, delivery) => total + countWickets(delivery), 0)
  };
}

function countWickets(delivery: CricsheetDelivery): number {
  return delivery.wickets?.length ?? 0;
}
