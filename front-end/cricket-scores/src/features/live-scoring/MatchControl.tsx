import React from 'react';

interface MatchControlProps {
  isPaused: boolean;
  reason: string;
  onReasonChange: (reason: string) => void;
  onAction: (action: 'Pause' | 'Resume' | 'End') => void;
  isSaving: boolean;
}

const MatchControl: React.FC<MatchControlProps> = ({
  isPaused,
  reason,
  onReasonChange,
  onAction,
  isSaving
}) => (
  <div className="surface-card">
    <div className="surface-card-header">
      <div>
        <p className="surface-section-label">Match control</p>
        <h2>{isPaused ? 'Resume or end early' : 'Pause or end early'}</h2>
      </div>
    </div>
    <div className="live-confirmation-panel">
      <label>
        {isPaused ? 'Reason for ending early' : 'Reason'}
        <input
          type="text"
          maxLength={180}
          value={reason}
          onChange={(event) => onReasonChange(event.target.value)}
          placeholder="Weather, injury, bad light, etc."
        />
      </label>
      <div className="live-confirmation-actions">
        <button disabled={isSaving} onClick={() => onAction(isPaused ? 'Resume' : 'Pause')}>
          {isPaused ? 'Resume game' : 'Pause game'}
        </button>
        <button className="secondary-button inline-action" disabled={isSaving} onClick={() => onAction('End')}>End game early</button>
      </div>
    </div>
  </div>
);

export default MatchControl;
