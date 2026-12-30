import React from 'react';
import { isRetiredHurt, NO_BATTER_AVAILABLE } from './batterStatus';
import { LiveScoreResponse, PendingDelivery, WicketDetails } from './types';
import WicketForm from './WicketForm';

const isConfigurableExtraEvent = (eventType: string) => ['Wide', 'NoBall', 'Bye', 'LegBye'].includes(eventType);

interface DeliveryConfirmationProps {
  liveState: LiveScoreResponse;
  pendingDelivery: PendingDelivery | null;
  onChange: (delivery: PendingDelivery) => void;
  isStrikerRetiring: boolean;
  wicket: WicketDetails;
  onWicketChange: (wicket: WicketDetails) => void;
  nextBatterId: string;
  onNextBatterChange: (playerId: string) => void;
  isSaving: boolean;
  isOutOfDate: boolean;
  isConfirmDisabled: boolean;
  onConfirm: () => void;
  onCancel: () => void;
}

const DeliveryConfirmation: React.FC<DeliveryConfirmationProps> = ({
  liveState,
  pendingDelivery,
  onChange,
  isStrikerRetiring,
  wicket,
  onWicketChange,
  nextBatterId,
  onNextBatterChange,
  isSaving,
  isOutOfDate,
  isConfirmDisabled,
  onConfirm,
  onCancel
}) => {
  const nextBatterOptions = (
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

    onChange({
      ...pendingDelivery,
      runs: normalizedRuns
    });
  };

  return (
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
          {isOutOfDate && (
            <p className="status-banner warning-banner" role="alert">
              The score has changed since you chose this. Check it, then choose the delivery again if it still needs recording.
            </p>
          )}
          {isStrikerRetiring && (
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
                onChange={(event) => onChange({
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
            <WicketForm
              liveState={liveState}
              wicket={wicket}
              onChange={onWicketChange}
              nextBatter={liveState.availableBatters.find((batter) => batter.playerId.toString() === nextBatterId)}
            >
              {liveState.availableBatters.length > 0 && (
                <label>
                  Next batter
                  <select value={nextBatterId} onChange={(event) => onNextBatterChange(event.target.value)}>
                    {nextBatterOptions}
                  </select>
                </label>
              )}
            </WicketForm>
          )}
          {pendingDelivery.eventType !== 'Wicket' && isStrikerRetiring && liveState.availableBatters.length > 0 && (
            <label>
              Next batter (retired out)
              <select value={nextBatterId} onChange={(event) => onNextBatterChange(event.target.value)}>
                {nextBatterOptions}
              </select>
            </label>
          )}
          <div className="live-confirmation-actions">
            <button
              onClick={onConfirm}
              disabled={isConfirmDisabled}
            >
              {isSaving ? 'Saving...' : 'Confirm action'}
            </button>
            <button className="secondary-button inline-action" disabled={isSaving} onClick={onCancel}>Cancel</button>
          </div>
        </div>
      ) : (
        <p className="wireframe-copy">Choose a scoring action to review it here before applying it.</p>
      )}
    </div>
  );
};

export default DeliveryConfirmation;
