import React from 'react';
import { describeBatter } from './batterStatus';
import { LiveInningsState } from './types';

interface InningsCardsProps {
  currentInnings: LiveInningsState;
  isInningsOver: boolean;
}

const InningsCards: React.FC<InningsCardsProps> = ({
  currentInnings,
  isInningsOver
}) => (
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
                {describeBatter(batter, isInningsOver)}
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
      <table className="bowling-figures">
        <thead>
          <tr>
            <th scope="col">Bowler</th>
            <th scope="col">Overs</th>
            <th scope="col">Mdns</th>
            <th scope="col">Runs</th>
            <th scope="col">Wkts</th>
          </tr>
        </thead>
        <tbody>
          {currentInnings.bowlingScorecard.map((bowler) => (
            <tr key={bowler.playerId}>
              <th scope="row">
                {bowler.playerName}
                <small className="entity-meta">Economy {bowler.economy.toFixed(2)}</small>
              </th>
              <td>{bowler.overs}</td>
              <td>{bowler.maidens}</td>
              <td>{bowler.runsConceded}</td>
              <td>{bowler.wickets}</td>
            </tr>
          ))}
        </tbody>
      </table>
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
);

export default InningsCards;
