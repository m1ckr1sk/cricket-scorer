import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import App from './App';

beforeEach(() => {
  window.localStorage.clear();
  global.fetch = jest.fn().mockResolvedValue({
    ok: true,
    json: async () => [
      {
        matchId: 1,
        venue: 'Lords',
        date: '2026-05-02',
        result: 'In progress'
      }
    ]
  } as Response);
});

afterEach(() => {
  jest.resetAllMocks();
});

test('renders the main navigation and live scores page', async () => {
  render(<App />);

  expect(await screen.findByRole('heading', { name: /live cricket matches/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /setup/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /clubs/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /teams/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /players/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /scoring/i })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /sign in/i })).toBeInTheDocument();
  await waitFor(() => expect(global.fetch).toHaveBeenCalledWith('http://localhost:4000/match', expect.any(Object)));
  expect(await screen.findByText(/match 1/i)).toBeInTheDocument();
  expect(screen.getByText(/lords/i)).toBeInTheDocument();
});
