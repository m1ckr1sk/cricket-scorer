import React from 'react';
import { LiveScoreResponse } from './types';

interface StartInningsProps {
  liveState: LiveScoreResponse;
  strikerId: string;
  onStrikerChange: (playerId: string) => void;
  nonStrikerId: string;
  onNonStrikerChange: (playerId: string) => void;
  hasWriteAccess: boolean;
  isSaving: boolean;
  onStart: () => void;
}

const StartInnings: React.FC<StartInningsProps> = ({
  liveState,
  strikerId,
  onStrikerChange,
  nonStrikerId,
  onNonStrikerChange,
  hasWriteAccess,
  isSaving,
  onStart
}) => (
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
        <select value={strikerId} onChange={(event) => onStrikerChange(event.target.value)}>
          <option value="">Select striker</option>
          {liveState.availableBatters.map((batter) => (
            <option key={batter.playerId} value={batter.playerId}>{batter.playerName}</option>
          ))}
        </select>
      </label>
      <label>
        Non-striker
        <select value={nonStrikerId} onChange={(event) => onNonStrikerChange(event.target.value)}>
          <option value="">Select non-striker</option>
          {liveState.availableBatters.map((batter) => (
            <option key={batter.playerId} value={batter.playerId}>{batter.playerName}</option>
          ))}
        </select>
      </label>
    </div>
    {hasWriteAccess ? (
      <button onClick={onStart} disabled={isSaving}>
        {liveState.canStartNextInnings ? 'Start next innings' : 'Start innings'}
      </button>
    ) : (
      <p>Sign in as an admin or scorer to operate the live scoring console.</p>
    )}
  </div>
);

export default StartInnings;
