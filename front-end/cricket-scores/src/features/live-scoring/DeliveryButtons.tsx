import React from 'react';
import { LiveInningsState, PendingDelivery } from './types';

export type DeliveryAction = Omit<PendingDelivery, 'requestId' | 'afterDeliveryId'> & {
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
  { label: '5', eventType: 'Runs', runs: 5 },
  { label: '6', eventType: 'Runs', runs: 6 },
  { label: 'Wide', eventType: 'Wide', runs: 0, symbol: '✕', ariaLabel: 'Wide', tooltip: 'Wide (✕)' },
  { label: 'No ball', eventType: 'NoBall', runs: 0, noBallAdditionalType: 'Runs', symbol: '○', ariaLabel: 'No ball', tooltip: 'No ball (○)' },
  { label: 'Bye', eventType: 'Bye', runs: 1, symbol: '△', ariaLabel: 'Bye', tooltip: 'Bye (△)' },
  { label: 'Leg bye', eventType: 'LegBye', runs: 1, symbol: '▽', ariaLabel: 'Leg bye', tooltip: 'Leg bye (▽)' },
  { label: 'Wicket', eventType: 'Wicket', symbol: 'W', ariaLabel: 'Wicket', tooltip: 'Wicket (W)' }
];

interface DeliveryButtonsProps {
  currentInnings: LiveInningsState;
  hasWriteAccess: boolean;
  mustSelectBowler: boolean;
  isDisabled: boolean;
  onSelect: (delivery: DeliveryAction) => void;
  strikeSelection: string;
  onStrikeSelectionChange: (playerId: string) => void;
  onStrikeSave: () => void;
  isStrikeDisabled: boolean;
}

const DeliveryButtons: React.FC<DeliveryButtonsProps> = ({
  currentInnings,
  hasWriteAccess,
  mustSelectBowler,
  isDisabled,
  onSelect,
  strikeSelection,
  onStrikeSelectionChange,
  onStrikeSave,
  isStrikeDisabled
}) => (
  <div className="surface-card">
    <div className="surface-card-header">
      <div>
        <p className="surface-section-label">Ball-by-ball</p>
        <h2>Record the next delivery</h2>
      </div>
    </div>
    {!hasWriteAccess && <p>Sign in as an admin or scorer to record deliveries.</p>}
    {hasWriteAccess && mustSelectBowler && (
      <p className="wireframe-copy">Select a bowler before recording the next delivery.</p>
    )}
    <div className="live-action-grid">
      {deliveryActions.map((action) => (
        <button
          key={`${action.eventType}-${action.label}`}
          className="live-action-button"
          disabled={isDisabled}
          aria-label={action.ariaLabel ?? action.label}
          title={action.tooltip ?? action.label}
          onClick={() => onSelect(action)}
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
          <select value={strikeSelection} onChange={(event) => onStrikeSelectionChange(event.target.value)}>
            <option value={currentInnings.striker.playerId}>{currentInnings.striker.playerName}</option>
            <option value={currentInnings.nonStriker.playerId}>{currentInnings.nonStriker.playerName}</option>
          </select>
        </label>
        <button
          className="secondary-button inline-action"
          onClick={onStrikeSave}
          disabled={isStrikeDisabled}
        >
          Update strike batter
        </button>
      </div>
    )}
  </div>
);

export default DeliveryButtons;
