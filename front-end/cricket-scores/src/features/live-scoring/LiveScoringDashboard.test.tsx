import React from 'react';
import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import LiveScoringDashboard from './LiveScoringDashboard';
import { apiRequest } from '../../shared/api';
import { LiveScoreResponse } from './types';

jest.mock('../../shared/api', () => ({
  apiRequest: jest.fn()
}));

const mockApiRequest = apiRequest as jest.MockedFunction<typeof apiRequest>;

const liveScoreResponse: LiveScoreResponse = {
  match: {
    matchId: 42,
    venue: 'Lords',
    date: '2026-06-01'
  },
  homeTeamName: 'Home XI',
  awayTeamName: 'Away XI',
  canStartInnings: false,
  canStartNextInnings: false,
  canUndo: false,
  innings: [],
  availableBatters: [],
  availableBowlers: [],
  currentInnings: {
    inningsId: 7,
    inningsNumber: 1,
    battingTeamName: 'Home XI',
    bowlingTeamName: 'Away XI',
    runs: 12,
    wickets: 1,
    overs: '2.0',
    extras: 2,
    isComplete: false,
    currentRunRate: 6,
    requiresBowlerSelection: false,
    legalBallsInCurrentOver: 0,
    battingScorecard: [],
    bowlingScorecard: [],
    fallOfWickets: [],
    recentDeliveries: []
  }
};

describe('LiveScoringDashboard scorebook symbols', () => {
  beforeEach(() => {
    mockApiRequest.mockResolvedValue(liveScoreResponse);
  });

  afterEach(() => {
    jest.resetAllMocks();
  });

  test('renders scorebook symbols on delivery buttons', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Wide' })).toHaveTextContent('✕');
    expect(screen.getByRole('button', { name: 'No ball' })).toHaveTextContent('○');
    expect(screen.getByRole('button', { name: 'Bye' })).toHaveTextContent('△');
    expect(screen.getByRole('button', { name: 'Leg bye' })).toHaveTextContent('▽');
    expect(screen.getByRole('button', { name: 'Dot ball' })).toHaveTextContent('•');
    expect(screen.getByRole('button', { name: 'Wicket' })).toHaveTextContent('W');
  });

  test('adds scorebook tooltips for symbol buttons', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('button', { name: 'Wide' })).toHaveAttribute('title', 'Wide (✕)');
    expect(screen.getByRole('button', { name: 'No ball' })).toHaveAttribute('title', 'No ball (○)');
    expect(screen.getByRole('button', { name: 'Bye' })).toHaveAttribute('title', 'Bye (△)');
    expect(screen.getByRole('button', { name: 'Leg bye' })).toHaveAttribute('title', 'Leg bye (▽)');
    expect(screen.getByRole('button', { name: 'Dot ball' })).toHaveAttribute('title', 'Dot ball (•)');
    expect(screen.getByRole('button', { name: 'Wicket' })).toHaveAttribute('title', 'Wicket (W)');
  });
});
