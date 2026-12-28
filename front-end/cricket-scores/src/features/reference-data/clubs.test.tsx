import React from 'react';
import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import App from '../../App';
import { signInRejectedEvent } from '../../shared/api';
import { setStoredAuth } from '../../shared/auth';
import { parseNames } from './names';

type Item = { name: string; clubId: number; teamId?: number; playerId?: number };
type Request = { method: string; path: string; body?: Record<string, unknown> };

let store: Record<'club' | 'team' | 'player', Item[]>;
let requests: Request[];
let refusal: { method: string; message: string } | null;

const reply = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body }) as Response;

// Answers in the same format as the API, including its lower-case first letters.
const answer = ({ method, path, body }: Request): Response => {
  if (path === 'health') {
    return reply({ status: 'Healthy' });
  }
  if (path === 'player/bulk') {
    const playerIds = (body!.names as string[]).map((name) => {
      const playerId = 100 + store.player.length;
      store.player.push({ playerId, name, clubId: body!.clubId as number });
      return playerId;
    });
    return reply({ playerIds });
  }

  const [kind, id] = path.split('/') as ['club' | 'team' | 'player', string | undefined];
  const idName = `${kind}Id` as 'clubId' | 'teamId' | 'playerId';
  if (!store[kind]) {
    return reply([]);
  }
  if (method === 'GET') {
    return reply([...store[kind]]);
  }
  if (method === 'POST') {
    const newId = 100 + store[kind].length;
    store[kind].push({ ...body, [idName]: newId } as Item);
    return reply({ [idName]: newId });
  }
  if (method === 'PUT') {
    store[kind] = store[kind].map((item) => item[idName] === Number(id) ? { ...item, name: body!.name as string } : item);
  } else {
    store[kind] = store[kind].filter((item) => item[idName] !== Number(id));
  }
  return reply({ message: 'done' });
};

beforeEach(() => {
  window.localStorage.clear();
  window.confirm = vi.fn(() => true);
  requests = [];
  refusal = null;
  store = {
    club: [{ clubId: 1, name: 'Loperwood CC' }, { clubId: 2, name: 'Other CC' }],
    team: [{ teamId: 1, name: 'Loperwood Park', clubId: 1 }],
    player: [{ playerId: 1, name: 'Terry', clubId: 1 }, { playerId: 2, name: 'Someone Else', clubId: 2 }]
  };

  global.fetch = vi.fn().mockImplementation(async (input: string, init?: RequestInit) => {
    const request = {
      method: init?.method ?? 'GET',
      path: input.replace('/api/', ''),
      body: init?.body ? JSON.parse(init.body as string) : undefined
    };
    if (request.method !== 'GET') {
      requests.push(request);
    }
    return refusal?.method === request.method ? reply({ message: refusal.message }, 400) : answer(request);
  });
});

afterEach(() => vi.restoreAllMocks());

const open = async (path: string, role?: 'admin' | 'scorer') => {
  if (role) {
    setStoredAuth({ token: 't', username: role, role, expiresAtUtc: '2099-01-01T00:00:00Z' });
  }
  window.history.pushState({}, '', path);
  render(<App />);
  await screen.findByRole('heading', { level: 1 });
};

const teams = () => screen.getByRole('region', { name: 'Teams' });
const players = () => screen.getByRole('region', { name: 'Players' });
const namesIn = (region: HTMLElement) => within(region).queryAllByRole('listitem').map((item) => item.querySelector('span')?.textContent);

test('goes from a new club to a team and a full squad without leaving its page', async () => {
  await open('/clubs', 'scorer');
  await screen.findByRole('link', { name: /loperwood cc/i });

  await userEvent.type(screen.getByLabelText('New club'), 'Hambledon{Enter}');

  expect(await screen.findByRole('heading', { level: 1, name: 'Hambledon' })).toBeInTheDocument();
  expect(window.location.pathname).toBe('/clubs/102');
  expect(screen.queryByRole('link', { name: 'Set up a match' })).not.toBeInTheDocument();

  await userEvent.type(screen.getByLabelText('New team'), '1st XI{Enter}');
  expect(await screen.findByText('1st XI added.')).toBeInTheDocument();
  expect(namesIn(teams())).toEqual(['1st XI']);
  expect(screen.getByLabelText('New team')).toHaveValue('');
  expect(screen.getByLabelText('New team')).toHaveFocus();

  await userEvent.click(screen.getByLabelText('New players'));
  await userEvent.paste('1. Alex Smith\n2) Sam  Jones\n\n- Jo Brown');
  await userEvent.click(screen.getByRole('button', { name: 'Add players' }));

  expect(await screen.findByText('3 players added.')).toBeInTheDocument();
  expect(namesIn(players())).toEqual(['Alex Smith', 'Sam Jones', 'Jo Brown']);
  expect(requests.at(-1)).toEqual({ method: 'POST', path: 'player/bulk', body: { clubId: 102, names: ['Alex Smith', 'Sam Jones', 'Jo Brown'] } });
  expect(screen.getByRole('link', { name: 'Set up a match' })).toHaveAttribute('href', '/match-setup');
});

