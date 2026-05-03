import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import App from './App';

type MockClub = {
  clubId: number;
  name: string;
};

type MockTeam = {
  teamId: number;
  name: string;
  clubId: number;
  clubName?: string;
};

type MockPlayer = {
  playerId: number;
  name: string;
  clubId: number;
  clubName?: string;
};

function jsonResponse(body: unknown): Response {
  return {
    ok: true,
    json: async () => body
  } as Response;
}

beforeEach(() => {
  let clubs: MockClub[] = [
    {
      clubId: 1,
      name: 'Loperwood CC'
    }
  ];

  let teams: MockTeam[] = [
    {
      teamId: 1,
      name: 'Loperwood Park',
      clubId: 1,
      clubName: 'Loperwood CC'
    }
  ];

  let players: MockPlayer[] = [
    {
      playerId: 1,
      name: 'Terry',
      clubId: 1,
      clubName: 'Loperwood CC'
    }
  ];

  const matches = [
    {
      matchId: 1,
      venue: 'Lords',
      date: '2026-05-02',
      result: 'In progress'
    }
  ];

  window.localStorage.clear();
  window.history.pushState({}, '', '/');
  window.confirm = jest.fn(() => true);

  global.fetch = jest.fn().mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = input.toString();
    const method = (init?.method ?? 'GET').toUpperCase();
    const body = init?.body ? JSON.parse(init.body.toString()) : {};

    if (url.endsWith('/match')) {
      return jsonResponse(matches);
    }

    if (url.endsWith('/club')) {
      if (method === 'GET') {
        return jsonResponse(clubs);
      }

      if (method === 'POST') {
        const nextClub = {
          clubId: clubs.length + 1,
          name: body.name
        };

        clubs = [...clubs, nextClub];
        return jsonResponse({ ClubId: nextClub.clubId });
      }
    }

    const clubMatch = url.match(/\/club\/(\d+)$/);
    if (clubMatch) {
      const clubId = Number(clubMatch[1]);

      if (method === 'PUT') {
        clubs = clubs.map((club) => club.clubId === clubId ? { ...club, name: body.name } : club);
        teams = teams.map((team) => team.clubId === clubId ? { ...team, clubName: body.name } : team);
        players = players.map((player) => player.clubId === clubId ? { ...player, clubName: body.name } : player);
        return jsonResponse({ message: 'club updated' });
      }

      if (method === 'DELETE') {
        clubs = clubs.filter((club) => club.clubId !== clubId);
        teams = teams.filter((team) => team.clubId !== clubId);
        players = players.filter((player) => player.clubId !== clubId);
        return jsonResponse({ message: 'club deleted' });
      }
    }

    if (url.endsWith('/team')) {
      if (method === 'GET') {
        return jsonResponse(teams);
      }

      if (method === 'POST') {
        const clubName = clubs.find((club) => club.clubId === body.clubId)?.name;
        const nextTeam = {
          teamId: teams.length + 1,
          name: body.name,
          clubId: body.clubId,
          clubName
        };

        teams = [...teams, nextTeam];
        return jsonResponse({ TeamId: nextTeam.teamId });
      }
    }

    const teamMatch = url.match(/\/team\/(\d+)$/);
    if (teamMatch) {
      const teamId = Number(teamMatch[1]);

      if (method === 'PUT') {
        teams = teams.map((team) => team.teamId === teamId ? { ...team, name: body.name ?? team.name } : team);
        return jsonResponse({ message: 'team updated' });
      }

      if (method === 'DELETE') {
        teams = teams.filter((team) => team.teamId !== teamId);
        return jsonResponse({ message: 'team deleted' });
      }
    }

    if (url.endsWith('/player')) {
      if (method === 'GET') {
        return jsonResponse(players);
      }

      if (method === 'POST') {
        const clubName = clubs.find((club) => club.clubId === body.clubId)?.name;
        const nextPlayer = {
          playerId: players.length + 1,
          name: body.name,
          clubId: body.clubId,
          clubName
        };

        players = [...players, nextPlayer];
        return jsonResponse({ PlayerId: nextPlayer.playerId });
      }
    }

    const playerMatch = url.match(/\/player\/(\d+)$/);
    if (playerMatch) {
      const playerId = Number(playerMatch[1]);

      if (method === 'PUT') {
        players = players.map((player) => player.playerId === playerId ? { ...player, name: body.name ?? player.name } : player);
        return jsonResponse({ message: 'player updated' });
      }

      if (method === 'DELETE') {
        players = players.filter((player) => player.playerId !== playerId);
        return jsonResponse({ message: 'player deleted' });
      }
    }

    return jsonResponse({});
  });
});

