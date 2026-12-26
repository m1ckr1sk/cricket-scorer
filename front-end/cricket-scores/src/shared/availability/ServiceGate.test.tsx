import React from 'react';
import type { Mock } from 'vitest';
import { act, render, screen } from '@testing-library/react';
import ServiceGate from './ServiceGate';
import { isWithinRunningHours } from './index';

const night = new Date('2026-12-24T22:00:00Z');
const day = new Date('2026-12-24T12:00:00Z');
const healthy = { ok: true, json: async () => ({ status: 'Healthy' }) } as Response;
const stopped = { ok: false, status: 404 } as Response;
const proxyPage = { ok: true, json: async () => { throw new Error('not JSON'); } } as unknown as Response;
let fetchMock: Mock;

const renderGate = async () => {
  render(<ServiceGate><p>The app</p></ServiceGate>);
  await act(async () => {});
};

const advance = async (milliseconds: number) => {
  await act(async () => {
    vi.advanceTimersByTime(milliseconds);
  });
};

beforeEach(() => {
  vi.useFakeTimers();
  fetchMock = vi.fn();
  global.fetch = fetchMock;
});

afterEach(() => {
  vi.useRealTimers();
});

test('shows the app when the API is healthy, even overnight', async () => {
  vi.setSystemTime(night);
  fetchMock.mockResolvedValue(healthy);
  await renderGate();

  expect(screen.getByText('The app')).toBeInTheDocument();
  await advance(60000);
  expect(fetchMock).toHaveBeenCalledTimes(1);
});

test('shows close of play overnight without polling the server', async () => {
  vi.setSystemTime(night);
  fetchMock.mockResolvedValue(stopped);
  await renderGate();

  expect(screen.getByRole('heading', { name: 'Close of play' })).toBeInTheDocument();
  expect(screen.queryByText('The app')).not.toBeInTheDocument();
  await advance(60000);
  expect(fetchMock).toHaveBeenCalledTimes(1);
});

test('opens by itself when play resumes', async () => {
  vi.setSystemTime(new Date('2026-12-25T09:59:55Z'));
  fetchMock.mockResolvedValueOnce(stopped).mockResolvedValue(healthy);
  await renderGate();
  expect(screen.getByRole('heading', { name: 'Close of play' })).toBeInTheDocument();

  await advance(10000);
  expect(screen.getByText('The app')).toBeInTheDocument();
});

test('shows a starting message during the day and retries until ready', async () => {
  vi.setSystemTime(day);
  fetchMock
    .mockResolvedValueOnce(proxyPage)
    .mockRejectedValueOnce(new Error('network error'))
    .mockResolvedValue(healthy);
  await renderGate();
  expect(screen.getByRole('heading', { name: 'Getting ready for play' })).toBeInTheDocument();

  await advance(10000);
  expect(screen.getByRole('heading', { name: 'Getting ready for play' })).toBeInTheDocument();

  await advance(10000);
  expect(screen.getByText('The app')).toBeInTheDocument();
});

test.each([
  ['2026-12-24T09:59:00Z', false],
  ['2026-12-24T10:00:00Z', true],
  ['2026-12-24T18:59:00Z', true],
  ['2026-12-24T19:00:00Z', false],
  ['2026-12-24T00:00:00Z', false],
  ['2026-07-01T09:00:00Z', true],
  ['2026-07-01T18:00:00Z', false]
])('running hours follow UK time at %s', (time, expected) => {
  expect(isWithinRunningHours(new Date(time))).toBe(expected);
});
