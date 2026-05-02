import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import App from './App';

beforeEach(() => {
  window.localStorage.clear();
  window.history.pushState({}, '', '/');
  global.fetch = jest.fn().mockImplementation(async (input: RequestInfo | URL) => {
    const url = input.toString();

    if (url.endsWith('/match')) {
      return {
        ok: true,
        json: async () => [
          {
            matchId: 1,
            venue: 'Lords',
            date: '2026-05-02',
            result: 'In progress'
          }
        ]
      } as Response;
    }

    if (url.endsWith('/club')) {
      return {
        ok: true,
        json: async () => [
          {
            clubId: 1,
            name: 'Loperwood CC'
          }
        ]
      } as Response;
    }

    if (url.endsWith('/team')) {
      return {
        ok: true,
        json: async () => [
          {
            teamId: 1,
            name: 'Loperwood Park',
            clubId: 1,
            clubName: 'Loperwood CC'
          }
        ]
      } as Response;
    }

    if (url.endsWith('/player')) {
      return {
        ok: true,
        json: async () => [
          {
            playerId: 1,
            name: 'Terry',
            clubId: 1,
            clubName: 'Loperwood CC'
          }
        ]
      } as Response;
    }

    return {
      ok: true,
      json: async () => ({})
    } as Response;
  });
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

test('hides club mutation controls when signed out', async () => {
  window.history.pushState({}, '', '/edit-clubs');

  render(<App />);

  expect(await screen.findByRole('heading', { level: 1, name: /clubs/i })).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /^save$/i })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /delete/i })).not.toBeInTheDocument();
  expect(screen.getByText(/sign in as an admin or scorer to add clubs/i)).toBeInTheDocument();
});

test('shows write controls but hides delete controls for scorer role', async () => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'test-token',
    username: 'scorer',
    role: 'scorer',
    expiresAtUtc: '2026-05-02T10:00:00Z'
  }));
  window.history.pushState({}, '', '/edit-teams');

  render(<App />);

  expect(await screen.findByRole('heading', { level: 1, name: /teams/i })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /^save$/i })).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /delete/i })).not.toBeInTheDocument();
});
