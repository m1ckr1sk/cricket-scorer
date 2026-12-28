import React from 'react';
import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import App from '../../App';
import { apiRequest } from '../api';
import { AuthSession, authStorageKey, getStoredAuth, setStoredAuth } from './index';

const hour = 60 * 60 * 1000;
const expiredNotice = /your sign-in has expired\. sign in again/i;

const session = (token: string, expiresIn = 8 * hour): AuthSession => ({
  token, username: 'scorer', role: 'scorer', expiresAtUtc: new Date(Date.now() + expiresIn).toISOString()
});

const batter = (playerId: number, isOnStrike: boolean) => ({
  playerId, playerName: `Batter ${playerId}`, runs: 0, balls: 0, fours: 0, sixes: 0, strikeRate: 0, isOnStrike, isOut: false
});

const liveMatch = {
  match: { matchId: 42, venue: 'Lords', date: '2026-06-01', status: 'Live' },
  homeTeamName: 'Home XI', awayTeamName: 'Away XI',
  canStartInnings: false, canStartNextInnings: false, canUndo: false,
  innings: [], availableBatters: [], availableBowlers: [{ playerId: 10, playerName: 'A. Bowler' }],
  currentInnings: {
    inningsId: 7, inningsNumber: 1, battingTeamName: 'Home XI', bowlingTeamName: 'Away XI',
    runs: 12, wickets: 1, overs: '2.1', extras: 2, isComplete: false, currentRunRate: 6,
    requiresBowlerSelection: false, legalBallsInCurrentOver: 1,
    striker: batter(1, true), nonStriker: batter(2, false),
    currentBowler: { playerId: 10, playerName: 'A. Bowler', overs: '0.1', maidens: 0, runsConceded: 0, wickets: 0, economy: 0, isCurrent: true },
    battingScorecard: [], bowlingScorecard: [], fallOfWickets: [], recentDeliveries: []
  }
};

const reply = (body: unknown, status = 200) => ({ ok: status < 400, status, json: async () => body }) as Response;
let acceptedToken: string;
let recordedDeliveries: { eventType: string; runs: number }[];

beforeEach(() => {
  window.localStorage.clear();
  acceptedToken = 'first';
  recordedDeliveries = [];

  global.fetch = vi.fn().mockImplementation(async (input: string, init?: RequestInit) => {
    if (input.endsWith('/health')) {
      return reply({ status: 'Healthy' });
    }
    if (input.endsWith('/auth/login')) {
      acceptedToken = 'second';
      return reply(session('second'));
    }
    if (input.endsWith('/live')) {
      return reply(liveMatch);
    }
    if (input.endsWith('/live/delivery')) {
      if (new Headers(init?.headers).get('Authorization') !== `Bearer ${acceptedToken}`) {
        return reply(null, 401);
      }
      recordedDeliveries.push(JSON.parse(init!.body as string));
      return reply(liveMatch);
    }
    return init?.method === 'POST' ? reply(null, 401) : reply([]);
  });
});

afterEach(() => {
  vi.useRealTimers();
  vi.restoreAllMocks();
});

const openLiveScoring = async () => {
  window.history.pushState({}, '', '/live-scoring/42');
  render(<App />);
  await screen.findByRole('heading', { name: 'Home XI' });
};

const signIn = async () => {
  await userEvent.type(screen.getByLabelText('Username'), 'scorer');
  await userEvent.type(screen.getByLabelText('Password'), 'a password');
  await userEvent.click(screen.getByRole('button', { name: 'Sign in' }));
};

test.each([
  ['has expired', JSON.stringify(session('old', -1000))],
  ['has no expiry', JSON.stringify({ token: 'old', username: 'scorer', role: 'scorer' })]
])('discards a saved sign-in that %s when the app loads', async (_, saved) => {
  window.localStorage.setItem(authStorageKey, saved);
  await openLiveScoring();

  expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument();
  expect(screen.queryByRole('button', { name: '4' })).not.toBeInTheDocument();
  expect(window.localStorage.getItem(authStorageKey)).toBeNull();
});

test('signs out when the API refuses the sign-in, and keeps the delivery ready to confirm', async () => {
  setStoredAuth(session('first'));
  await openLiveScoring();
  await userEvent.click(screen.getByRole('button', { name: '4' }));

  acceptedToken = 'something else';
  await userEvent.click(screen.getByRole('button', { name: /confirm/i }));

  expect(await screen.findByText(expiredNotice)).toBeInTheDocument();
  expect(screen.getByText(/that was not saved because your sign-in has expired/i)).toBeInTheDocument();
  expect(getStoredAuth()).toBeNull();
  expect(recordedDeliveries).toEqual([]);

  await signIn();
  await userEvent.click(await screen.findByRole('button', { name: /confirm/i }));

  expect(await screen.findByText('4 recorded.')).toBeInTheDocument();
  expect(recordedDeliveries).toMatchObject([{ eventType: 'Runs', runs: 4 }]);
  expect(screen.queryByText(expiredNotice)).not.toBeInTheDocument();
});

test('keeps a half-finished match setup through signing in again', async () => {
  setStoredAuth(session('first'));
  window.history.pushState({}, '', '/match-setup');
  render(<App />);
  await userEvent.type(await screen.findByLabelText('Match name'), 'Cup final');

  acceptedToken = 'something else';
  await userEvent.click(screen.getByRole('button', { name: 'Continue to Teams' }));
  expect(await screen.findByText(expiredNotice)).toBeInTheDocument();
  expect(screen.queryByLabelText('Match name')).not.toBeInTheDocument();

  await signIn();
  expect(await screen.findByLabelText('Match name')).toHaveValue('Cup final');
});

test('signs out when the sign-in runs out while the page is open', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true });
  setStoredAuth(session('first', hour));
  await openLiveScoring();

  await act(async () => { vi.advanceTimersByTime(hour - 60000); });
  expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument();

  await act(async () => { vi.advanceTimersByTime(80000); });
  expect(screen.getByText(expiredNotice)).toBeInTheDocument();
  expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument();
  expect(getStoredAuth()).toBeNull();
});

test('uses a newer sign-in made in another tab', async () => {
  vi.useFakeTimers({ shouldAdvanceTime: true });
  setStoredAuth(session('first', hour));
  await openLiveScoring();
  setStoredAuth({ ...session('second'), username: 'other-tab' });

  await act(async () => { vi.advanceTimersByTime(hour + 20000); });
  expect(screen.getByText('other-tab')).toBeInTheDocument();
  expect(screen.queryByText(expiredNotice)).not.toBeInTheDocument();
});

test('a late refusal of an old request does not end a newer sign-in', async () => {
  setStoredAuth(session('first'));
  await openLiveScoring();

  let answer: (response: Response) => void = () => undefined;
  vi.mocked(global.fetch).mockImplementationOnce(() => new Promise((resolve) => { answer = resolve; }));
  const oldRequest = apiRequest('match/42/live/undo', { method: 'POST' });
  setStoredAuth(session('second'));
  answer(reply(null, 401));

  await expect(oldRequest).rejects.toThrow(/sign-in has expired/);
  expect(getStoredAuth()?.token).toBe('second');
  expect(screen.getByRole('button', { name: 'Sign out' })).toBeInTheDocument();
});

test('signing out does not say that the sign-in expired', async () => {
  setStoredAuth(session('first'));
  await openLiveScoring();
  await userEvent.click(screen.getByRole('button', { name: 'Sign out' }));

  expect(screen.getByRole('button', { name: 'Sign in' })).toBeInTheDocument();
  expect(screen.queryByText(expiredNotice)).not.toBeInTheDocument();
});
