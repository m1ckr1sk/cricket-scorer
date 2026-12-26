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

  let matches = [
    {
      matchId: 1,
      venue: 'Lords',
      date: '2026-05-02',
      result: 'In progress'
    }
  ];

  window.localStorage.clear();
  window.history.pushState({}, '', '/');
  window.confirm = vi.fn(() => true);

  global.fetch = vi.fn().mockImplementation(async (input: RequestInfo | URL, init?: RequestInit) => {
    const url = input.toString();
    const method = (init?.method ?? 'GET').toUpperCase();
    const body = init?.body ? JSON.parse(init.body.toString()) : {};

    if (url.endsWith('/health')) {
      return jsonResponse({ status: 'Healthy' });
    }

    if (url.endsWith('/match')) {
      return jsonResponse(matches);
    }

    if (url.endsWith('/match/cricsheet') && method === 'POST') {
      const homeTeam = body.info?.teams?.[0] ?? 'Home Team';
      const awayTeam = body.info?.teams?.[1] ?? 'Away Team';
      const eventName = body.info?.event?.name;
      const nextMatch = {
        matchId: matches.length + 1,
        name: eventName ? `${homeTeam} vs ${awayTeam} - ${eventName}` : `${homeTeam} vs ${awayTeam}`,
        venue: body.info?.venue ?? 'Imported venue',
        date: body.info?.dates?.[0] ?? '2026-05-02',
        result: body.info?.outcome?.winner ? `${body.info.outcome.winner} won` : 'Imported'
      };

      matches = [...matches, nextMatch];
      return jsonResponse({ matchId: nextMatch.matchId });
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
  vi.resetAllMocks();
});

test('renders the updated navigation and live scores page', async () => {
  render(<App />);

  expect(await screen.findByRole('heading', { name: /live cricket matches/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /setup/i })).toBeInTheDocument();
  expect(screen.getByRole('link', { name: /^clubs$/i })).toBeInTheDocument();
  expect(screen.queryByRole('link', { name: /^teams$/i })).not.toBeInTheDocument();
  expect(screen.queryByRole('link', { name: /^players$/i })).not.toBeInTheDocument();
  expect(screen.getByRole('link', { name: 'Scoring' })).toBeInTheDocument();
  expect(screen.getByRole('button', { name: /sign in/i })).toBeInTheDocument();
  await waitFor(() => expect(global.fetch).toHaveBeenCalledWith('/api/match', expect.any(Object)));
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

test('lets a scorer upload, preview, and import a Cricsheet JSON file', async () => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'scorer-token',
    username: 'scorer',
    role: 'scorer',
    expiresAtUtc: '2026-05-02T10:00:00Z'
  }));
  window.history.pushState({}, '', '/match-setup');

  render(<App />);

  expect(await screen.findByRole('heading', { name: /match setup mvp/i })).toBeInTheDocument();

  const file = new File([JSON.stringify({
    meta: {
      data_version: '1.1.0',
      created: '2026-05-01',
      revision: 1
    },
    info: {
      balls_per_over: 6,
      dates: ['2026-05-01'],
      venue: 'Southampton',
      teams: ['Loperwood Park', 'Visitors XI'],
      match_type: 'T20',
      gender: 'male',
      season: '2026',
      team_type: 'club',
      toss: {
        winner: 'Loperwood Park',
        decision: 'bat'
      },
      outcome: {
        winner: 'Loperwood Park',
        by: {
          runs: 12
        }
      },
      event: {
        name: 'Friendly'
      },
      registry: {
        people: {
          Terry: '00000000-0000-0000-0000-000000000001',
          Jordan: '00000000-0000-0000-0000-000000000002',
          Alex: '00000000-0000-0000-0000-000000000003',
          Sam: '00000000-0000-0000-0000-000000000004'
        }
      },
      players: {
        'Loperwood Park': ['Terry', 'Jordan'],
        'Visitors XI': ['Alex', 'Sam']
      }
    },
    innings: [
      {
        team: 'Loperwood Park',
        overs: [
          {
            over: 0,
            deliveries: [
              {
                batter: 'Terry',
                bowler: 'Alex',
                non_striker: 'Jordan',
                runs: {
                  batter: 1,
                  extras: 0,
                  total: 1
                },
                wickets: []
              }
            ]
          }
        ]
      }
    ]
  })], 'friendly.json', { type: 'application/json' });

  await userEvent.upload(screen.getByLabelText(/upload cricsheet json file/i), file);

  expect(await screen.findByRole('heading', { name: /preview before import/i })).toBeInTheDocument();
  expect(screen.queryByRole('heading', { name: /create match setup/i })).not.toBeInTheDocument();
  expect(screen.queryByRole('heading', { name: /readiness/i })).not.toBeInTheDocument();
  expect(screen.getAllByText(/friendly\.json/i).length).toBeGreaterThan(0);
  expect(screen.getByText(/loperwood park vs visitors xi - friendly/i)).toBeInTheDocument();

  await userEvent.click(screen.getByRole('button', { name: /import cricsheet match/i }));

  await waitFor(() => expect(global.fetch).toHaveBeenCalledWith('/api/match/cricsheet', expect.any(Object)));
  expect(await screen.findByText(/imported friendly\.json as match 2\./i)).toBeInTheDocument();
});

test('does not show completed matches on the live scores page', async () => {
  global.fetch = vi.fn().mockImplementation(async (input: RequestInfo | URL) => ({
    ok: true,
    json: async () => input.toString().endsWith('/health') ? { status: 'Healthy' } : [
      { matchId: 1, venue: 'Lords', date: '2026-05-02', result: 'In progress' },
      { matchId: 2, name: 'Finished Match', venue: 'The Oval', date: '2026-05-01', status: 'Completed', result: 'Home won' }
    ]
  } as Response));

  render(<App />);

  expect(await screen.findByRole('heading', { name: /live cricket matches/i })).toBeInTheDocument();
  expect(await screen.findByText(/match 1/i)).toBeInTheDocument();
  expect(screen.queryByText(/finished match/i)).not.toBeInTheDocument();
});

test('shows empty state when all matches are completed', async () => {
  global.fetch = vi.fn().mockImplementation(async (input: RequestInfo | URL) => ({
    ok: true,
    json: async () => input.toString().endsWith('/health') ? { status: 'Healthy' } : [
      { matchId: 1, name: 'Old Match', venue: 'Lords', date: '2026-05-01', status: 'Completed', result: 'Away won' }
    ]
  } as Response));

  render(<App />);

  expect(await screen.findByRole('heading', { name: /live cricket matches/i })).toBeInTheDocument();
  expect(await screen.findByText(/no matches available for live scoring/i)).toBeInTheDocument();
  expect(screen.queryByText(/old match/i)).not.toBeInTheDocument();
});

test('shows a client-side error for non-json Cricsheet uploads', async () => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'scorer-token',
    username: 'scorer',
    role: 'scorer',
    expiresAtUtc: '2026-05-02T10:00:00Z'
  }));
  window.history.pushState({}, '', '/match-setup');

  render(<App />);

  expect(await screen.findByRole('heading', { name: /match setup mvp/i })).toBeInTheDocument();

  const file = new File(['not json'], 'notes.txt', { type: 'text/plain' });
  // Browsers let people get past the file picker's .json filter.
  await userEvent.setup({ applyAccept: false }).upload(screen.getByLabelText(/upload cricsheet json file/i), file);

  expect(await screen.findByText(/please choose a cricsheet \.json file\./i)).toBeInTheDocument();
});
