import React from 'react';
import { render, screen } from '@testing-library/react';
import PlayerStatsPage from './PlayerStatsPage';

const mockStats = (stats: object) => {
  global.fetch = jest.fn().mockResolvedValue({
    ok: true,
    status: 200,
    headers: { get: () => 'application/json' },
    json: async () => stats,
    text: async () => JSON.stringify(stats)
  } as unknown as Response);
};

test('names the matches missing from the figures', async () => {
  mockStats({ batting: [], bowling: [], skippedMatches: [{ matchId: 4, name: 'Cup Final' }, { matchId: 7, name: '' }] });
  render(<PlayerStatsPage />);

  expect(await screen.findByRole('status')).toHaveTextContent('Some matches could not be read: Cup Final, Match 7.');
});

test('shows no warning when every match was read', async () => {
  mockStats({ batting: [], bowling: [], skippedMatches: [] });
  render(<PlayerStatsPage />);

  expect(await screen.findByText(/no batting data available/i)).toBeInTheDocument();
  expect(screen.queryByRole('status')).not.toBeInTheDocument();
});
