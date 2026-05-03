import React, { useEffect, useMemo, useState } from 'react';
import { BrowserRouter as Router, Link, Navigate, Route, Routes, useNavigate, useParams } from 'react-router-dom';
import './App.css';

interface Match {
  matchId: number;
  name?: string;
  matchType?: string;
  oversPerInnings?: number;
  venue: string;
  date: string;
  startTime?: string;
  homeTeamId?: number;
  awayTeamId?: number;
  tossWinnerTeamId?: number;
  tossDecision?: string;
  status?: string;
  result?: string;
}

interface Club {
  clubId: number;
  name: string;
}

interface Team {
  teamId: number;
  name: string;
  clubId: number;
  clubName?: string;
}

interface Player {
  playerId: number;
  name: string;
  clubId: number;
  clubName?: string;
}

interface MatchSelectionResponse {
  playerId: number;
  playerName?: string;
  isPlayingXi: boolean;
  isCaptain: boolean;
  isWicketKeeper: boolean;
}

interface MatchSetupResponse {
  match: Match;
  homeTeamSelections: MatchSelectionResponse[];
  awayTeamSelections: MatchSelectionResponse[];
  canStart: boolean;
  validationErrors: string[];
}

interface MatchSetupSelectionRequest {
  playerId: number;
  isPlayingXi: boolean;
  isCaptain: boolean;
  isWicketKeeper: boolean;
}

