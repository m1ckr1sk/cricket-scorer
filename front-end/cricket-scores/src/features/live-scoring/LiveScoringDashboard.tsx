import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiRequest } from '../../shared/api';
import { AuthSession, canWrite } from '../../shared/auth';
import { usePolling } from '../../shared/polling/usePolling';
import { isRetiredHurt, NO_BATTER_AVAILABLE } from './batterStatus';
import DeliveryButtons, { DeliveryAction } from './DeliveryButtons';
import DeliveryConfirmation from './DeliveryConfirmation';
import InningsCards from './InningsCards';
import MatchControl from './MatchControl';
import { createRequestId } from './requestId';
import Scoreboard from './Scoreboard';
import StartInnings from './StartInnings';
import { LiveScoreResponse, PendingDelivery } from './types';
import { mustChooseNextStriker, newWicket, toWicketRequest } from './WicketForm';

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
  const [wicket, setWicket] = useState(newWicket);
  const [nextBatterId, setNextBatterId] = useState('');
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

  const requiresRetirementReplacement = useCallback((delivery: PendingDelivery | null): boolean => {
    if (!delivery || delivery.eventType === 'Wicket' || !liveState?.currentInnings?.striker) {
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

  const handleSelectDelivery = (delivery: DeliveryAction) => {
    setWicket(newWicket);
    setNextBatterId('');
    setPendingDelivery({ ...delivery, requestId: createRequestId(), afterDeliveryId: liveState?.lastDeliveryId ?? 0 });
  };

  const handleConfirmDelivery = async () => {
    if (!pendingDelivery || !currentInnings) {
      return;
    }

    const nextBatter = nextBatterId && nextBatterId !== NO_BATTER_AVAILABLE ? Number(nextBatterId) : undefined;
    await save('delivery', {
      requestId: pendingDelivery.requestId,
      afterDeliveryId: pendingDelivery.afterDeliveryId,
      eventType: pendingDelivery.eventType,
      runs: pendingDelivery.runs,
      noBallAdditionalType: pendingDelivery.eventType === 'NoBall' ? pendingDelivery.noBallAdditionalType ?? 'Runs' : undefined,
      bowlerId: bowlerId ? Number(bowlerId) : undefined,
      nextBatterId: nextBatter,
      ...(pendingDelivery.eventType === 'Wicket' && toWicketRequest(wicket, currentInnings, nextBatter))
    }, () => {
      setPendingDelivery(null);
      setWicket(newWicket);
      setNextBatterId('');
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

  const canRecord = !isSaving && hasWriteAccess && !isBowlerPromptActive && isBowlerReadyForNextDelivery && !isScoringClosed;
  const isPendingOutOfDate = pendingDelivery !== null && pendingDelivery.afterDeliveryId !== (liveState?.lastDeliveryId ?? 0);
  const mustChooseNextBatter = Boolean(liveState && pendingDelivery)
    && liveState!.availableBatters.length > 0
    && !nextBatterId
    && (pendingDelivery!.eventType === 'Wicket' || requiresRetirementReplacement(pendingDelivery));
  const isNextStrikerMissing = pendingDelivery?.eventType === 'Wicket'
    && !wicket.nextStriker
    && mustChooseNextStriker(wicket, currentInnings, Boolean(nextBatterId) && nextBatterId !== NO_BATTER_AVAILABLE);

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
        <StartInnings
          liveState={liveState}
          strikerId={strikerId}
          onStrikerChange={setStrikerId}
          nonStrikerId={nonStrikerId}
          onNonStrikerChange={setNonStrikerId}
          hasWriteAccess={hasWriteAccess}
          isSaving={isSaving}
          onStart={handleStartInnings}
        />
      )}

      {currentInnings && (
        <>
          <Scoreboard
            currentInnings={currentInnings}
            targetRuns={liveState.targetRuns}
            nextBowlers={selectableNextOverBowlers}
            bowlerId={bowlerId}
            onBowlerChange={setBowlerId}
            bowlerSelectRef={nextBowlerSelectRef}
            isBowlerPromptShown={isBowlerPromptActive && !isScoringClosed}
            onBowlerPromptDismiss={dismissBowlerPrompt}
          />

          {!isAnonymousUser && (
            <div className="live-actions-layout">
              <DeliveryButtons
                currentInnings={currentInnings}
                hasWriteAccess={hasWriteAccess}
                mustSelectBowler={requiresBowlerSelection && !isBowlerPromptActive && !bowlerId}
                isDisabled={!canRecord || currentInnings.isComplete}
                onSelect={handleSelectDelivery}
                strikeSelection={strikeSelection}
                onStrikeSelectionChange={setStrikeSelection}
                onStrikeSave={handleChangeStrike}
                isStrikeDisabled={isSaving || isBowlerPromptActive || isScoringClosed}
              />
              <DeliveryConfirmation
                liveState={liveState}
                pendingDelivery={pendingDelivery}
                onChange={setPendingDelivery}
                isStrikerRetiring={requiresRetirementReplacement(pendingDelivery)}
                wicket={wicket}
                onWicketChange={setWicket}
                nextBatterId={nextBatterId}
                onNextBatterChange={setNextBatterId}
                isSaving={isSaving}
                isOutOfDate={isPendingOutOfDate}
                isConfirmDisabled={!canRecord || isPendingOutOfDate || mustChooseNextBatter || isNextStrikerMissing}
                onConfirm={handleConfirmDelivery}
                onCancel={() => setPendingDelivery(null)}
              />
            </div>
          )}

          <InningsCards currentInnings={currentInnings} isInningsOver={isMatchOver || currentInnings.isComplete} />

          {hasWriteAccess && !isMatchOver && (
            <MatchControl
              isPaused={isMatchPaused}
              reason={matchControlReason}
              onReasonChange={setMatchControlReason}
              onAction={handleMatchControl}
              isSaving={isSaving}
            />
          )}
        </>
      )}
    </section>
  );
};

export default LiveScoringDashboard;
