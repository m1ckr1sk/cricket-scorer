import React from 'react';
import { LiveInningsState, LivePlayerOption } from './types';

interface ScoreboardProps {
  currentInnings: LiveInningsState;
  targetRuns?: number | null;
  nextBowlers: LivePlayerOption[];
  bowlerId: string;
  onBowlerChange: (playerId: string) => void;
  bowlerSelectRef: React.Ref<HTMLSelectElement>;
  isBowlerPromptShown: boolean;
  onBowlerPromptDismiss: () => void;
}

const Scoreboard: React.FC<ScoreboardProps> = ({
  currentInnings,
  targetRuns,
  nextBowlers,
  bowlerId,
  onBowlerChange,
  bowlerSelectRef,
  isBowlerPromptShown,
  onBowlerPromptDismiss
}) => (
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
        {typeof targetRuns === 'number' && <span>Target {targetRuns}</span>}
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
          {isBowlerPromptShown && (
            <div className="live-confirmation-panel" role="alert" aria-live="polite">
              <p className="wireframe-copy">
                Over complete. Confirm whether you want to change the bowler before recording the next ball.
              </p>
              <div className="live-confirmation-actions">
                <button onClick={onBowlerPromptDismiss}>Select new bowler</button>
              </div>
            </div>
          )}
          <label>
            Bowler for the next over
            <select
              ref={bowlerSelectRef}
              value={bowlerId}
              onChange={(event) => onBowlerChange(event.target.value)}
            >
              <option value="">Select bowler</option>
              {nextBowlers.map((bowler) => (
                <option key={bowler.playerId} value={bowler.playerId}>{bowler.playerName}</option>
              ))}
            </select>
          </label>
        </>
      )}
    </article>
  </div>
);

export default Scoreboard;