interface MatchSetupRequest {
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

interface LivePlayerOption {
  playerId: number;
  playerName: string;
}

interface LiveBatterState extends LivePlayerOption {
  runs: number;
  balls: number;
  fours: number;
  sixes: number;
  strikeRate: number;
  isOnStrike: boolean;
  isOut: boolean;
  dismissal?: string;
}

interface LiveBowlerState extends LivePlayerOption {
  overs: string;
  maidens: number;
  runsConceded: number;
  wickets: number;
  economy: number;
  isCurrent: boolean;
}

interface LivePartnership {
  batters: string;
  runs: number;
  balls: number;
}

interface LiveFallOfWicket {
  wicketNumber: number;
  score: number;
  playerName: string;
  over: string;
}

interface LiveInningsSummary {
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

interface LiveInningsState extends LiveInningsSummary {
  currentRunRate: number;
  requiredRunRate?: number;
  requiresBowlerSelection: boolean;
  legalBallsInCurrentOver: number;
  striker?: LiveBatterState;
  nonStriker?: LiveBatterState;
  currentBowler?: LiveBowlerState;
  currentPartnership?: LivePartnership;
  battingScorecard: LiveBatterState[];
  bowlingScorecard: LiveBowlerState[];
  fallOfWickets: LiveFallOfWicket[];
  recentDeliveries: string[];
}

interface LiveScoreResponse {
  match: Match;
  homeTeamName: string;
  awayTeamName: string;
  canStartInnings: boolean;
  canStartNextInnings: boolean;
  canUndo: boolean;
  targetRuns?: number;
  currentInnings?: LiveInningsState;
  innings: LiveInningsSummary[];
  availableBatters: LivePlayerOption[];
  availableBowlers: LivePlayerOption[];
}

interface PendingDelivery {
  eventType: string;
  label: string;
  runs?: number;
}

interface InningsScorecardSummary {
  inningsId: number;
  inningsNumber: number;
  battingTeamName: string;
  bowlingTeamName: string;
  runs: number;
  wickets: number;
  overs: string;
  extras: number;
  battingScorecard: LiveBatterState[];
  bowlingScorecard: LiveBowlerState[];
  fallOfWickets: LiveFallOfWicket[];
}

interface MatchKeyPerformers {
  topScorer?: LiveBatterState;
  bestBowling?: LiveBowlerState;
}

interface MatchSummaryResponse {
  match: Match;
  homeTeamName: string;
  awayTeamName: string;
  innings: InningsScorecardSummary[];
  keyPerformers: MatchKeyPerformers;
}



interface LoginResponse {
  token: string;
  username: string;
  role: string;
  expiresAtUtc: string;
}

interface AuthSession extends LoginResponse {}

interface MatchSetupFormState {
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

const apiBaseUrl = process.env.REACT_APP_API_BASE_URL ?? 'http://localhost:4000';
const authStorageKey = 'cricket-scorer-auth';

function canWrite(authSession: AuthSession | null): boolean {
  return authSession?.role === 'admin' || authSession?.role === 'scorer';
}

function canDelete(authSession: AuthSession | null): boolean {
  return authSession?.role === 'admin';
}

function getStoredAuth(): AuthSession | null {
  try {
    const serializedValue = window.localStorage.getItem(authStorageKey);
    return serializedValue ? JSON.parse(serializedValue) as AuthSession : null;
  } catch {
    return null;
  }
}

function setStoredAuth(authSession: AuthSession): void {
  window.localStorage.setItem(authStorageKey, JSON.stringify(authSession));
}

function clearStoredAuth(): void {
  window.localStorage.removeItem(authStorageKey);
}

function buildHeaders(init?: RequestInit): Headers {
  const headers = new Headers(init?.headers);
  if (!headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const token = getStoredAuth()?.token;
  if (token && !headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  return headers;
}

function createEmptyMatchSetupForm(): MatchSetupFormState {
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

async function readErrorMessage(response: Response): Promise<string> {
  try {
    const body = await response.json() as { message?: string };
    if (body.message) {
      return body.message;
    }
  } catch {
    // ignore parse failure and fall back to status text
  }

  return `Request failed with status ${response.status}`;
}

async function apiRequest<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${apiBaseUrl}/${path}`, {
    ...init
    ,
    headers: buildHeaders(init)
  });

  if (!response.ok) {
    throw new Error(await readErrorMessage(response));
  }

  return response.json() as Promise<T>;
}

async function apiRequestWithoutContent(path: string, init?: RequestInit): Promise<void> {
  const response = await fetch(`${apiBaseUrl}/${path}`, {
    ...init
    ,
    headers: buildHeaders(init)
  });

  if (!response.ok) {
    throw new Error(await readErrorMessage(response));
  }
}

function formatMatchDate(value?: string): string {
  if (!value) {
    return 'No date set';
  }

  const parsedDate = new Date(value);
  return Number.isNaN(parsedDate.getTime()) ? value : parsedDate.toLocaleDateString();
}

function extractDatePart(value?: string): string {
  return value ? value.slice(0, 10) : '';
}

function extractTimePart(value?: string): string {
  if (!value) {
    return '';
  }

  const timeMatch = value.match(/T(\d{2}:\d{2})/);
  return timeMatch ? timeMatch[1] : value.slice(11, 16);
}

function combineDateAndTime(date: string, time: string): string {
  return `${date}T${time}`;
}

function getTeamName(teams: Team[], teamId?: number): string {
  return teams.find((team) => team.teamId === teamId)?.name ?? 'Unassigned team';
}

function getTeamClubId(teams: Team[], teamId?: number): number | undefined {
  return teams.find((team) => team.teamId === teamId)?.clubId;
}

function getEligiblePlayers(players: Player[], teams: Team[], teamId?: number): Player[] {
  const clubId = getTeamClubId(teams, teamId);
  return clubId ? players.filter((player) => player.clubId === clubId) : [];
}

function toMatchSetupFormState(response: MatchSetupResponse): MatchSetupFormState {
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

function buildSelectionRequests(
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

function buildSetupRequest(form: MatchSetupFormState): MatchSetupRequest {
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

const LiveScores: React.FC = () => {
  const [matches, setMatches] = useState<Match[]>([]);

  useEffect(() => {
    const fetchMatches = async () => {
      try {
        const response = await apiRequest<Match[]>('match');
        setMatches(response);
      } catch (error) {
        console.error('Error fetching matches:', error);
      }
    };

    fetchMatches();
    const intervalId = setInterval(fetchMatches, 10000);

    return () => clearInterval(intervalId);
  }, []);

  return (
    <section className="page-section">
      <h1>Live Cricket Matches</h1>
      {matches.length === 0 && <p>No live matches right now.</p>}
      <div className="match-grid">
        {matches.map((match) => (
          <article key={match.matchId} className="match-card">
            <p className="match-card-eyebrow">{match.status ?? 'Draft'}</p>
            <h2>{match.name || `Match ${match.matchId}`}</h2>
            <p><strong>Venue:</strong> {match.venue}</p>
            <p><strong>Date:</strong> {formatMatchDate(match.date)}</p>
            {match.matchType && <p><strong>Format:</strong> {match.matchType}</p>}
            {match.result && <p><strong>Result:</strong> {match.result}</p>}
            <Link className="secondary-button live-console-link" to={`/live-scoring/${match.matchId}`}>
              {match.status === 'Live' ? 'Open live console' : 'Manage live scoring'}
            </Link>
            {match.status === 'Completed' && (
              <Link className="secondary-button live-console-link" to={`/match-summary/${match.matchId}`} style={{ marginTop: '0.5rem' }}>
                View scorecard
              </Link>
            )}
          </article>
        ))}
      </div>
    </section>
  );
};

const LiveScoringDashboard: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  const { matchId } = useParams();
  const [liveState, setLiveState] = useState<LiveScoreResponse | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [strikerId, setStrikerId] = useState('');
  const [nonStrikerId, setNonStrikerId] = useState('');
  const [bowlerId, setBowlerId] = useState('');
  const [dismissalType, setDismissalType] = useState('Bowled');
  const [nextBatterId, setNextBatterId] = useState('');
  const [pendingDelivery, setPendingDelivery] = useState<PendingDelivery | null>(null);
  const hasWriteAccess = canWrite(authSession);

  useEffect(() => {
    let isMounted = true;

    const load = async () => {
      try {
        const response = await apiRequest<LiveScoreResponse>(`match/${matchId}/live`);
        if (isMounted) {
          setLiveState(response);
          setErrorMessage(null);
        }
      } catch (error) {
        if (isMounted) {
          setErrorMessage((error as Error).message);
        }
      } finally {
        if (isMounted) {
          setIsLoading(false);
        }
      }
    };

    load();
    const intervalId = window.setInterval(load, 5000);

    return () => {
      isMounted = false;
      window.clearInterval(intervalId);
    };
  }, [matchId]);

  useEffect(() => {
    if (!liveState) {
      return;
    }

    if ((liveState.canStartInnings || liveState.canStartNextInnings) && liveState.availableBatters.length >= 2) {
      setStrikerId((currentValue) => currentValue || liveState.availableBatters[0].playerId.toString());
      setNonStrikerId((currentValue) => currentValue || liveState.availableBatters[1].playerId.toString());
    }

    if (liveState.availableBowlers.length > 0 && !liveState.currentInnings?.currentBowler) {
      setBowlerId((currentValue) => currentValue || liveState.availableBowlers[0].playerId.toString());
    }

    if (pendingDelivery?.eventType === 'Wicket' && liveState.availableBatters.length > 0) {
      setNextBatterId((currentValue) => currentValue || liveState.availableBatters[0].playerId.toString());
    }
  }, [liveState, pendingDelivery]);

  const handleStartInnings = async () => {
    if (!matchId || !hasWriteAccess) {
      return;
    }

    if (!strikerId || !nonStrikerId) {
      setErrorMessage('Select both opening batters before starting the innings.');
      return;
    }

    try {
      const response = await apiRequest<LiveScoreResponse>(`match/${matchId}/live/innings`, {
        method: 'POST',
        body: JSON.stringify({
          strikerId: Number(strikerId),
          nonStrikerId: Number(nonStrikerId)
        })
      });
      setLiveState(response);
      setStatusMessage(response.canStartNextInnings ? 'Second innings ready.' : 'Live scoring has started.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const handleConfirmDelivery = async () => {
    if (!matchId || !pendingDelivery || !hasWriteAccess) {
      return;
    }

    try {
      const response = await apiRequest<LiveScoreResponse>(`match/${matchId}/live/delivery`, {
        method: 'POST',
        body: JSON.stringify({
          eventType: pendingDelivery.eventType,
          runs: pendingDelivery.runs,
          bowlerId: bowlerId ? Number(bowlerId) : undefined,
          dismissalType: pendingDelivery.eventType === 'Wicket' ? dismissalType : undefined,
          nextBatterId: pendingDelivery.eventType === 'Wicket' && nextBatterId ? Number(nextBatterId) : undefined
        })
      });
      setLiveState(response);
      setPendingDelivery(null);
      setNextBatterId('');
      setStatusMessage(`${pendingDelivery.label} recorded.`);
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const handleUndo = async () => {
    if (!matchId || !hasWriteAccess) {
      return;
    }

    if (!window.confirm('Undo the last recorded delivery?')) {
      return;
    }

    try {
      const response = await apiRequest<LiveScoreResponse>(`match/${matchId}/live/undo`, {
        method: 'POST'
      });
      setLiveState(response);
      setPendingDelivery(null);
      setStatusMessage('The last delivery was removed.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const currentInnings = liveState?.currentInnings;

  if (isLoading) {
    return <section className="page-section"><p>Loading live scoring console...</p></section>;
  }

  if (!liveState) {
    return <section className="page-section"><p>Live scoring is not available for this match.</p></section>;
  }

  return (
    <section className="page-section wireframe-page live-dashboard-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Scoring</p>
          <h1>{liveState.match.name || `Match ${liveState.match.matchId}`}</h1>
          <p className="wireframe-copy">
            {liveState.homeTeamName} vs {liveState.awayTeamName}
          </p>
        </div>
        <div className="live-dashboard-actions">
          <Link className="secondary-button inline-action" to="/">Back to matches</Link>
          {liveState.canUndo && hasWriteAccess && (
            <button className="secondary-button inline-action" onClick={handleUndo}>Undo last</button>
          )}
        </div>
      </div>

      {statusMessage && <p className="status-banner success-banner">{statusMessage}</p>}
      {errorMessage && <p className="status-banner error-banner">{errorMessage}</p>}

      {(liveState.canStartInnings || liveState.canStartNextInnings) && (
        <div className="surface-card live-setup-card">
          <div className="surface-card-header">
            <div>
              <p className="surface-section-label">{liveState.canStartNextInnings ? 'Innings break' : 'Start play'}</p>
              <h2>{liveState.canStartNextInnings ? 'Start the chase' : 'Open the scoring console'}</h2>
            </div>
          </div>
          <div className="live-form-grid">
            <label>
              Striker
              <select value={strikerId} onChange={(event) => setStrikerId(event.target.value)}>
                <option value="">Select striker</option>
                {liveState.availableBatters.map((batter) => (
                  <option key={batter.playerId} value={batter.playerId}>{batter.playerName}</option>
                ))}
              </select>
            </label>
            <label>
              Non-striker
              <select value={nonStrikerId} onChange={(event) => setNonStrikerId(event.target.value)}>
                <option value="">Select non-striker</option>
                {liveState.availableBatters.map((batter) => (
                  <option key={batter.playerId} value={batter.playerId}>{batter.playerName}</option>
                ))}
              </select>
            </label>
          </div>
          {hasWriteAccess ? (
            <button onClick={handleStartInnings}>
              {liveState.canStartNextInnings ? 'Start next innings' : 'Start innings'}
            </button>
          ) : (
            <p>Sign in as an admin or scorer to operate the live scoring console.</p>
          )}
        </div>
      )}

      {currentInnings && (
        <>
          <div className="live-scoreboard-grid">
            <article className="surface-card live-hero-score">
              <p className="surface-section-label">Current innings</p>
              <h2>{currentInnings.battingTeamName}</h2>
              <div className="live-score-line">{currentInnings.runs}/{currentInnings.wickets}</div>
              <p className="wireframe-copy">Overs {currentInnings.overs}</p>
              <div className="live-metric-row">
                <span>CRR {currentInnings.currentRunRate.toFixed(2)}</span>
                {typeof currentInnings.requiredRunRate === 'number' && (
                  <span>RRR {currentInnings.requiredRunRate.toFixed(2)}</span>
                )}
                {typeof liveState.targetRuns === 'number' && <span>Target {liveState.targetRuns}</span>}
              </div>
              <div className="live-delivery-strip">
                {currentInnings.recentDeliveries.length === 0 ? (
                  <span>No balls recorded yet.</span>
                ) : currentInnings.recentDeliveries.map((ball, index) => (
                  <span key={`${ball}-${index}`} className="live-delivery-pill">{ball}</span>
                ))}
              </div>
            </article>
            <article className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Current batters</p>
                  <h2>At the crease</h2>
                </div>
              </div>
              <div className="live-player-stack">
                {currentInnings.striker && (
                  <div className="live-player-row highlight">
                    <div>
                      <strong>{currentInnings.striker.playerName}*</strong>
                      <small>On strike</small>
                    </div>
                    <span>{currentInnings.striker.runs} ({currentInnings.striker.balls})</span>
                  </div>
                )}
                {currentInnings.nonStriker && (
                  <div className="live-player-row">
                    <div>
                      <strong>{currentInnings.nonStriker.playerName}</strong>
                      <small>Non-striker</small>
                    </div>
                    <span>{currentInnings.nonStriker.runs} ({currentInnings.nonStriker.balls})</span>
                  </div>
                )}
              </div>
              {currentInnings.currentPartnership && (
                <p className="live-inline-note">
                  Partnership: {currentInnings.currentPartnership.batters} - {currentInnings.currentPartnership.runs} from {currentInnings.currentPartnership.balls} balls
                </p>
              )}
            </article>
            <article className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Current bowler</p>
                  <h2>Bowling view</h2>
                </div>
              </div>
              {currentInnings.currentBowler ? (
                <div className="live-player-row highlight">
                  <div>
                    <strong>{currentInnings.currentBowler.playerName}</strong>
                    <small>Current over</small>
                  </div>
                  <span>{currentInnings.currentBowler.overs} / {currentInnings.currentBowler.runsConceded} / {currentInnings.currentBowler.wickets}</span>
                </div>
              ) : (
                <p className="wireframe-copy">Select the next bowler to continue scoring.</p>
              )}
              {currentInnings.requiresBowlerSelection && (
                <label>
                  Bowler for the next over
                  <select value={bowlerId} onChange={(event) => setBowlerId(event.target.value)}>
                    <option value="">Select bowler</option>
                    {liveState.availableBowlers.map((bowler) => (
                      <option key={bowler.playerId} value={bowler.playerId}>{bowler.playerName}</option>
                    ))}
                  </select>
                </label>
              )}
            </article>
          </div>

          <div className="live-actions-layout">
            <div className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Ball-by-ball</p>
                  <h2>Record the next delivery</h2>
                </div>
              </div>
              {!hasWriteAccess && <p>Sign in as an admin or scorer to record deliveries.</p>}
              <div className="live-action-grid">
                {[
                  { label: 'Dot', eventType: 'Runs', runs: 0 },
                  { label: '1', eventType: 'Runs', runs: 1 },
                  { label: '2', eventType: 'Runs', runs: 2 },
                  { label: '3', eventType: 'Runs', runs: 3 },
                  { label: '4', eventType: 'Runs', runs: 4 },
                  { label: '6', eventType: 'Runs', runs: 6 },
                  { label: 'Wide', eventType: 'Wide', runs: 1 },
                  { label: 'No ball', eventType: 'NoBall', runs: 1 },
                  { label: 'Bye', eventType: 'Bye', runs: 1 },
                  { label: 'Leg bye', eventType: 'LegBye', runs: 1 },
                  { label: 'Wicket', eventType: 'Wicket' }
                ].map((action) => (
                  <button
                    key={action.label}
                    className="live-action-button"
                    disabled={!hasWriteAccess || currentInnings.isComplete}
                    onClick={() => setPendingDelivery(action)}
                  >
                    {action.label}
                  </button>
                ))}
              </div>
            </div>

            <div className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Confirmation</p>
                  <h2>{pendingDelivery ? pendingDelivery.label : 'No action selected'}</h2>
                </div>
              </div>
              {pendingDelivery ? (
                <div className="live-confirmation-panel">
                  <p className="wireframe-copy">Confirm the next scoring event before it updates the match state.</p>
                  {pendingDelivery.eventType === 'Wicket' && (
                    <>
                      <label>
                        Dismissal type
                        <select value={dismissalType} onChange={(event) => setDismissalType(event.target.value)}>
                          <option value="Bowled">Bowled</option>
                          <option value="Caught">Caught</option>
                          <option value="LBW">LBW</option>
                          <option value="Run out">Run out</option>
                          <option value="Stumped">Stumped</option>
                        </select>
                      </label>
                      {liveState.availableBatters.length > 0 && (
                        <label>
                          Next batter
                          <select value={nextBatterId} onChange={(event) => setNextBatterId(event.target.value)}>
                            <option value="">Select next batter</option>
                            {liveState.availableBatters.map((batter) => (
                              <option key={batter.playerId} value={batter.playerId}>{batter.playerName}</option>
                            ))}
                          </select>
                        </label>
                      )}
                    </>
                  )}
                  <div className="live-confirmation-actions">
                    <button onClick={handleConfirmDelivery} disabled={!hasWriteAccess}>Confirm action</button>
                    <button className="secondary-button inline-action" onClick={() => setPendingDelivery(null)}>Cancel</button>
                  </div>
                </div>
              ) : (
                <p className="wireframe-copy">Choose a scoring action to review it here before applying it.</p>
              )}
            </div>
          </div>

          <div className="live-detail-grid">
            <article className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Batting card</p>
                  <h2>Current innings</h2>
                </div>
              </div>
              <ul className="entity-list entity-list-rich">
                {currentInnings.battingScorecard.map((batter) => (
                  <li key={batter.playerId}>
                    <div>
                      <span>{batter.playerName}{batter.isOnStrike ? '*' : ''}</span>
                      <small className="entity-meta">{batter.dismissal ?? (batter.isOut ? 'Out' : 'Not out')}</small>
                    </div>
                    <span>{batter.runs} ({batter.balls})</span>
                  </li>
                ))}
              </ul>
            </article>
            <article className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Bowling card</p>
                  <h2>Figures</h2>
                </div>
              </div>
              <ul className="entity-list entity-list-rich">
                {currentInnings.bowlingScorecard.map((bowler) => (
                  <li key={bowler.playerId}>
                    <div>
                      <span>{bowler.playerName}</span>
                      <small className="entity-meta">Economy {bowler.economy.toFixed(2)}</small>
                    </div>
                    <span>{bowler.overs} / {bowler.runsConceded} / {bowler.wickets}</span>
                  </li>
                ))}
              </ul>
            </article>
            <article className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Fall of wickets</p>
                  <h2>Context</h2>
                </div>
              </div>
              {currentInnings.fallOfWickets.length === 0 ? (
                <p className="wireframe-copy">No wickets have fallen yet.</p>
              ) : (
                <ul className="entity-list entity-list-rich">
                  {currentInnings.fallOfWickets.map((fall) => (
                    <li key={`${fall.wicketNumber}-${fall.playerName}`}>
                      <div>
                        <span>{fall.wicketNumber}. {fall.playerName}</span>
                        <small className="entity-meta">Over {fall.over}</small>
                      </div>
                      <span>{fall.score}</span>
                    </li>
                  ))}
                </ul>
              )}
            </article>
          </div>
        </>
      )}
    </section>
  );
};

const ClubsWorkspace: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  const { clubId: clubIdParam, teamId: teamIdParam } = useParams();
  const navigate = useNavigate();
  const hasWriteAccess = canWrite(authSession);
  const hasDeleteAccess = canDelete(authSession);
  const [clubs, setClubs] = useState<Club[]>([]);
  const [teams, setTeams] = useState<Team[]>([]);
  const [players, setPlayers] = useState<Player[]>([]);
  const [newClubName, setNewClubName] = useState('');
  const [clubDraftName, setClubDraftName] = useState('');
  const [newTeamName, setNewTeamName] = useState('');
  const [teamDrafts, setTeamDrafts] = useState<Record<number, string>>({});
  const [newPlayerName, setNewPlayerName] = useState('');
  const [playerDrafts, setPlayerDrafts] = useState<Record<number, string>>({});
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const selectedClubId = clubIdParam ? Number(clubIdParam) : null;
  const selectedClub = clubs.find((club) => club.clubId === selectedClubId) ?? null;
  const clubTeams = useMemo(
    () => selectedClub ? teams.filter((team) => team.clubId === selectedClub.clubId) : [],
    [selectedClub, teams]
  );
  const clubPlayers = useMemo(
    () => selectedClub ? players.filter((player) => player.clubId === selectedClub.clubId) : [],
    [selectedClub, players]
  );
  const selectedTeamId = teamIdParam ? Number(teamIdParam) : null;
  const selectedTeam = clubTeams.find((team) => team.teamId === selectedTeamId) ?? null;

  const loadHierarchy = async (): Promise<void> => {
    const [loadedClubs, loadedTeams, loadedPlayers] = await Promise.all([
      apiRequest<Club[]>('club'),
      apiRequest<Team[]>('team'),
      apiRequest<Player[]>('player')
    ]);

    setClubs(loadedClubs);
    setTeams(loadedTeams);
    setPlayers(loadedPlayers);
  };

  useEffect(() => {
    let isMounted = true;

    const load = async () => {
      try {
        const [loadedClubs, loadedTeams, loadedPlayers] = await Promise.all([
          apiRequest<Club[]>('club'),
          apiRequest<Team[]>('team'),
          apiRequest<Player[]>('player')
        ]);

        if (!isMounted) {
          return;
        }

        setClubs(loadedClubs);
        setTeams(loadedTeams);
        setPlayers(loadedPlayers);
        setErrorMessage(null);
      } catch (error) {
        if (!isMounted) {
          return;
        }

        console.error('Error loading clubs workspace:', error);
        setErrorMessage((error as Error).message);
      }
    };

    load();

    return () => {
      isMounted = false;
    };
  }, []);

  useEffect(() => {
    setClubDraftName(selectedClub?.name ?? '');
  }, [selectedClub]);

  useEffect(() => {
    const nextTeamDrafts: Record<number, string> = {};
    for (const team of clubTeams) {
      nextTeamDrafts[team.teamId] = team.name ?? '';
    }

    setTeamDrafts(nextTeamDrafts);
  }, [clubTeams]);

  useEffect(() => {
    const nextPlayerDrafts: Record<number, string> = {};
    for (const player of clubPlayers) {
      nextPlayerDrafts[player.playerId] = player.name ?? '';
    }

    setPlayerDrafts(nextPlayerDrafts);
  }, [clubPlayers]);

  const handleCreateClub = async () => {
    if (!hasWriteAccess || !newClubName.trim()) {
      return;
    }

    try {
      const response = await apiRequest<{ ClubId: number }>('club', {
        method: 'POST',
        body: JSON.stringify({ name: newClubName.trim() })
      });

      await loadHierarchy();
      setNewClubName('');
      setStatusMessage('Club created.');
      setErrorMessage(null);
      navigate(`/clubs/${response.ClubId}`);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleUpdateClub = async () => {
    if (!selectedClub || !hasWriteAccess || !clubDraftName.trim()) {
      return;
    }

    try {
      await apiRequestWithoutContent(`club/${selectedClub.clubId}`, {
        method: 'PUT',
        body: JSON.stringify({ name: clubDraftName.trim() })
      });

      await loadHierarchy();
      setStatusMessage('Club updated.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleDeleteClub = async () => {
    if (!selectedClub || !hasDeleteAccess) {
      return;
    }

    if (!window.confirm(`Delete ${selectedClub.name}?`)) {
      return;
    }

    try {
      await apiRequestWithoutContent(`club/${selectedClub.clubId}`, { method: 'DELETE' });
      await loadHierarchy();
      setStatusMessage('Club deleted.');
      setErrorMessage(null);
      navigate('/clubs');
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleCreateTeam = async () => {
    if (!selectedClub || !hasWriteAccess || !newTeamName.trim()) {
      return;
    }

    try {
      const response = await apiRequest<{ TeamId: number }>('team', {
        method: 'POST',
        body: JSON.stringify({
          name: newTeamName.trim(),
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setNewTeamName('');
      setStatusMessage('Team created.');
      setErrorMessage(null);
      navigate(`/clubs/${selectedClub.clubId}/teams/${response.TeamId}`);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleUpdateTeam = async (teamId: number) => {
    const nextName = teamDrafts[teamId]?.trim();

    if (!selectedClub || !hasWriteAccess || !nextName) {
      return;
    }

    try {
      await apiRequestWithoutContent(`team/${teamId}`, {
        method: 'PUT',
        body: JSON.stringify({
          name: nextName,
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setStatusMessage('Team updated.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleDeleteTeam = async (team: Team) => {
    if (!selectedClub || !hasDeleteAccess) {
      return;
    }

    if (!window.confirm(`Delete ${team.name}?`)) {
      return;
    }

    try {
      await apiRequestWithoutContent(`team/${team.teamId}`, { method: 'DELETE' });
      await loadHierarchy();
      setStatusMessage('Team deleted.');
      setErrorMessage(null);

      if (selectedTeam?.teamId === team.teamId) {
        navigate(`/clubs/${selectedClub.clubId}`);
      }
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleCreatePlayer = async () => {
    if (!selectedClub || !selectedTeam || !hasWriteAccess || !newPlayerName.trim()) {
      return;
    }

    try {
      await apiRequest<{ PlayerId: number }>('player', {
        method: 'POST',
        body: JSON.stringify({
          name: newPlayerName.trim(),
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setNewPlayerName('');
      setStatusMessage('Player created.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleUpdatePlayer = async (playerId: number) => {
    const nextName = playerDrafts[playerId]?.trim();

    if (!selectedClub || !selectedTeam || !hasWriteAccess || !nextName) {
      return;
    }

    try {
      await apiRequestWithoutContent(`player/${playerId}`, {
        method: 'PUT',
        body: JSON.stringify({
          name: nextName,
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setStatusMessage('Player updated.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleDeletePlayer = async (player: Player) => {
    if (!hasDeleteAccess) {
      return;
    }

    if (!window.confirm(`Delete ${player.name}?`)) {
      return;
    }

    try {
      await apiRequestWithoutContent(`player/${player.playerId}`, { method: 'DELETE' });
      await loadHierarchy();
      setStatusMessage('Player deleted.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Setup</p>
          <h1>Clubs</h1>
          <p className="wireframe-copy">Manage each club as the parent context for its teams and the shared player pool they can draw from.</p>
        </div>
      </div>

      {statusMessage && <p className="status-banner success-banner">{statusMessage}</p>}
      {errorMessage && <p className="status-banner error-banner">{errorMessage}</p>}

      <div className="club-workspace-layout">
        <aside className="surface-card club-directory-card">
          <div className="surface-card-header">
            <div>
              <p className="surface-section-label">Hierarchy</p>
              <h2>Club directory</h2>
            </div>
            <span className="count-pill">{clubs.length} clubs</span>
          </div>

          <ul className="club-directory-list">
            {clubs.map((club) => {
              const teamCount = teams.filter((team) => team.clubId === club.clubId).length;
              const playerCount = players.filter((player) => player.clubId === club.clubId).length;

              return (
                <li key={club.clubId}>
                  <Link className={`club-directory-link ${selectedClub?.clubId === club.clubId ? 'active' : ''}`} to={`/clubs/${club.clubId}`}>
                    <strong>{club.name}</strong>
                    <small>{teamCount} teams · {playerCount} players</small>
                  </Link>
                </li>
              );
            })}
          </ul>

          {clubs.length === 0 && <p>No clubs configured yet.</p>}

          {hasWriteAccess ? (
            <div className="compact-form club-directory-form">
              <label>
                New club name
                <input
                  aria-label="New club name"
                  type="text"
                  value={newClubName}
                  onChange={(event) => setNewClubName(event.target.value)}
                />
              </label>
              <button onClick={handleCreateClub}>Create club</button>
            </div>
          ) : (
            <p>Sign in as an admin or scorer to add clubs. Only admins can delete clubs, teams, and players.</p>
          )}
        </aside>

        <div className="content-stack">
          {!selectedClub && (
            <section className="surface-card club-detail-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Club view</p>
                  <h2>Select a club</h2>
                </div>
              </div>
              <p className="surface-copy">Choose a club from the directory to manage its teams and players in one place.</p>
            </section>
          )}

          {selectedClub && (
            <>
              <section className="surface-card club-detail-card">
                <div className="club-breadcrumbs">
                  <Link to="/clubs">Clubs</Link>
                  <span>/</span>
                  <span>{selectedClub.name}</span>
                  {selectedTeam && (
                    <>
                      <span>/</span>
                      <span>{selectedTeam.name}</span>
                    </>
                  )}
                </div>

                <div className="surface-card-header">
                  <div>
                    <p className="surface-section-label">Club overview</p>
                    <h2>{selectedClub.name}</h2>
                    <p className="surface-copy">Teams live under the club, and the player pool stays club-scoped so each team in the club can reuse it during match setup.</p>
                  </div>
                  <div className="club-summary-pills">
                    <span className="count-pill">{clubTeams.length} teams</span>
                    <span className="count-pill">{clubPlayers.length} players</span>
                  </div>
                </div>

                {hasWriteAccess ? (
                  <div className="club-edit-row">
                    <label>
                      Club display name
                      <input
                        aria-label="Club display name"
                        type="text"
                        value={clubDraftName}
                        onChange={(event) => setClubDraftName(event.target.value)}
                      />
                    </label>
                    <div className="entity-actions">
                      <button onClick={handleUpdateClub}>Save club</button>
                      {hasDeleteAccess && (
                        <button className="secondary-button inline-action" onClick={handleDeleteClub}>Delete club</button>
                      )}
                    </div>
                  </div>
                ) : (
                  <p>Sign in as an admin or scorer to edit this club.</p>
                )}
              </section>

              <div className="club-detail-grid">
                <section className="surface-card club-teams-card">
                  <div className="surface-card-header">
                    <div>
                      <p className="surface-section-label">Club → Teams</p>
                      <h2>Teams in {selectedClub.name}</h2>
                    </div>
                  </div>

                  <div className="hierarchy-stack">
                    {clubTeams.map((team) => (
                      <article key={team.teamId} className={`hierarchy-item-card ${selectedTeam?.teamId === team.teamId ? 'selected' : ''}`}>
                        <div className="hierarchy-item-header">
                          <div>
                            <Link className="hierarchy-item-link" to={`/clubs/${selectedClub.clubId}/teams/${team.teamId}`}>
                              {team.name}
                            </Link>
                            <p className="wireframe-copy">Open this team to manage the club player pool in context.</p>
                          </div>
                          {selectedTeam?.teamId === team.teamId && <span className="count-pill">Players open</span>}
                        </div>

                        {hasWriteAccess ? (
                          <div className="hierarchy-item-edit-row">
                            <label>
                              Team name
                              <input
                                aria-label={`Team name for ${team.name}`}
                                type="text"
                                value={teamDrafts[team.teamId] ?? ''}
                                onChange={(event) => setTeamDrafts((currentDrafts) => ({
                                  ...currentDrafts,
                                  [team.teamId]: event.target.value
                                }))}
                              />
                            </label>
                            <div className="entity-actions">
                              <button onClick={() => handleUpdateTeam(team.teamId)}>Save team</button>
                              {hasDeleteAccess && (
                                <button className="secondary-button inline-action" onClick={() => handleDeleteTeam(team)}>Delete team</button>
                              )}
                            </div>
                          </div>
                        ) : null}
                      </article>
                    ))}

                    {clubTeams.length === 0 && <p>No teams belong to this club yet.</p>}
                  </div>

                  {hasWriteAccess ? (
                    <div className="compact-form hierarchy-create-form">
                      <label>
                        Add team to this club
                        <input
                          aria-label="Add team to this club"
                          type="text"
                          value={newTeamName}
                          onChange={(event) => setNewTeamName(event.target.value)}
                        />
                      </label>
                      <button onClick={handleCreateTeam}>Create team</button>
                    </div>
                  ) : (
                    <p>Sign in as an admin or scorer to add teams in this club.</p>
                  )}
                </section>

                <section className="surface-card club-players-card">
                  <div className="surface-card-header">
                    <div>
                      <p className="surface-section-label">Team → Players</p>
                      <h2>{selectedTeam ? `Players available to ${selectedTeam.name}` : 'Select a team to manage players'}</h2>
                      <p className="surface-copy">
                        Players remain attached to the club in the backend, so this panel shows the shared player pool for the selected team context.
                      </p>
                    </div>
                  </div>

                  {!selectedTeam && clubTeams.length > 0 && <p>Choose a team from the left to open its nested player view.</p>}
                  {!selectedTeam && clubTeams.length === 0 && <p>Create a team first, then manage players in that team context.</p>}

                  {selectedTeam && (
                    <>
                      <div className="hierarchy-stack">
                        {clubPlayers.map((player) => (
                          <article key={player.playerId} className="hierarchy-item-card">
                            <div className="hierarchy-item-header">
                              <div>
                                <strong>{player.name}</strong>
                                <p className="wireframe-copy">{selectedClub.name} player pool</p>
                              </div>
                            </div>

                            {hasWriteAccess ? (
                              <div className="hierarchy-item-edit-row">
                                <label>
                                  Player name
                                  <input
                                    aria-label={`Player name for ${player.name}`}
                                    type="text"
                                    value={playerDrafts[player.playerId] ?? ''}
                                    onChange={(event) => setPlayerDrafts((currentDrafts) => ({
                                      ...currentDrafts,
                                      [player.playerId]: event.target.value
                                    }))}
                                  />
                                </label>
                                <div className="entity-actions">
                                  <button onClick={() => handleUpdatePlayer(player.playerId)}>Save player</button>
                                  {hasDeleteAccess && (
                                    <button className="secondary-button inline-action" onClick={() => handleDeletePlayer(player)}>Delete player</button>
                                  )}
                                </div>
                              </div>
                            ) : null}
                          </article>
                        ))}

                        {clubPlayers.length === 0 && <p>No players belong to this club yet.</p>}
                      </div>

                      {hasWriteAccess ? (
                        <div className="compact-form hierarchy-create-form">
                          <label>
                            Add player for this club
                            <input
                              aria-label="Add player for this club"
                              type="text"
                              value={newPlayerName}
                              onChange={(event) => setNewPlayerName(event.target.value)}
                            />
                          </label>
                          <button onClick={handleCreatePlayer}>Create player</button>
                        </div>
                      ) : (
                        <p>Sign in as an admin or scorer to add players in this club.</p>
                      )}
                    </>
                  )}
                </section>
              </div>
            </>
          )}
        </div>
      </div>
    </section>
  );
};

const MatchSetup: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  const hasWriteAccess = canWrite(authSession);
  const [matches, setMatches] = useState<Match[]>([]);
  const [teams, setTeams] = useState<Team[]>([]);
  const [players, setPlayers] = useState<Player[]>([]);
  const [selectedMatchId, setSelectedMatchId] = useState<number | null>(null);
  const [form, setForm] = useState<MatchSetupFormState>(createEmptyMatchSetupForm());
  const [validationErrors, setValidationErrors] = useState<string[]>([]);
  const [canStart, setCanStart] = useState(false);
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const teamNameById = useMemo(() => {
    return new Map(teams.map((team) => [team.teamId, team.name]));
  }, [teams]);

  const loadMatches = async () => {
    const response = await apiRequest<Match[]>('match');
    setMatches(response);
  };

  const loadTeams = async () => {
    const response = await apiRequest<Team[]>('team');
    setTeams(response);
  };

  const loadPlayers = async () => {
    const response = await apiRequest<Player[]>('player');
    setPlayers(response);
  };

  useEffect(() => {
    const loadInitialData = async () => {
      try {
        await Promise.all([loadMatches(), loadTeams(), loadPlayers()]);
      } catch (error) {
        console.error('Error loading match setup references:', error);
        setErrorMessage((error as Error).message);
      }
    };

    loadInitialData();
  }, []);

  const applySetupResponse = (response: MatchSetupResponse) => {
    setSelectedMatchId(response.match.matchId);
    setForm(toMatchSetupFormState(response));
    setValidationErrors(response.validationErrors);
    setCanStart(response.canStart);
  };

  const handleLoadSetup = async (matchId: number) => {
    try {
      const response = await apiRequest<MatchSetupResponse>(`match/${matchId}/setup`);
      applySetupResponse(response);
      setStatusMessage(`Loaded setup for ${response.match.name || `match ${response.match.matchId}`}.`);
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const handleNewMatch = () => {
    setSelectedMatchId(null);
    setForm(createEmptyMatchSetupForm());
    setValidationErrors([]);
    setCanStart(false);
    setStatusMessage('Creating a new match setup.');
    setErrorMessage(null);
  };

  const updateForm = (field: keyof MatchSetupFormState, value: string | number[]) => {
    setForm((currentForm) => ({
      ...currentForm,
      [field]: value
    }));
  };

  const handleTeamChange = (side: 'home' | 'away', nextTeamId: string) => {
    const teamField = side === 'home' ? 'homeTeamId' : 'awayTeamId';
    const playerField = side === 'home' ? 'homeTeamPlayerIds' : 'awayTeamPlayerIds';
    const captainField = side === 'home' ? 'homeCaptainId' : 'awayCaptainId';
    const wicketKeeperField = side === 'home' ? 'homeWicketKeeperId' : 'awayWicketKeeperId';

    setForm((currentForm) => {
      const eligiblePlayerIds = new Set(
        getEligiblePlayers(players, teams, nextTeamId ? Number(nextTeamId) : undefined).map((player) => player.playerId)
      );
      const updatedSelections = currentForm[playerField].filter((playerId) => eligiblePlayerIds.has(playerId));
      const selectedHomeTeamId = side === 'home' ? nextTeamId : currentForm.homeTeamId;
      const selectedAwayTeamId = side === 'away' ? nextTeamId : currentForm.awayTeamId;

      return {
        ...currentForm,
        [teamField]: nextTeamId,
        [playerField]: updatedSelections,
        [captainField]: eligiblePlayerIds.has(Number(currentForm[captainField])) ? currentForm[captainField] : '',
        [wicketKeeperField]: eligiblePlayerIds.has(Number(currentForm[wicketKeeperField])) ? currentForm[wicketKeeperField] : '',
        tossWinnerTeamId: [selectedHomeTeamId, selectedAwayTeamId].includes(currentForm.tossWinnerTeamId)
          ? currentForm.tossWinnerTeamId
          : ''
      };
    });
  };

  const toggleSelection = (side: 'home' | 'away', playerId: number) => {
    const playerField = side === 'home' ? 'homeTeamPlayerIds' : 'awayTeamPlayerIds';
    const captainField = side === 'home' ? 'homeCaptainId' : 'awayCaptainId';
    const wicketKeeperField = side === 'home' ? 'homeWicketKeeperId' : 'awayWicketKeeperId';

    setForm((currentForm) => {
      const existingSelections = currentForm[playerField];
      const isSelected = existingSelections.includes(playerId);
      const updatedSelections = isSelected
        ? existingSelections.filter((existingPlayerId) => existingPlayerId !== playerId)
        : [...existingSelections, playerId];

      const updatedForm: MatchSetupFormState = {
        ...currentForm,
        [playerField]: updatedSelections
      };

      if (!updatedSelections.includes(Number(updatedForm[captainField]))) {
        updatedForm[captainField] = '';
      }

      if (!updatedSelections.includes(Number(updatedForm[wicketKeeperField]))) {
        updatedForm[wicketKeeperField] = '';
      }

      return updatedForm;
    });
  };

  const handleSaveSetup = async () => {
    try {
      const requestBody = buildSetupRequest(form);
      const response = selectedMatchId === null
        ? await apiRequest<MatchSetupResponse>('match/setup', {
            method: 'POST',
            body: JSON.stringify(requestBody)
          })
        : await apiRequest<MatchSetupResponse>(`match/${selectedMatchId}/setup`, {
            method: 'PUT',
            body: JSON.stringify(requestBody)
          });

      applySetupResponse(response);
      await loadMatches();
      setStatusMessage(response.canStart
        ? 'Match setup saved and ready to start.'
        : 'Match setup saved. Resolve the validation items before starting play.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const selectedHomeTeamId = form.homeTeamId ? Number(form.homeTeamId) : undefined;
  const selectedAwayTeamId = form.awayTeamId ? Number(form.awayTeamId) : undefined;

  const renderSelectionPanel = (
    label: string,
    playerIds: number[],
    captainId: string,
    wicketKeeperId: string,
    side: 'home' | 'away',
    badgeLabel: string,
    accentClassName: string
  ) => {
    const teamId = side === 'home' ? selectedHomeTeamId : selectedAwayTeamId;
    const eligiblePlayers = getEligiblePlayers(players, teams, teamId);
    const selectedPlayers = eligiblePlayers.filter((player) => playerIds.includes(player.playerId));
    const teamName = side === 'home'
      ? getTeamName(teams, selectedHomeTeamId)
      : getTeamName(teams, selectedAwayTeamId);
    const teamClubName = teams.find((team) => team.teamId === teamId)?.clubName;

    return (
      <section className={`selection-panel wireframe-selection-panel ${accentClassName}`}>
        <div className="selection-panel-banner">
          <div className={`team-badge ${accentClassName}`}>{badgeLabel}</div>
          <div>
            <p className="surface-section-label">{label}</p>
            <h3>{teamName}</h3>
            {teamClubName && <p className="selection-club-label">{teamClubName}</p>}
          </div>
        </div>
        <div className="selection-panel-meta">
          <h4>Playing XI</h4>
          <span className={`count-pill ${accentClassName}`}>{playerIds.length} / 11</span>
        </div>
        <div className="selection-list wireframe-selection-list">
          {eligiblePlayers.map((player) => {
            const isSelected = playerIds.includes(player.playerId);
            const isCaptain = captainId === player.playerId.toString();
            const isWicketKeeper = wicketKeeperId === player.playerId.toString();

            return (
              <label key={`${label}-${player.playerId}`} className={`player-slot ${isSelected ? 'selected' : ''}`}>
                <div className="player-slot-main">
                  <span className="player-slot-order">{player.playerId}</span>
          {hasWriteAccess ? (
            <input
              type="checkbox"
              checked={isSelected}
              onChange={() => toggleSelection(side, player.playerId)}
            />
          ) : (
            <span className="player-slot-readonly-indicator">{isSelected ? 'Selected' : 'Available'}</span>
          )}
                  <span className="player-slot-name">{player.name}</span>
                </div>
                {isSelected && (
                  <div className="player-slot-tags">
                    {isCaptain && <span className="role-chip">Captain</span>}
                    {isWicketKeeper && <span className="role-chip">Wicket Keeper</span>}
                  </div>
                )}
              </label>
            );
          })}
        </div>
        {hasWriteAccess ? (
          <div className="selection-role-grid wireframe-role-grid">
            <label>
              Captain
              <select
                value={captainId}
                onChange={(event) => updateForm(side === 'home' ? 'homeCaptainId' : 'awayCaptainId', event.target.value)}
              >
                <option value="">Select captain</option>
                {selectedPlayers.map((player) => (
                  <option key={`${label}-captain-${player.playerId}`} value={player.playerId}>
                    {player.name}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Wicket keeper
              <select
                value={wicketKeeperId}
                onChange={(event) => updateForm(side === 'home' ? 'homeWicketKeeperId' : 'awayWicketKeeperId', event.target.value)}
              >
                <option value="">Select wicket keeper</option>
                {selectedPlayers.map((player) => (
                  <option key={`${label}-keeper-${player.playerId}`} value={player.playerId}>
                    {player.name}
                  </option>
                ))}
              </select>
            </label>
          </div>
        ) : null}
      </section>
    );
  };

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Setup</p>
          <h1>Match Setup MVP</h1>
          <p className="wireframe-copy">Configure the fixture, then build both playing elevens in the same branded setup flow.</p>
        </div>
        {hasWriteAccess && <button className="pill-action" onClick={handleNewMatch}>New Match</button>}
      </div>

      {statusMessage && <p className="status-banner success-banner">{statusMessage}</p>}
      {errorMessage && <p className="status-banner error-banner">{errorMessage}</p>}

      <div className="game-configuration-layout">
        <aside className="hero-card">
          <div className="hero-card-image">
            <div className="hero-card-overlay">
              <span className="hero-card-tag">New Match</span>
              <p>Configure your stadium settings and match rules before selecting both playing elevens.</p>
            </div>
          </div>
          <div className="hero-tip">
            <strong>Pro Tip</strong>
            <p>Use the same setup flow to lock in format, toss context, and starting squads before scoring begins.</p>
          </div>
          <div className="surface-card compact-sidebar">
            <div className="surface-card-header">
              <div>
                <p className="surface-section-label">Saved setups</p>
                <h2>Existing matches</h2>
              </div>
            </div>
            <ul className="match-list">
              {matches.map((match) => (
                <li key={match.matchId}>
                  <button className="secondary-button" onClick={() => handleLoadSetup(match.matchId)}>
                    <span>{match.name || `Match ${match.matchId}`}</span>
                    <small>{match.status ?? 'Draft'} · {getTeamName(teams, match.homeTeamId)} vs {getTeamName(teams, match.awayTeamId)}</small>
                  </button>
                </li>
              ))}
            </ul>
            {matches.length === 0 && <p>No matches configured yet.</p>}
          </div>
        </aside>

        <div className="content-stack">
          {hasWriteAccess ? (
            <>
              <div className="surface-card game-config-card">
                <div className="surface-card-header">
                  <div>
                    <p className="surface-section-label">Game configuration</p>
                    <h2>{selectedMatchId ? 'Edit match setup' : 'Create match setup'}</h2>
                    <p className="surface-copy">Enter match details to begin the scoring session.</p>
                  </div>
                </div>
                <div className="wireframe-form-grid">
                  <label>
                    Match name
                    <input value={form.name} onChange={(event) => updateForm('name', event.target.value)} />
                  </label>
                  <label>
                    Match type
                    <select value={form.matchType} onChange={(event) => updateForm('matchType', event.target.value)}>
                      <option value="T20">T20</option>
                      <option value="ODI">ODI</option>
                      <option value="Test">Test</option>
                      <option value="Custom">Custom</option>
                    </select>
                  </label>
                  <label>
                    Overs per innings
                    <input
                      type="number"
                      min="1"
                      value={form.oversPerInnings}
                      onChange={(event) => updateForm('oversPerInnings', event.target.value)}
                    />
                  </label>
                  <label>
                    Venue
                    <input value={form.venue} onChange={(event) => updateForm('venue', event.target.value)} />
                  </label>
                  <label>
                    Match date
                    <input type="date" value={form.date} onChange={(event) => updateForm('date', event.target.value)} />
                  </label>
                  <label>
                    Start time
                    <input type="time" value={form.startTime} onChange={(event) => updateForm('startTime', event.target.value)} />
                  </label>
                  <label>
                    Home team
                    <select value={form.homeTeamId} onChange={(event) => handleTeamChange('home', event.target.value)}>
                      <option value="">Select home team</option>
                      {teams.map((team) => (
                        <option key={`home-${team.teamId}`} value={team.teamId}>{team.name} ({team.clubName})</option>
                      ))}
                    </select>
                  </label>
                  <label>
                    Away team
                    <select value={form.awayTeamId} onChange={(event) => handleTeamChange('away', event.target.value)}>
                      <option value="">Select away team</option>
                      {teams.map((team) => (
                        <option key={`away-${team.teamId}`} value={team.teamId}>{team.name} ({team.clubName})</option>
                      ))}
                    </select>
                  </label>
                  <label>
                    Toss winner
                    <select value={form.tossWinnerTeamId} onChange={(event) => updateForm('tossWinnerTeamId', event.target.value)}>
                      <option value="">Select toss winner</option>
                      {selectedHomeTeamId && <option value={selectedHomeTeamId}>{teamNameById.get(selectedHomeTeamId)}</option>}
                      {selectedAwayTeamId && <option value={selectedAwayTeamId}>{teamNameById.get(selectedAwayTeamId)}</option>}
                    </select>
                  </label>
                  <label>
                    Toss decision
                    <select value={form.tossDecision} onChange={(event) => updateForm('tossDecision', event.target.value)}>
                      <option value="">Select toss decision</option>
                      <option value="Bat">Bat</option>
                      <option value="Bowl">Bowl</option>
                    </select>
                  </label>
                </div>
                <div className="form-actions-row">
                  <button className="secondary-text-button" onClick={handleNewMatch}>Clear Form</button>
                  <button onClick={handleSaveSetup}>{selectedMatchId ? 'Update Setup' : 'Continue to Teams'}</button>
                </div>
              </div>

              <div className="selection-grid wireframe-selection-grid">
                {renderSelectionPanel('Home team', form.homeTeamPlayerIds, form.homeCaptainId, form.homeWicketKeeperId, 'home', 'A', 'accent-home')}
                {renderSelectionPanel('Away team', form.awayTeamPlayerIds, form.awayCaptainId, form.awayWicketKeeperId, 'away', 'B', 'accent-away')}
              </div>
            </>
          ) : (
            <div className="surface-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Access required</p>
                  <h2>Sign in to edit match setups</h2>
                </div>
              </div>
              <p className="surface-copy">Match setup changes are only available to signed-in admins and scorers.</p>
            </div>
          )}

          <div className="surface-card readiness-card">
            <div className="surface-card-header">
              <div>
                <p className="surface-section-label">Action area</p>
                <h2>Readiness</h2>
              </div>
            </div>
            <p className={canStart ? 'status-banner success-banner' : 'status-banner warning-banner'}>
              {canStart ? 'This match is ready to start.' : 'This match is not ready to start yet.'}
            </p>
            {validationErrors.length > 0 ? (
              <ul className="validation-list">
                {validationErrors.map((error) => (
                  <li key={error}>{error}</li>
                ))}
              </ul>
            ) : (
              <p>No validation issues found.</p>
            )}
          </div>
        </div>
      </div>
    </section>
  );
};

const AuthPanel: React.FC<{
  authSession: AuthSession | null;
  onAuthChanged: (authSession: AuthSession | null) => void;
}> = ({ authSession, onAuthChanged }) => {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleLogin = async () => {
    try {
      const response = await apiRequest<LoginResponse>('auth/login', {
        method: 'POST',
        body: JSON.stringify({
          username: username.trim(),
          password
        }),
        headers: {
          'Content-Type': 'application/json'
        }
      });

      setStoredAuth(response);
      onAuthChanged(response);
      setUsername('');
      setPassword('');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const handleLogout = () => {
    clearStoredAuth();
    onAuthChanged(null);
    setErrorMessage(null);
  };

  if (authSession) {
    return (
      <div className="auth-panel authenticated">
        <div className="auth-session-summary">
          <strong>{authSession.username}</strong>
          <span>{authSession.role}</span>
        </div>
        <button className="secondary-button inline-action auth-action" onClick={handleLogout}>Sign out</button>
      </div>
    );
  }

  return (
    <div className="auth-panel">
      <div className="auth-fields">
        <input
          aria-label="Username"
          placeholder="Username"
          value={username}
          onChange={(event) => setUsername(event.target.value)}
        />
        <input
          aria-label="Password"
          type="password"
          placeholder="Password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
        />
      </div>
      <button className="auth-action" onClick={handleLogin}>Sign in</button>
      {errorMessage && <p className="auth-error">{errorMessage}</p>}
    </div>
  );
};

const MatchSummariesList: React.FC = () => {
  const [matches, setMatches] = useState<Match[]>([]);
  const [isLoading, setIsLoading] = useState(true);

  useEffect(() => {
    const load = async () => {
      try {
        const response = await apiRequest<Match[]>('match');
        setMatches(response);
      } catch (error) {
        console.error('Error fetching matches:', error);
      } finally {
        setIsLoading(false);
      }
    };

    load();
  }, []);

  const completedMatches = matches.filter((match) => match.status === 'Completed');

  if (isLoading) {
    return <section className="page-section"><p>Loading matches...</p></section>;
  }

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Summary</p>
          <h1>Match Summaries</h1>
          <p className="wireframe-copy">Review scorecards and results from completed matches.</p>
        </div>
      </div>
      {completedMatches.length === 0 && (
        <p className="status-banner warning-banner">No completed matches found. Finish a match to view its scorecard here.</p>
      )}
      <div className="match-grid">
        {completedMatches.map((match) => (
          <article key={match.matchId} className="match-card">
            <p className="match-card-eyebrow">Completed</p>
            <h2>{match.name || `Match ${match.matchId}`}</h2>
            <p><strong>Venue:</strong> {match.venue}</p>
            <p><strong>Date:</strong> {formatMatchDate(match.date)}</p>
            {match.matchType && <p><strong>Format:</strong> {match.matchType}</p>}
            {match.result && <p><strong>Result:</strong> {match.result}</p>}
            <Link className="secondary-button live-console-link" to={`/match-summary/${match.matchId}`}>
              View scorecard
            </Link>
          </article>
        ))}
      </div>
    </section>
  );
};

const MatchSummaryPage: React.FC = () => {
  const { matchId } = useParams();
  const [summary, setSummary] = useState<MatchSummaryResponse | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [activeInningsIndex, setActiveInningsIndex] = useState(0);

  useEffect(() => {
    let isMounted = true;

    const load = async () => {
      try {
        const response = await apiRequest<MatchSummaryResponse>(`match/${matchId}/summary`);
        if (isMounted) {
          setSummary(response);
          setErrorMessage(null);
        }
      } catch (error) {
        if (isMounted) {
          setErrorMessage((error as Error).message);
        }
      } finally {
        if (isMounted) {
          setIsLoading(false);
        }
      }
    };

    load();

    return () => {
      isMounted = false;
    };
  }, [matchId]);

  if (isLoading) {
    return <section className="page-section"><p>Loading match summary...</p></section>;
  }

  if (errorMessage || !summary) {
    return (
      <section className="page-section">
        <p className="status-banner error-banner">{errorMessage ?? 'Summary not available.'}</p>
        <Link className="secondary-button inline-action" to="/" style={{ marginTop: '1rem', display: 'inline-flex', justifyContent: 'center' }}>Back to matches</Link>
      </section>
    );
  }

  const activeInnings = summary.innings[activeInningsIndex];

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Summary</p>
          <h1>{summary.match.name || `Match ${summary.match.matchId}`}</h1>
          <p className="wireframe-copy">
            {summary.homeTeamName} vs {summary.awayTeamName}
            {summary.match.venue ? ` · ${summary.match.venue}` : ''}
            {summary.match.date ? ` · ${formatMatchDate(summary.match.date)}` : ''}
          </p>
        </div>
        <Link className="secondary-button inline-action" to="/">Back to matches</Link>
      </div>

      {summary.match.result && (
        <p className="status-banner success-banner">{summary.match.result}</p>
      )}

      {summary.innings.length === 0 && (
        <p className="status-banner warning-banner">No innings have been recorded for this match yet.</p>
      )}

      {summary.innings.length > 0 && (
        <>
          <div className="surface-card" style={{ padding: 0, overflow: 'hidden' }}>
            <div style={{ display: 'flex', borderBottom: '1px solid rgba(65,73,68,0.45)' }}>
              {summary.innings.map((innings, index) => (
                <button
                  key={innings.inningsId}
                  className="secondary-text-button"
                  style={{
                    flex: 1,
                    borderRadius: 0,
                    padding: '0.85rem 1rem',
                    color: activeInningsIndex === index ? 'var(--primary)' : 'var(--text-muted)',
                    borderBottom: activeInningsIndex === index ? '2px solid var(--primary)' : '2px solid transparent',
                    fontFamily: "'Lexend', sans-serif",
                    fontWeight: 700,
                    fontSize: '0.78rem',
                    letterSpacing: '0.08em',
                    textTransform: 'uppercase'
                  }}
                  onClick={() => setActiveInningsIndex(index)}
                >
                  {innings.battingTeamName} Innings
                </button>
              ))}
            </div>

            {activeInnings && (
              <div style={{ padding: '1.35rem' }}>
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: '1rem' }}>
                  <div>
                    <p className="wireframe-kicker">Batting</p>
                    <h2 style={{ margin: 0, fontFamily: "'Lexend', sans-serif", fontWeight: 700 }}>{activeInnings.battingTeamName}</h2>
                  </div>
                  <span style={{ color: 'var(--text-muted)', fontFamily: "'Lexend', sans-serif", fontWeight: 700 }}>
                    {activeInnings.runs}/{activeInnings.wickets} ({activeInnings.overs} ov)
                  </span>
                </div>

                <div style={{ overflowX: 'auto' }}>
                  <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                    <thead>
                      <tr style={{ background: 'rgba(50,53,54,0.5)' }}>
                        <th style={{ padding: '0.65rem 0.85rem', textAlign: 'left', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>Batter</th>
                        <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>R</th>
                        <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>B</th>
                        <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>4s</th>
                        <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>6s</th>
                        <th style={{ padding: '0.65rem 0.85rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>SR</th>
                      </tr>
                    </thead>
                    <tbody>
                      {activeInnings.battingScorecard.map((batter) => (
                        <tr key={batter.playerId} style={{ borderTop: '1px solid rgba(65,73,68,0.2)' }}>
                          <td style={{ padding: '0.75rem 0.85rem' }}>
                            <p style={{ margin: 0, color: 'var(--primary)', fontWeight: 600 }}>{batter.playerName}</p>
                            <p style={{ margin: 0, fontSize: '0.75rem', color: 'var(--text-muted)' }}>
                              {batter.isOut ? batter.dismissal : 'Not Out'}
                            </p>
                          </td>
                          <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', fontWeight: 700 }}>{batter.runs}</td>
                          <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{batter.balls}</td>
                          <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{batter.fours}</td>
                          <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{batter.sixes}</td>
                          <td style={{ padding: '0.75rem 0.85rem', textAlign: 'right', color: 'var(--text-muted)' }}>{batter.strikeRate.toFixed(1)}</td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>

                {activeInnings.extras > 0 && (
                  <p style={{ margin: '0.75rem 0 0', color: 'var(--text-muted)', fontSize: '0.85rem' }}>
                    Extras: <strong style={{ color: 'var(--text)' }}>{activeInnings.extras}</strong>
                  </p>
                )}

                <div style={{ marginTop: '1.5rem' }}>
                  <p className="wireframe-kicker">Bowling</p>
                  <div style={{ overflowX: 'auto' }}>
                    <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                      <thead>
                        <tr style={{ background: 'rgba(50,53,54,0.5)' }}>
                          <th style={{ padding: '0.65rem 0.85rem', textAlign: 'left', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>Bowler</th>
                          <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>O</th>
                          <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>M</th>
                          <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>R</th>
                          <th style={{ padding: '0.65rem 0.5rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>W</th>
                          <th style={{ padding: '0.65rem 0.85rem', textAlign: 'right', fontSize: '0.7rem', fontWeight: 700, letterSpacing: '0.08em', textTransform: 'uppercase', color: 'var(--text-muted)' }}>ECO</th>
                        </tr>
                      </thead>
                      <tbody>
                        {activeInnings.bowlingScorecard.map((bowler) => (
                          <tr key={bowler.playerId} style={{ borderTop: '1px solid rgba(65,73,68,0.2)' }}>
                            <td style={{ padding: '0.75rem 0.85rem', fontWeight: 500 }}>{bowler.playerName}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text)' }}>{bowler.overs}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{bowler.maidens}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text)' }}>{bowler.runsConceded}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', fontWeight: 700, color: 'var(--secondary)' }}>{bowler.wickets}</td>
                            <td style={{ padding: '0.75rem 0.85rem', textAlign: 'right', color: 'var(--text-muted)' }}>{bowler.economy.toFixed(1)}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                </div>

                {activeInnings.fallOfWickets.length > 0 && (
                  <div style={{ marginTop: '1.5rem' }}>
                    <p className="wireframe-kicker">Fall of Wickets</p>
                    <p style={{ margin: 0, color: 'var(--text-muted)', fontSize: '0.85rem' }}>
                      {activeInnings.fallOfWickets.map((fow) => (
                        <span key={fow.wicketNumber} style={{ marginRight: '0.75rem' }}>
                          <strong style={{ color: 'var(--text)' }}>{fow.wicketNumber}-{fow.score}</strong>
                          {' '}({fow.playerName}, {fow.over} ov)
                        </span>
                      ))}
                    </p>
                  </div>
                )}
              </div>
            )}
          </div>

          <div className="live-detail-grid">
            {summary.keyPerformers.topScorer && (
              <div className="surface-card">
                <p className="wireframe-kicker">Top Scorer</p>
                <h2 style={{ margin: '0 0 0.35rem', fontFamily: "'Lexend', sans-serif", fontWeight: 700 }}>
                  {summary.keyPerformers.topScorer.playerName}
                </h2>
                <p style={{ margin: 0, color: 'var(--primary)', fontFamily: "'Lexend', sans-serif", fontWeight: 800, fontSize: '1.75rem' }}>
                  {summary.keyPerformers.topScorer.runs}
                  <span style={{ fontSize: '0.95rem', color: 'var(--text-muted)', marginLeft: '0.4rem' }}>
                    ({summary.keyPerformers.topScorer.balls}b)
                  </span>
                </p>
                <p style={{ margin: '0.35rem 0 0', color: 'var(--text-muted)', fontSize: '0.82rem' }}>
                  {summary.keyPerformers.topScorer.fours} fours · {summary.keyPerformers.topScorer.sixes} sixes · SR {summary.keyPerformers.topScorer.strikeRate.toFixed(1)}
                </p>
              </div>
            )}
            {summary.keyPerformers.bestBowling && (
              <div className="surface-card">
                <p className="wireframe-kicker">Best Bowling</p>
                <h2 style={{ margin: '0 0 0.35rem', fontFamily: "'Lexend', sans-serif", fontWeight: 700 }}>
                  {summary.keyPerformers.bestBowling.playerName}
                </h2>
                <p style={{ margin: 0, color: 'var(--secondary)', fontFamily: "'Lexend', sans-serif", fontWeight: 800, fontSize: '1.75rem' }}>
                  {summary.keyPerformers.bestBowling.wickets}/{summary.keyPerformers.bestBowling.runsConceded}
                  <span style={{ fontSize: '0.95rem', color: 'var(--text-muted)', marginLeft: '0.4rem' }}>
                    ({summary.keyPerformers.bestBowling.overs} ov)
                  </span>
                </p>
                <p style={{ margin: '0.35rem 0 0', color: 'var(--text-muted)', fontSize: '0.82rem' }}>
                  {summary.keyPerformers.bestBowling.maidens} maiden{summary.keyPerformers.bestBowling.maidens !== 1 ? 's' : ''} · ECO {summary.keyPerformers.bestBowling.economy.toFixed(1)}
                </p>
              </div>
            )}
          </div>
        </>
      )}
    </section>
  );
};

const App: React.FC = () => {
  const [authSession, setAuthSession] = useState<AuthSession | null>(() => getStoredAuth());

  return (
    <Router>
      <div className="app-shell">
        <header className="top-nav">
          <div className="brand-mark">cricket-scorer</div>
          <nav>
            <ul>
              <li>
                <Link to="/match-setup">Setup</Link>
              </li>
              <li>
                <Link to="/clubs">Clubs</Link>
              </li>
              <li>
                <Link to="/">Scoring</Link>
              </li>
              <li>
                <Link to="/match-summaries">Summary</Link>
              </li>
            </ul>
          </nav>
          <AuthPanel authSession={authSession} onAuthChanged={setAuthSession} />
        </header>
        <main className="main-content">
          <Routes>
            <Route path="/match-setup" element={<MatchSetup authSession={authSession} />} />
            <Route path="/clubs" element={<ClubsWorkspace authSession={authSession} />} />
            <Route path="/clubs/:clubId" element={<ClubsWorkspace authSession={authSession} />} />
            <Route path="/clubs/:clubId/teams/:teamId" element={<ClubsWorkspace authSession={authSession} />} />
            <Route path="/edit-clubs" element={<Navigate to="/clubs" replace />} />
            <Route path="/edit-teams" element={<Navigate to="/clubs" replace />} />
            <Route path="/edit-players" element={<Navigate to="/clubs" replace />} />
            <Route path="/live-scoring/:matchId" element={<LiveScoringDashboard authSession={authSession} />} />
            <Route path="/match-summary/:matchId" element={<MatchSummaryPage />} />
            <Route path="/match-summaries" element={<MatchSummariesList />} />
            <Route path="/" element={<LiveScores />} />
          </Routes>
        </main>
      </div>
    </Router>
  );
};

export default App;
