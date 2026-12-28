import React from 'react';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import MatchSetup from './MatchSetup';
import { apiRequest } from '../../shared/api';

vi.mock('../../shared/api', () => ({ apiRequest: vi.fn() }));
const mockApiRequest = vi.mocked(apiRequest);

const scorer = { token: 'token', username: 'scorer', role: 'scorer', expiresAtUtc: '2099-01-01T00:00:00Z' };
const match = {
  matchId: 42, name: 'Final', matchType: 'T20', oversPerInnings: 20, venue: 'Lords', date: '2026-08-01T00:00:00',
  startTime: '2026-08-01T12:00:00', homeTeamId: 1, awayTeamId: 2, tossWinnerTeamId: 1, tossDecision: 'Bat', status: 'Live'
};
const player = (playerId: number) => ({ playerId, isPlayingXi: true, isCaptain: true, isWicketKeeper: true });

const openMatch = async (isLocked: boolean) => {
  mockApiRequest.mockImplementation(async (path) => {
    switch (path) {
      case 'match': return [match];
      case 'team': return [{ teamId: 1, name: 'Home', clubId: 1 }, { teamId: 2, name: 'Away', clubId: 2 }];
      case 'player': return [{ playerId: 7, name: 'Alex', clubId: 1 }, { playerId: 8, name: 'Sam', clubId: 2 }];
      default: return {
        match, homeTeamSelections: [player(7)], awayTeamSelections: [player(8)], canStart: !isLocked, isLocked, validationErrors: []
      };
    }
  });
  render(<MemoryRouter><MatchSetup authSession={scorer} /></MemoryRouter>);
  await userEvent.click(await screen.findByRole('button', { name: /Final/ }));
  await screen.findByRole('heading', { name: 'Edit match setup' });
};

const lockedFields = [
  'Match type', 'Overs per innings', 'Players per side', 'Balls per over', "Men's or women's", 'Bowler over limit (optional)',
  'Wide runs value', 'No-ball runs value', 'Max balls per batter (optional)', 'Max runs per batter (optional)', 'Home team',
  'Away team', 'Toss winner', 'Toss decision', 'Re-bowl no-balls', 'Re-bowl wides', 'Last man standing'
];
const openFields = ['Match name', 'Venue', 'Ball type', 'Pitch condition', 'Weather preset', 'Match date', 'Start time'];

afterEach(() => vi.resetAllMocks());

test('once scoring starts, only the match details can be changed, and the page says why', async () => {
  await openMatch(true);

  expect(screen.getByText(/Scoring has started, so the teams, players, toss and rules are locked/)).toBeInTheDocument();
  lockedFields.forEach((label) => expect(screen.getByLabelText(label), label).toBeDisabled());
  openFields.forEach((label) => expect(screen.getByLabelText(label), label).toBeEnabled());
  [/Alex/, /Sam/].forEach((name) => expect(screen.getByRole('checkbox', { name })).toBeDisabled());
  ['Captain', 'Wicket keeper'].forEach((label) => screen.getAllByLabelText(label).forEach((field) => expect(field).toBeDisabled()));
  expect(screen.queryByRole('heading', { name: 'Readiness' })).not.toBeInTheDocument();

  await userEvent.click(screen.getByRole('button', { name: 'Update Setup' }));
  expect(await screen.findByText('Match details saved.')).toBeInTheDocument();

  await userEvent.click(screen.getByRole('button', { name: 'New Match' }));
  expect(screen.getByLabelText('Home team')).toBeEnabled();
});

test('before scoring starts, everything can be changed', async () => {
  await openMatch(false);

  [...lockedFields, ...openFields].forEach((label) => expect(screen.getByLabelText(label), label).toBeEnabled());
  expect(screen.queryByText(/Scoring has started/)).not.toBeInTheDocument();
  expect(screen.getByRole('link', { name: 'Start Match' })).toBeInTheDocument();
});