test('does not add names that are already there', async () => {
  await open('/clubs/1', 'scorer');
  await screen.findByText('Terry');
  const box = screen.getByLabelText('New players');

  await userEvent.type(box, 'terry');
  await userEvent.click(screen.getByRole('button', { name: 'Add players' }));
  expect(await screen.findByText(/terry is already in this club\. if this is someone else/i)).toBeInTheDocument();
  expect(box).toHaveValue('terry');
  expect(requests).toEqual([]);

  await userEvent.type(box, '\nAlex\nalex');
  await userEvent.click(screen.getByRole('button', { name: 'Add players' }));
  expect(await screen.findByText('Alex added. Skipped because the name is already there: terry, alex.')).toBeInTheDocument();
  expect(namesIn(players())).toEqual(['Terry', 'Alex']);

  await userEvent.type(screen.getByLabelText('New team'), 'loperwood park{Enter}');
  expect(await screen.findByText('This club already has a team called loperwood park.')).toBeInTheDocument();
});

test('renames in place, and Escape cancels', async () => {
  await open('/clubs/1', 'scorer');
  await userEvent.click(await screen.findByRole('button', { name: 'Rename player Terry' }));
  await userEvent.keyboard('Nobody{Escape}');
  expect(screen.getByText('Terry')).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Rename player Terry' })).toHaveFocus();
  expect(requests).toEqual([]);

  await userEvent.click(screen.getByRole('button', { name: 'Rename player Terry' }));
  await userEvent.keyboard('Terry Brown{Enter}');
  expect(await screen.findByText('Terry Brown')).toBeInTheDocument();

  await userEvent.click(screen.getByRole('button', { name: 'Rename club Loperwood CC' }));
  await userEvent.keyboard('Loperwood{Enter}');
  expect(await screen.findByRole('heading', { level: 1, name: 'Loperwood' })).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /delete/i })).not.toBeInTheDocument();
});

test('lets admins delete, and shows why when it is refused', async () => {
  await open('/clubs/1', 'admin');
  refusal = { method: 'DELETE', message: 'This club still has teams or players. Delete those first.' };
  await userEvent.click(await screen.findByRole('button', { name: 'Delete club Loperwood CC' }));
  expect(await screen.findByRole('alert')).toHaveTextContent('This club still has teams or players. Delete those first.');

  refusal = null;
  await userEvent.click(screen.getByRole('button', { name: 'Delete player Terry' }));
  expect(await within(players()).findByText('No players yet.')).toBeInTheDocument();

  await userEvent.click(screen.getByRole('button', { name: 'Delete club Loperwood CC' }));
  expect(await screen.findByRole('heading', { level: 1, name: 'Clubs' })).toBeInTheDocument();
  expect(await screen.findByRole('link', { name: /other cc/i })).toBeInTheDocument();
  expect(screen.queryByRole('link', { name: /loperwood cc/i })).not.toBeInTheDocument();
});

test('keeps typed names when saving fails or the sign-in runs out', async () => {
  await open('/clubs/1', 'scorer');
  await screen.findByText('Terry');
  refusal = { method: 'POST', message: 'Something went wrong' };
  await userEvent.type(screen.getByLabelText('New players'), 'Alex');
  await userEvent.click(screen.getByRole('button', { name: 'Add players' }));
  expect(await screen.findByText('Something went wrong')).toBeInTheDocument();
  expect(screen.getByLabelText('New players')).toHaveValue('Alex');

  act(() => { window.dispatchEvent(new Event(signInRejectedEvent)); });
  expect(screen.queryByLabelText('New players')).not.toBeInTheDocument();

  refusal = null;
  vi.mocked(global.fetch).mockResolvedValueOnce(reply({ token: 't2', username: 'scorer', role: 'scorer', expiresAtUtc: '2099-01-01T00:00:00Z' }));
  await userEvent.type(screen.getByLabelText('Username'), 'scorer');
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
  expect(await screen.findByLabelText('New players')).toHaveValue('Alex');
});

test('visitors can look but not change anything, and old team links still work', async () => {
  await open('/clubs/1/teams/1');

  expect(await screen.findByRole('heading', { level: 1, name: 'Loperwood CC' })).toBeInTheDocument();
  expect(namesIn(teams())).toEqual(['Loperwood Park']);
  expect(namesIn(players())).toEqual(['Terry']);
  expect(screen.queryByRole('textbox', { name: /new/i })).not.toBeInTheDocument();
  expect(screen.queryByRole('button', { name: /add|rename|delete/i })).not.toBeInTheDocument();
  expect(screen.getByText('Sign in as an admin or scorer to make changes.')).toBeInTheDocument();
});

test('says when a club does not exist', async () => {
  await open('/clubs/99');
  expect(await screen.findByRole('heading', { name: 'Club not found' })).toBeInTheDocument();
});

test('reads names from numbered, bulleted and Windows-style lists', () => {
  expect(parseNames(' 11. A B\r\n* C\n• D\n\n  E  F ')).toEqual(['A B', 'C', 'D', 'E F']);
});
