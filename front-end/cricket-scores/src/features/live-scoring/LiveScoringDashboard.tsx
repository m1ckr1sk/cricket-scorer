import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiRequest } from '../../shared/api';
import { AuthSession, canWrite } from '../../shared/auth';
import { usePolling } from '../../shared/polling/usePolling';
import { describeBatter } from './batterStatus';
import { createRequestId } from './requestId';
import { LiveScoreResponse, PendingDelivery } from './types';

type DeliveryAction = Omit<PendingDelivery, 'requestId'> & {
  symbol?: string;
  ariaLabel?: string;
  tooltip?: string;
};

const deliveryActions: DeliveryAction[] = [
  { label: 'Dot', eventType: 'Runs', runs: 0, symbol: '•', ariaLabel: 'Dot ball', tooltip: 'Dot ball (•)' },
  { label: '1', eventType: 'Runs', runs: 1 },
  { label: '2', eventType: 'Runs', runs: 2 },
  { label: '3', eventType: 'Runs', runs: 3 },
  { label: '4', eventType: 'Runs', runs: 4 },
  { label: '6', eventType: 'Runs', runs: 6 },
  { label: 'Wide', eventType: 'Wide', runs: 0, symbol: '✕', ariaLabel: 'Wide', tooltip: 'Wide (✕)' },
  { label: 'No ball', eventType: 'NoBall', runs: 0, noBallAdditionalType: 'Runs', symbol: '○', ariaLabel: 'No ball', tooltip: 'No ball (○)' },
  { label: 'Bye', eventType: 'Bye', runs: 1, symbol: '△', ariaLabel: 'Bye', tooltip: 'Bye (△)' },
  { label: 'Leg bye', eventType: 'LegBye', runs: 1, symbol: '▽', ariaLabel: 'Leg bye', tooltip: 'Leg bye (▽)' },
  { label: 'Wicket', eventType: 'Wicket', symbol: 'W', ariaLabel: 'Wicket', tooltip: 'Wicket (W)' }
];

const isRetiredHurt = (state: LiveScoreResponse, playerId: number) => Boolean(
  state.currentInnings?.battingScorecard.some((batter) => batter.playerId === playerId && !batter.isOut && batter.dismissal)
);

// Sent as "no next batter", for when only batters who retired hurt are left and none can return.
const NO_BATTER_AVAILABLE = 'none';

