import React, { useEffect, useState } from 'react';
import { Link, useParams } from 'react-router-dom';
import { apiRequest } from '../../shared/api';
import { describeBatter } from './batterStatus';
import { MatchSummaryResponse } from './types';

function formatMatchDate(value?: string): string {
  if (!value) {
    return 'No date set';
  }

  const parsedDate = new Date(value);
  return Number.isNaN(parsedDate.getTime()) ? value : parsedDate.toLocaleDateString();
}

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
                              {describeBatter(batter, summary.match.status === 'Completed' || Boolean(activeInnings.isComplete))}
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

export default MatchSummaryPage;
