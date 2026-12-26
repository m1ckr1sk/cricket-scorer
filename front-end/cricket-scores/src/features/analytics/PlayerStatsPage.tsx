import React, { useEffect, useState } from 'react';
import { apiRequest } from '../../shared/api';
import { PlayerAnalyticsResponse } from './types';

type ActiveTab = 'batting' | 'bowling';

const PlayerStatsPage: React.FC = () => {
  const [stats, setStats] = useState<PlayerAnalyticsResponse | null>(null);
  const [isLoading, setIsLoading] = useState(true);
  const [activeTab, setActiveTab] = useState<ActiveTab>('batting');

  useEffect(() => {
    const load = async () => {
      try {
        const response = await apiRequest<PlayerAnalyticsResponse>('analytics/players');
        setStats(response);
      } catch (error) {
        console.error('Error fetching analytics:', error);
      } finally {
        setIsLoading(false);
      }
    };

    load();
  }, []);

  const tabStyle = (tab: ActiveTab): React.CSSProperties => ({
    flex: 1,
    borderRadius: 0,
    padding: '0.85rem 1rem',
    color: activeTab === tab ? 'var(--primary)' : 'var(--text-muted)',
    borderBottom: activeTab === tab ? '2px solid var(--primary)' : '2px solid transparent',
    background: 'none',
    border: 'none',
    fontFamily: "'Lexend', sans-serif",
    fontWeight: 700,
    fontSize: '0.78rem',
    letterSpacing: '0.08em',
    textTransform: 'uppercase',
    cursor: 'pointer',
  });

  const thStyle: React.CSSProperties = {
    padding: '0.65rem 0.5rem',
    textAlign: 'right',
    fontSize: '0.7rem',
    fontWeight: 700,
    letterSpacing: '0.08em',
    textTransform: 'uppercase',
    color: 'var(--text-muted)',
  };

  const thLeftStyle: React.CSSProperties = { ...thStyle, textAlign: 'left', padding: '0.65rem 0.85rem' };

  const skippedMatches = stats?.skippedMatches ?? [];

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Analytics</p>
          <h1>Player Statistics</h1>
          <p className="wireframe-copy">Aggregated batting and bowling statistics from completed matches, including matches ended early.</p>
        </div>
      </div>

      {isLoading && <p>Loading statistics...</p>}

      {skippedMatches.length > 0 && (
        <p className="status-banner warning-banner" role="status">
          These figures are incomplete. Some matches could not be read:{' '}
          {skippedMatches.map((match) => match.name || `Match ${match.matchId}`).join(', ')}.
        </p>
      )}

      {!isLoading && stats && (
        <div className="surface-card" style={{ padding: 0, overflow: 'hidden' }}>
          <div style={{ display: 'flex', borderBottom: '1px solid rgba(65,73,68,0.45)' }}>
            <button style={tabStyle('batting')} onClick={() => setActiveTab('batting')}>
              Batting
            </button>
            <button style={tabStyle('bowling')} onClick={() => setActiveTab('bowling')}>
              Bowling
            </button>
          </div>

          <div style={{ padding: '1.35rem' }}>
            {activeTab === 'batting' && (
              <>
                {stats.batting.length === 0 ? (
                  <p className="status-banner warning-banner">No batting data available from completed matches yet.</p>
                ) : (
                  <div style={{ overflowX: 'auto' }}>
                    <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                      <thead>
                        <tr style={{ background: 'rgba(50,53,54,0.5)' }}>
                          <th style={thLeftStyle}>Player</th>
                          <th style={thStyle}>Mat</th>
                          <th style={thStyle}>Inn</th>
                          <th style={thStyle}>NO</th>
                          <th style={thStyle}>Runs</th>
                          <th style={thStyle}>HS</th>
                          <th style={thStyle}>Avg</th>
                          <th style={thStyle}>SR</th>
                          <th style={thStyle}>50s</th>
                          <th style={thStyle}>100s</th>
                          <th style={thStyle}>4s</th>
                          <th style={{ ...thStyle, padding: '0.65rem 0.85rem' }}>6s</th>
                        </tr>
                      </thead>
                      <tbody>
                        {stats.batting.map((player) => (
                          <tr key={player.playerId} style={{ borderTop: '1px solid rgba(65,73,68,0.2)' }}>
                            <td style={{ padding: '0.75rem 0.85rem' }}>
                              <p style={{ margin: 0, color: 'var(--primary)', fontWeight: 600 }}>{player.playerName}</p>
                              {player.clubName && (
                                <p style={{ margin: 0, fontSize: '0.75rem', color: 'var(--text-muted)' }}>{player.clubName}</p>
                              )}
                            </td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.matches}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.innings}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.notOuts}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', fontWeight: 700 }}>{player.totalRuns}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.highScore}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right' }}>{player.average.toFixed(2)}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.strikeRate.toFixed(1)}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.fifties}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.hundreds}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.fours}</td>
                            <td style={{ padding: '0.75rem 0.85rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.sixes}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </>
            )}

            {activeTab === 'bowling' && (
              <>
                {stats.bowling.length === 0 ? (
                  <p className="status-banner warning-banner">No bowling data available from completed matches yet.</p>
                ) : (
                  <div style={{ overflowX: 'auto' }}>
                    <table style={{ width: '100%', borderCollapse: 'collapse' }}>
                      <thead>
                        <tr style={{ background: 'rgba(50,53,54,0.5)' }}>
                          <th style={thLeftStyle}>Player</th>
                          <th style={thStyle}>Mat</th>
                          <th style={thStyle}>Ov</th>
                          <th style={thStyle}>M</th>
                          <th style={thStyle}>R</th>
                          <th style={thStyle}>W</th>
                          <th style={thStyle}>Avg</th>
                          <th style={thStyle}>Eco</th>
                          <th style={{ ...thStyle, padding: '0.65rem 0.85rem' }}>Best</th>
                        </tr>
                      </thead>
                      <tbody>
                        {stats.bowling.map((player) => (
                          <tr key={player.playerId} style={{ borderTop: '1px solid rgba(65,73,68,0.2)' }}>
                            <td style={{ padding: '0.75rem 0.85rem' }}>
                              <p style={{ margin: 0, color: 'var(--primary)', fontWeight: 600 }}>{player.playerName}</p>
                              {player.clubName && (
                                <p style={{ margin: 0, fontSize: '0.75rem', color: 'var(--text-muted)' }}>{player.clubName}</p>
                              )}
                            </td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.matches}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.overs}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.maidens}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text)' }}>{player.runsConceded}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', fontWeight: 700, color: 'var(--secondary)' }}>{player.wickets}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right' }}>{player.average > 0 ? player.average.toFixed(2) : '-'}</td>
                            <td style={{ padding: '0.75rem 0.5rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.economy.toFixed(1)}</td>
                            <td style={{ padding: '0.75rem 0.85rem', textAlign: 'right', color: 'var(--text-muted)' }}>{player.bestBowling}</td>
                          </tr>
                        ))}
                      </tbody>
                    </table>
                  </div>
                )}
              </>
            )}
          </div>
        </div>
      )}

      {!isLoading && !stats && (
        <p className="status-banner error-banner">Failed to load statistics. Please try again later.</p>
      )}
    </section>
  );
};

export default PlayerStatsPage;