// Long enough for the API to start after a quiet spell.
const SAVE_TIMEOUT_MS = 30000;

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
  const [fielderId, setFielderId] = useState('');
  const [secondFielderId, setSecondFielderId] = useState('');
  const [pendingDelivery, setPendingDelivery] = useState<PendingDelivery | null>(null);
  const [strikeSelection, setStrikeSelection] = useState('');
  const [matchControlReason, setMatchControlReason] = useState('');
  const [bowlerPromptKey, setBowlerPromptKey] = useState<string | null>(null);
  const [acknowledgedBowlerPromptKey, setAcknowledgedBowlerPromptKey] = useState<string | null>(null);
  const nextBowlerSelectRef = useRef<HTMLSelectElement | null>(null);
  const activeBowlerIdRef = useRef<number | null>(null);
  const priorBowlerIdRef = useRef<number | null>(null);
  const [isSaving, setIsSaving] = useState(false);
  const isSavingRef = useRef(false);
  // Requests are numbered as they start, so a slow refresh cannot replace a newer score.
  const requestCountRef = useRef(0);
  const shownRequestRef = useRef(0);
  const hasWriteAccess = canWrite(authSession);
  const isAnonymousUser = authSession === null;

  const isConfigurableExtraEvent = (eventType: string) => ['Wide', 'NoBall', 'Bye', 'LegBye'].includes(eventType);

  const requiresRetirementReplacement = useCallback((delivery: PendingDelivery | null): boolean => {
    if (!delivery || !liveState?.currentInnings?.striker) {
      return false;
    }

    const rules = liveState.match.matchRules;
    const striker = liveState.currentInnings.striker;

    const projectedRuns = delivery.eventType === 'Runs'
      ? striker.runs + Math.max(0, Math.trunc(delivery.runs ?? 0))
      : striker.runs;

    const projectedBalls = striker.balls + ((delivery.eventType === 'Runs' || delivery.eventType === 'Bye' || delivery.eventType === 'LegBye' || delivery.eventType === 'NoBall') ? 1 : 0);

    const breachedRuns = typeof rules?.maxRunsPerBatter === 'number' && projectedRuns >= rules.maxRunsPerBatter;
    const breachedBalls = typeof rules?.maxBallsPerBatter === 'number' && projectedBalls >= rules.maxBallsPerBatter;

    return breachedRuns || breachedBalls;
  }, [liveState]);

  const load = useCallback(async (isCurrent: () => boolean) => {
    const request = ++requestCountRef.current;
    const isNewest = () => isCurrent() && !isSavingRef.current && request > shownRequestRef.current;
    try {
      const response = await apiRequest<LiveScoreResponse>(`match/${matchId}/live`);
      if (isNewest()) {
        shownRequestRef.current = request;
        setLiveState(response);
        setErrorMessage(null);
      }
    } catch (error) {
      if (isNewest()) {
        setErrorMessage((error as Error).message);
      }
    } finally {
      if (isCurrent()) {
        setIsLoading(false);
      }
    }
  }, [matchId]);

  // Undoing the last ball reopens a completed match, which starts the updates again.
  const isCompleted = liveState?.match.matchId === Number(matchId) && liveState.match.status === 'Completed';
  usePolling(load, 5000, !isCompleted);

  // Follow the striker, but keep an unsaved choice when an update brings no change.
  const currentStrikerId = liveState?.currentInnings?.striker?.playerId;
  useEffect(() => {
    setStrikeSelection(currentStrikerId?.toString() ?? '');
  }, [currentStrikerId]);

  useEffect(() => {
    if (!liveState) {
      return;
    }

    if ((liveState.canStartInnings || liveState.canStartNextInnings) && liveState.availableBatters.length >= 2) {
      setStrikerId((currentValue) => currentValue || liveState.availableBatters[0].playerId.toString());
      setNonStrikerId((currentValue) => currentValue || liveState.availableBatters[1].playerId.toString());
    }

    if ((pendingDelivery?.eventType === 'Wicket' || requiresRetirementReplacement(pendingDelivery)) && liveState.availableBatters.length > 0) {
      // Whether someone who retired hurt can bat again is the scorer's decision, so never preselect them.
      const batterYetToBat = liveState.availableBatters.find((batter) => !isRetiredHurt(liveState, batter.playerId));
      setNextBatterId((currentValue) => currentValue || (batterYetToBat?.playerId.toString() ?? ''));
    }

    const currentInnings = liveState.currentInnings;
    const currentBowlerId = currentInnings?.currentBowler?.playerId;

    if (currentBowlerId) {
      if (activeBowlerIdRef.current !== currentBowlerId) {
        priorBowlerIdRef.current = activeBowlerIdRef.current;
        activeBowlerIdRef.current = currentBowlerId;
      }
      setBowlerId(currentBowlerId.toString());
    }

    const isEndOfOverAwaitingConfirmation = currentInnings
      && currentInnings.requiresBowlerSelection
      && !currentInnings.isComplete
      && currentInnings.overs !== '0.0'
      && currentInnings.recentDeliveries.length > 0;

    if (!isEndOfOverAwaitingConfirmation) {
      setBowlerPromptKey(null);
      return;
    }

    const promptKey = `${currentInnings.inningsId}:${currentInnings.overs}`;
    if (promptKey !== acknowledgedBowlerPromptKey) {
      const defaultNextBowlerId = priorBowlerIdRef.current;
      const hasValidDefault = defaultNextBowlerId
        && defaultNextBowlerId !== currentInnings.previousBowlerId
        && liveState.availableBowlers.some((bowler) => bowler.playerId === defaultNextBowlerId);

      setBowlerId(hasValidDefault ? defaultNextBowlerId.toString() : '');
      setBowlerPromptKey(promptKey);
    }
  }, [acknowledgedBowlerPromptKey, liveState, pendingDelivery, requiresRetirementReplacement]);

  /** Sends one scoring action at a time, so a double click cannot send it twice. */
  const save = async (action: string, body: object, onSaved: (response: LiveScoreResponse) => void) => {
    if (!matchId || !hasWriteAccess || isSavingRef.current) {
      return;
    }

    isSavingRef.current = true;
    setIsSaving(true);
    try {
      const response = await apiRequest<LiveScoreResponse>(`match/${matchId}/live/${action}`, {
        method: 'POST',
        body: JSON.stringify(body),
        signal: AbortSignal.timeout(SAVE_TIMEOUT_MS)
      });
      setLiveState(response);
      setErrorMessage(null);
      onSaved(response);
    } catch (error) {
      setErrorMessage((error as Error).name === 'TimeoutError'
        ? 'The server did not answer in time. Check the score, then try again.'
        : (error as Error).message);
    } finally {
      // Anything requested before now may be older than what was just saved.
      shownRequestRef.current = ++requestCountRef.current;
      isSavingRef.current = false;
      setIsSaving(false);
    }
  };

  const handleStartInnings = async () => {
    if (!strikerId || !nonStrikerId) {
      setErrorMessage('Select both opening batters before starting the innings.');
      return;
    }

    await save('innings', { strikerId: Number(strikerId), nonStrikerId: Number(nonStrikerId) }, (response) => {
      setStatusMessage(response.canStartNextInnings ? 'Second innings ready.' : 'Live scoring has started.');
    });
  };

  const handleConfirmDelivery = async () => {
    if (!pendingDelivery) {
      return;
    }

    await save('delivery', {
      requestId: pendingDelivery.requestId,
      eventType: pendingDelivery.eventType,
      runs: pendingDelivery.runs,
      noBallAdditionalType: pendingDelivery.eventType === 'NoBall' ? pendingDelivery.noBallAdditionalType ?? 'Runs' : undefined,
      bowlerId: bowlerId ? Number(bowlerId) : undefined,
      dismissalType: pendingDelivery.eventType === 'Wicket' ? dismissalType : undefined,
      nextBatterId: nextBatterId && nextBatterId !== NO_BATTER_AVAILABLE ? Number(nextBatterId) : undefined,
      fielderId: pendingDelivery.eventType === 'Wicket' && fielderId ? Number(fielderId) : undefined,
      secondFielderId: pendingDelivery.eventType === 'Wicket' && secondFielderId ? Number(secondFielderId) : undefined
    }, () => {
      setPendingDelivery(null);
      setDismissalType('Bowled');
      setNextBatterId('');
      setFielderId('');
      setSecondFielderId('');
      setStatusMessage(`${pendingDelivery.label} recorded.`);
    });
  };

  const handleUndo = async () => {
    const isReopening = Boolean(liveState?.endedEarly);
    // Read before asking, because the score can refresh while the question is open.
    const request = isReopening ? { reopen: true } : { deliveryId: liveState?.lastDeliveryId };
    if (!window.confirm(isReopening ? 'Reopen this match? No deliveries are removed.' : 'Undo the last recorded delivery?')) {
      return;
    }

    await save('undo', request, () => {
      setPendingDelivery(null);
      setStatusMessage(isReopening ? 'The match is open again.' : 'The last delivery was removed.');
    });
  };

  const handleChangeStrike = async () => {
    if (!strikeSelection) {
      return;
    }

    await save('strike', { strikerId: Number(strikeSelection) }, () => setStatusMessage('Strike updated.'));
  };

  const handleMatchControl = async (action: 'Pause' | 'Resume' | 'End') => {
    const reason = matchControlReason.trim();
    if (!reason && action !== 'Resume') {
      setErrorMessage('Enter a reason before pausing or ending the game.');
      return;
    }

    await save('control', action === 'Resume' ? { action } : { action, reason }, () => {
      setMatchControlReason('');
      setPendingDelivery(null);
      setStatusMessage(action === 'Pause'
        ? 'Game paused.'
        : action === 'Resume'
          ? 'Game resumed.'
          : 'Game ended early.');
    });
  };

  const currentInnings = liveState?.currentInnings;
  const isMatchPaused = liveState?.match.status?.toLowerCase() === 'paused';
  const isMatchOver = liveState?.match.status === 'Completed';
  const isScoringClosed = isMatchPaused || isMatchOver;
  const requiresBowlerSelection = Boolean(currentInnings?.requiresBowlerSelection);
  const isBowlerPromptActive = Boolean(bowlerPromptKey);
  const isBowlerReadyForNextDelivery = !requiresBowlerSelection || Boolean(bowlerId);
  const selectableNextOverBowlers = liveState
    ? (requiresBowlerSelection
      ? liveState.availableBowlers.filter((bowler) => bowler.playerId !== currentInnings?.previousBowlerId)
      : liveState.availableBowlers)
    : [];

  const mustChooseNextBatter = Boolean(liveState && pendingDelivery)
    && liveState!.availableBatters.length > 0
    && !nextBatterId
    && (pendingDelivery!.eventType === 'Wicket' || requiresRetirementReplacement(pendingDelivery));

  const nextBatterOptions = liveState && (
    <>
      <option value="">Select next batter</option>
      {liveState.availableBatters.map((batter) => (
        <option key={batter.playerId} value={batter.playerId}>
          {batter.playerName}{isRetiredHurt(liveState, batter.playerId) ? ' (retired hurt)' : ''}
        </option>
      ))}
      {liveState.availableBatters.every((batter) => isRetiredHurt(liveState, batter.playerId)) && (
        <option value={NO_BATTER_AVAILABLE}>No batter able to return</option>
      )}
    </>
  );

  const dismissBowlerPrompt = () => {
    if (!bowlerPromptKey) {
      return;
    }

    setAcknowledgedBowlerPromptKey(bowlerPromptKey);
    setBowlerPromptKey(null);

    window.setTimeout(() => {
      nextBowlerSelectRef.current?.focus();
    }, 0);
  };

  const handlePendingExtraRunsChange = (value: string) => {
    if (!pendingDelivery || !isConfigurableExtraEvent(pendingDelivery.eventType)) {
      return;
    }

    const parsedValue = Number(value);
    if (!Number.isFinite(parsedValue)) {
      return;
    }

    const normalizedRuns = pendingDelivery.eventType === 'Wide' || pendingDelivery.eventType === 'NoBall'
      ? Math.max(0, Math.trunc(parsedValue))
      : Math.max(1, Math.trunc(parsedValue));

    setPendingDelivery({
      ...pendingDelivery,
      runs: normalizedRuns
    });
  };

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
            <button className="secondary-button inline-action" onClick={handleUndo} disabled={isSaving}>{liveState.endedEarly ? 'Reopen match' : 'Undo last'}</button>
          )}
        </div>
      </div>

      {statusMessage && <p className="status-banner success-banner">{statusMessage}</p>}
      {errorMessage && <p className="status-banner error-banner">{errorMessage}</p>}
      {isMatchPaused && (
        <p className="status-banner warning-banner">
          Game paused{liveState.match.pauseReason ? `: ${liveState.match.pauseReason}` : ''}
        </p>
      )}
      {isMatchOver && (
        <p className="status-banner warning-banner">
          Match finished{liveState.match.result ? `: ${liveState.match.result}` : ''}
        </p>
      )}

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
            <button onClick={handleStartInnings} disabled={isSaving}>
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
                  <span
                    key={`${ball}-${index}`}
                    className={ball === '|' ? 'live-delivery-marker' : 'live-delivery-pill'}
                  >
                    {ball === '0' ? '•' : ball}
                  </span>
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
                <>
                  {isBowlerPromptActive && !isScoringClosed && (
                    <div className="live-confirmation-panel" role="alert" aria-live="polite">
                      <p className="wireframe-copy">
                        Over complete. Confirm whether you want to change the bowler before recording the next ball.
                      </p>
                      <div className="live-confirmation-actions">
                        <button onClick={dismissBowlerPrompt}>Select new bowler</button>
                      </div>
                    </div>
                  )}
                  <label>
                    Bowler for the next over
                    <select
                      ref={nextBowlerSelectRef}
                      value={bowlerId}
                      onChange={(event) => setBowlerId(event.target.value)}
                    >
                      <option value="">Select bowler</option>
                      {selectableNextOverBowlers.map((bowler) => (
                        <option key={bowler.playerId} value={bowler.playerId}>{bowler.playerName}</option>
                      ))}
                    </select>
                  </label>
                </>
              )}
            </article>
          </div>

          {!isAnonymousUser && (
            <div className="live-actions-layout">
              <div className="surface-card">
                <div className="surface-card-header">
                  <div>
                    <p className="surface-section-label">Ball-by-ball</p>
                    <h2>Record the next delivery</h2>
                  </div>
                </div>
                {!hasWriteAccess && <p>Sign in as an admin or scorer to record deliveries.</p>}
                {hasWriteAccess && requiresBowlerSelection && !isBowlerPromptActive && !bowlerId && (
                  <p className="wireframe-copy">Select a bowler before recording the next delivery.</p>
                )}
                <div className="live-action-grid">
                  {deliveryActions.map((action) => (
                    <button
                      key={`${action.eventType}-${action.label}`}
                      className="live-action-button"
                      disabled={isSaving || !hasWriteAccess || currentInnings.isComplete || isBowlerPromptActive || !isBowlerReadyForNextDelivery || isScoringClosed}
                      aria-label={action.ariaLabel ?? action.label}
                      title={action.tooltip ?? action.label}
                      onClick={() => setPendingDelivery({ ...action, requestId: createRequestId() })}
                    >
                      {action.symbol ? (
                        <>
                          <span className="live-action-symbol" aria-hidden="true">{action.symbol}</span>
                          <span className="live-action-label">{action.label}</span>
                        </>
                      ) : action.label}
                    </button>
                  ))}
                </div>
                {hasWriteAccess && currentInnings.striker && currentInnings.nonStriker && (
                  <div className="live-confirmation-panel">
                    <label>
                      Batter on strike
                      <select value={strikeSelection} onChange={(event) => setStrikeSelection(event.target.value)}>
                        <option value={currentInnings.striker.playerId}>{currentInnings.striker.playerName}</option>
                        <option value={currentInnings.nonStriker.playerId}>{currentInnings.nonStriker.playerName}</option>
                      </select>
                    </label>
                    <button
                      className="secondary-button inline-action"
                      onClick={handleChangeStrike}
                      disabled={isSaving || isBowlerPromptActive || isScoringClosed}
                    >
                      Update strike batter
                    </button>
                  </div>
                )}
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
                    {requiresRetirementReplacement(pendingDelivery) && (
                      <p className="wireframe-copy">This delivery will retire the striker based on match limits. Select the next batter.</p>
                    )}
                    {isConfigurableExtraEvent(pendingDelivery.eventType) && (
                      <label>
                        {(pendingDelivery.eventType === 'NoBall' || pendingDelivery.eventType === 'Wide') ? 'Additional runs (optional)' : 'Extra runs'}
                        <input
                          type="number"
                          min={pendingDelivery.eventType === 'NoBall' || pendingDelivery.eventType === 'Wide' ? 0 : 1}
                          max={10}
                          step={1}
                          value={pendingDelivery.runs ?? (pendingDelivery.eventType === 'NoBall' || pendingDelivery.eventType === 'Wide' ? 0 : 1)}
                          onChange={(event) => handlePendingExtraRunsChange(event.target.value)}
                        />
                      </label>
                    )}
                    {pendingDelivery.eventType === 'NoBall' && (
                      <label>
                        Additional runs type
                        <select
                          value={pendingDelivery.noBallAdditionalType ?? 'Runs'}
                          onChange={(event) => setPendingDelivery({
                            ...pendingDelivery,
                            noBallAdditionalType: event.target.value === 'Byes' ? 'Byes' : 'Runs'
                          })}
                        >
                          <option value="Runs">Runs off the bat</option>
                          <option value="Byes">Byes</option>
                        </select>
                      </label>
                    )}
                    {pendingDelivery.eventType === 'Wicket' && (
                      <>
                        <label>
                          Dismissal type
                          <select value={dismissalType} onChange={(event) => { setDismissalType(event.target.value); setFielderId(''); setSecondFielderId(''); }}>
                            <option value="Bowled">Bowled</option>
                            <option value="Caught">Caught</option>
                            <option value="LBW">LBW</option>
                            <option value="Run out">Run out</option>
                            <option value="Stumped">Stumped</option>
                            <option value="Retired hurt">Retired hurt (not out)</option>
                          </select>
                        </label>
                        {dismissalType === 'Retired hurt' && (
                          <p className="wireframe-copy">This does not count as a wicket or a ball, and the batter can return later.</p>
                        )}
                        {(dismissalType === 'Caught' || dismissalType === 'Stumped') && (
                          <label>
                            {dismissalType === 'Stumped' ? 'Wicket keeper' : 'Fielder (catcher)'}
                            <select value={fielderId} onChange={(event) => setFielderId(event.target.value)}>
                              <option value="">Select fielder</option>
                              {liveState.availableBowlers.map((fielder) => (
                                <option key={fielder.playerId} value={fielder.playerId}>{fielder.playerName}</option>
                              ))}
                            </select>
                          </label>
                        )}
                        {dismissalType === 'Run out' && (
                          <>
                            <label>
                              Fielder (primary)
                              <select value={fielderId} onChange={(event) => setFielderId(event.target.value)}>
                                <option value="">Select fielder</option>
                                {liveState.availableBowlers.map((fielder) => (
                                  <option key={fielder.playerId} value={fielder.playerId}>{fielder.playerName}</option>
                                ))}
                              </select>
                            </label>
                            <label>
                              Second fielder (optional)
                              <select value={secondFielderId} onChange={(event) => setSecondFielderId(event.target.value)}>
                                <option value="">None</option>
                                {liveState.availableBowlers.map((fielder) => (
                                  <option key={fielder.playerId} value={fielder.playerId}>{fielder.playerName}</option>
                                ))}
                              </select>
                            </label>
                          </>
                        )}
                        {liveState.availableBatters.length > 0 && (
                          <label>
                            Next batter
                            <select value={nextBatterId} onChange={(event) => setNextBatterId(event.target.value)}>
                              {nextBatterOptions}
                            </select>
                          </label>
                        )}
                      </>
                    )}
                    {pendingDelivery.eventType !== 'Wicket' && requiresRetirementReplacement(pendingDelivery) && liveState.availableBatters.length > 0 && (
                      <label>
                        Next batter (retired out)
                        <select value={nextBatterId} onChange={(event) => setNextBatterId(event.target.value)}>
                          {nextBatterOptions}
                        </select>
                      </label>
                    )}
                    <div className="live-confirmation-actions">
                      <button
                        onClick={handleConfirmDelivery}
                        disabled={isSaving || !hasWriteAccess || isBowlerPromptActive || !isBowlerReadyForNextDelivery || isScoringClosed || mustChooseNextBatter}
                      >
                        {isSaving ? 'Saving...' : 'Confirm action'}
                      </button>
                      <button className="secondary-button inline-action" disabled={isSaving} onClick={() => setPendingDelivery(null)}>Cancel</button>
                    </div>
                  </div>
                ) : (
                  <p className="wireframe-copy">Choose a scoring action to review it here before applying it.</p>
                )}
              </div>

              {hasWriteAccess && !isMatchOver && (
                <div className="surface-card">
                  <div className="surface-card-header">
                    <div>
                      <p className="surface-section-label">Match control</p>
                      <h2>{isMatchPaused ? 'Resume or end early' : 'Pause or end early'}</h2>
                    </div>
                  </div>
                  <div className="live-confirmation-panel">
                    <label>
                      {isMatchPaused ? 'Reason for ending early' : 'Reason'}
                      <input
                        type="text"
                        maxLength={180}
                        value={matchControlReason}
                        onChange={(event) => setMatchControlReason(event.target.value)}
                        placeholder="Weather, injury, bad light, etc."
                      />
                    </label>
                    <div className="live-confirmation-actions">
                      <button disabled={isSaving} onClick={() => handleMatchControl(isMatchPaused ? 'Resume' : 'Pause')}>
                        {isMatchPaused ? 'Resume game' : 'Pause game'}
                      </button>
                      <button className="secondary-button inline-action" disabled={isSaving} onClick={() => handleMatchControl('End')}>End game early</button>
                    </div>
                  </div>
                </div>
              )}
            </div>
          )}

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
                      <small className="entity-meta">
                        {describeBatter(batter, isMatchOver || currentInnings.isComplete)}
                      </small>
                    </div>
                    {batter.hasBatted !== false && <span>{batter.runs} ({batter.balls})</span>}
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

export default LiveScoringDashboard;
