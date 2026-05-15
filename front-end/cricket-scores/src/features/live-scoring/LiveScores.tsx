import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiRequest } from '../../shared/api';
import { Match } from './types';

function formatMatchDate(value?: string): string {
  if (!value) {
    return 'No date set';
  }

  const parsedDate = new Date(value);
  return Number.isNaN(parsedDate.getTime()) ? value : parsedDate.toLocaleDateString();
}

const LiveScores: React.FC = () => {
  const [matches, setMatches] = useState<Match[]>([]);
  const [isLoading, setIsLoading] = useState(true);

  useEffect(() => {
    const fetchMatches = async () => {
      try {
        const response = await apiRequest<Match[]>('match');
        setMatches(response);
      } catch (error) {
        console.error('Error fetching matches:', error);
      } finally {
        setIsLoading(false);
      }
    };

    fetchMatches();
    const intervalId = setInterval(fetchMatches, 10000);

    return () => clearInterval(intervalId);
  }, []);

  const selectableMatches = matches.filter((match) => match.status !== 'Completed');

  return (
    <section className="page-section">
      <h1>Live Cricket Matches</h1>
      {isLoading && <p>Loading matches...</p>}
      {!isLoading && selectableMatches.length === 0 && <p>No matches available for live scoring.</p>}
      <div className="match-grid">
        {selectableMatches.map((match) => (
          <article key={match.matchId} className="match-card">
            <p className="match-card-eyebrow">{match.status ?? 'Draft'}</p>
            <h2>{match.name || `Match ${match.matchId}`}</h2>
            <p><strong>Venue:</strong> {match.venue}</p>
            <p><strong>Date:</strong> {formatMatchDate(match.date)}</p>
            {match.matchType && <p><strong>Format:</strong> {match.matchType}</p>}
            {match.result && <p><strong>Result:</strong> {match.result}</p>}
            <Link className="secondary-button live-console-link" to={`/live-scoring/${match.matchId}`}>
              {match.status === 'Live' ? 'Open live console' : 'Manage live scoring'}
            </Link>
          </article>
        ))}
      </div>
    </section>
  );
};

export default LiveScores;
