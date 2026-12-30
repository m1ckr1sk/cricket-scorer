import React from 'react';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import App from './App';

function jsonResponse(body: unknown): Response {
  return {
    ok: true,
    json: async () => body
  } as Response;
}

beforeEach(() => {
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

    if (/\/(club|team|player)$/.test(url)) {
      return jsonResponse([]);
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

test('lets a scorer upload, preview, and import a Cricsheet JSON file', async () => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'scorer-token',
    username: 'scorer',
    role: 'scorer',
    expiresAtUtc: '2099-01-01T00:00:00Z'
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

test.each([
  ['over', 1, /long-match\.json is too large to import\. matches can be up to 5 mb\./i],
  ['at', 0, /loaded long-match\.json/i]
])('checks a Cricsheet file that is %s the size limit before it is sent', async (_, extraBytes, message) => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'scorer-token',
    username: 'scorer',
    role: 'scorer',
    expiresAtUtc: '2099-01-01T00:00:00Z'
  }));
  window.history.pushState({}, '', '/match-setup');
  render(<App />);
  await screen.findByRole('heading', { name: /match setup mvp/i });

  const match = { meta: { padding: '' }, info: { teams: ['Alpha XI', 'Beta XI'], dates: ['2026-05-08'] }, innings: [] };
  match.meta.padding = 'x'.repeat(5 * 1024 * 1024 - JSON.stringify(match).length + extraBytes);
  // Spacing does not count, because it is not sent.
  const file = new File([JSON.stringify(match, null, 2)], 'long-match.json', { type: 'application/json' });
  await userEvent.upload(screen.getByLabelText(/upload cricsheet json file/i), file);

  expect(await screen.findByText(message)).toBeInTheDocument();
});

test('shows a client-side error for non-json Cricsheet uploads', async () => {
  window.localStorage.setItem('cricket-scorer-auth', JSON.stringify({
    token: 'scorer-token',
    username: 'scorer',
    role: 'scorer',
    expiresAtUtc: '2099-01-01T00:00:00Z'
  }));
  window.history.pushState({}, '', '/match-setup');

  render(<App />);

  expect(await screen.findByRole('heading', { name: /match setup mvp/i })).toBeInTheDocument();

  const file = new File(['not json'], 'notes.txt', { type: 'text/plain' });
  // Browsers let people get past the file picker's .json filter.
  await userEvent.setup({ applyAccept: false }).upload(screen.getByLabelText(/upload cricsheet json file/i), file);

  expect(await screen.findByText(/please choose a cricsheet \.json file\./i)).toBeInTheDocument();
});