afterEach(() => {
  jest.resetAllMocks();
});

test('renders the updated navigation and live scores page', async () => {
  render(<App />);

  expect(await screen.findByRole('heading', { name: /live cricket matches/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /setup/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /^clubs$/i })).toBeInTheDocument();
  expect(screen.queryByRole('link', { name: /^teams$/i })).not.toBeInTheDocument();
  expect(screen.queryByRole('link', { name: /^players$/i })).not.toBeInTheDocument();
  expect(screen.getByRole('link', { name: /scoring/i })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /sign in/i })).toBeInTheDocument();
  await waitFor(() => expect(global.fetch).toHaveBeenCalledWith('http://localhost:4000/match', expect.any(Object)));
  expect(await screen.findByText(/match 1/i)).toBeInTheDocument();
  expect(screen.getByText(/lords/i)).toBeInTheDocument();
});

test('shows the club hierarchy in read-only mode when signed out', async () => {
  window.history.pushState({}, '', '/clubs/1/teams/1');

  render(<App />);

  expect(await screen.findByRole('heading', { level: 1, name: /clubs/i })).toBeInTheDocument();
  expect(await screen.findByRole('heading', { name: /players available to loperwood park/i })).toBeInTheDocument();
  expect(screen.getAllByText(/loperwood cc/i).length).toBeGreaterThan(0);
  expect(screen.queryByRole('button', { name: /create team/i })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /create player/i })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /delete/i })).not.toBeInTheDocument();
  expect(screen.getByText(/sign in as an admin or scorer to add clubs/i)).toBeInTheDocument();
});

test('lets a scorer manage teams and players within the selected club context', async () => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'test-token',
    username: 'scorer',
    role: 'scorer',
    expiresAtUtc: '2026-05-02T10:00:00Z'
  }));
  window.history.pushState({}, '', '/clubs/1/teams/1');

  render(<App />);

  expect(await screen.findByRole('heading', { name: /players available to loperwood park/i })).toBeInTheDocument();

  await userEvent.clear(screen.getByLabelText(/team name for loperwood park/i));
  await userEvent.type(screen.getByLabelText(/team name for loperwood park/i), 'Loperwood First XI');
  await userEvent.click(screen.getByRole('button', { name: /save team/i }));
  expect(await screen.findByText(/team updated\./i)).toBeInTheDocument();
  expect(screen.getByDisplayValue('Loperwood First XI')).toBeInTheDocument();

  await userEvent.clear(screen.getByLabelText(/player name for terry/i));
  await userEvent.type(screen.getByLabelText(/player name for terry/i), 'Terry Brown');
  await userEvent.click(screen.getByRole('button', { name: /save player/i }));
  expect(await screen.findByText(/player updated\./i)).toBeInTheDocument();
  expect(screen.getByDisplayValue('Terry Brown')).toBeInTheDocument();

  await userEvent.type(screen.getByLabelText(/add team to this club/i), 'Loperwood Sunday XI');
  await userEvent.click(screen.getByRole('button', { name: /create team/i }));
  expect(await screen.findByText(/team created\./i)).toBeInTheDocument();
  expect(await screen.findByDisplayValue('Loperwood Sunday XI')).toBeInTheDocument();

  await userEvent.type(screen.getByLabelText(/add player for this club/i), 'Jordan');
  await userEvent.click(screen.getByRole('button', { name: /create player/i }));
  expect(await screen.findByText(/player created\./i)).toBeInTheDocument();
  expect(screen.getByDisplayValue('Jordan')).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /delete/i })).not.toBeInTheDocument();
});

test('shows delete controls for admins inside the club hierarchy', async () => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'admin-token',
    username: 'admin',
    role: 'admin',
    expiresAtUtc: '2026-05-02T10:00:00Z'
  }));
  window.history.pushState({}, '', '/clubs/1/teams/1');

  render(<App />);

  expect(await screen.findByRole('heading', { name: /players available to loperwood park/i })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /delete club/i })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /delete team/i })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /delete player/i })).toBeInTheDocument();
});
