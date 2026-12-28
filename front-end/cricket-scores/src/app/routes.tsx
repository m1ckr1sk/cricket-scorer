import React from 'react';
import { Navigate, Route, Routes } from 'react-router-dom';
import LiveScores from '../features/live-scoring/LiveScores';
import LiveScoringDashboard from '../features/live-scoring/LiveScoringDashboard';
import MatchSummariesList from '../features/live-scoring/MatchSummariesList';
import MatchSummaryPage from '../features/live-scoring/MatchSummaryPage';
import MatchSetup from '../features/match-setup/MatchSetup';
import ClubPage from '../features/reference-data/ClubPage';
import ClubsPage from '../features/reference-data/ClubsPage';
import PlayerStatsPage from '../features/analytics/PlayerStatsPage';
import { AuthSession } from '../shared/auth';

const AppRoutes: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  return (
    <Routes>
      <Route path="/match-setup" element={<MatchSetup authSession={authSession} />} />
      <Route path="/clubs" element={<ClubsPage authSession={authSession} />} />
      <Route path="/clubs/:clubId" element={<ClubPage authSession={authSession} />} />
      {/* Old links to a team open its club. */}
      <Route path="/clubs/:clubId/teams/:teamId" element={<ClubPage authSession={authSession} />} />
      <Route path="/edit-clubs" element={<Navigate to="/clubs" replace />} />
      <Route path="/edit-teams" element={<Navigate to="/clubs" replace />} />
      <Route path="/edit-players" element={<Navigate to="/clubs" replace />} />
      <Route path="/live-scoring/:matchId" element={<LiveScoringDashboard authSession={authSession} />} />
      <Route path="/match-summary/:matchId" element={<MatchSummaryPage />} />
      <Route path="/match-summaries" element={<MatchSummariesList />} />
      <Route path="/analytics" element={<PlayerStatsPage />} />
      <Route path="/" element={<LiveScores />} />
    </Routes>
  );
};

export default AppRoutes;
