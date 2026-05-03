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

const MatchSummariesList: React.FC = () => {
  const [matches, setMatches] = useState<Match[]>([]);
  const [isLoading, setIsLoading] = useState(true);

  useEffect(() => {
    const load = async () => {
      try {
        const response = await apiRequest<Match[]>('match');
        setMatches(response);
      } catch (error) {
        console.error('Error fetching matches:', error);
      } finally {
        setIsLoading(false);
      }
    };

    load();
  }, []);

  const completedMatches = matches.filter((match) => match.status === 'Completed');

  if (isLoading) {
    return <section className="page-section"><p>Loading matches...</p></section>;
  }

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Summary</p>
          <h1>Match Summaries</h1>
          <p className="wireframe-copy">Review scorecards and results from completed matches.</p>
        </div>
      </div>
      {completedMatches.length === 0 && (
        <p className="status-banner warning-banner">No completed matches found. Finish a match to view its scorecard here.</p>
      )}
      <div className="match-grid">
        {completedMatches.map((match) => (
          <article key={match.matchId} className="match-card">
            <p className="match-card-eyebrow">Completed</p>
            <h2>{match.name || `Match ${match.matchId}`}</h2>
            <p><strong>Venue:</strong> {match.venue}</p>
            <p><strong>Date:</strong> {formatMatchDate(match.date)}</p>
            {match.matchType && <p><strong>Format:</strong> {match.matchType}</p>}
            {match.result && <p><strong>Result:</strong> {match.result}</p>}
            <Link className="secondary-button live-console-link" to={`/match-summary/${match.matchId}`}>
              View scorecard
            </Link>
          </article>
        ))}
      </div>
    </section>
  );
};

export default MatchSummariesList;
