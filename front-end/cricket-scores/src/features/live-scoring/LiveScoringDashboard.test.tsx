import React from 'react';
import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import LiveScoringDashboard from './LiveScoringDashboard';
import { apiRequest } from '../../shared/api';
import { LiveScoreResponse } from './types';

vi.mock('../../shared/api', () => ({
  apiRequest: vi.fn()
}));

const mockApiRequest = vi.mocked(apiRequest);

const liveScoreResponse: LiveScoreResponse = {
  match: {
    matchId: 42,
    venue: 'Lords',
    date: '2026-06-01'
  },
  homeTeamName: 'Home XI',
  awayTeamName: 'Away XI',
  canStartInnings: false,
  canStartNextInnings: false,
  canUndo: false,
  innings: [],
  availableBatters: [],
  availableBowlers: [],
  currentInnings: {
    inningsId: 7,
    inningsNumber: 1,
    battingTeamName: 'Home XI',
    bowlingTeamName: 'Away XI',
    runs: 12,
    wickets: 1,
    overs: '2.0',
    extras: 2,
    isComplete: false,
    currentRunRate: 6,
    requiresBowlerSelection: false,
    legalBallsInCurrentOver: 0,
    battingScorecard: [],
    bowlingScorecard: [],
    fallOfWickets: [],
    recentDeliveries: []
  }
};

const createResponseWithOverChangePrompt = (): LiveScoreResponse => ({
  ...liveScoreResponse,
  availableBowlers: [
    { playerId: 10, playerName: 'A. Bowler' },
    { playerId: 11, playerName: 'B. Bowler' }
  ],
  currentInnings: {
    ...liveScoreResponse.currentInnings!,
    overs: '3.0',
    requiresBowlerSelection: true,
    legalBallsInCurrentOver: 0,
    recentDeliveries: ['1', '•', '4', 'W', '2', '1']
  }
});

describe('LiveScoringDashboard updates', () => {
  let hidden = false;
  const setHidden = (value: boolean) => act(async () => {
    hidden = value;
    document.dispatchEvent(new Event('visibilitychange'));
  });
  const wait = (ms: number) => act(async () => { await vi.advanceTimersByTimeAsync(ms); });
  const open = async (status: string) => {
    mockApiRequest.mockResolvedValue({ ...liveScoreResponse, match: { ...liveScoreResponse.match, status } });
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route path="/live-scoring/:matchId" element={<LiveScoringDashboard authSession={null} />} />
        </Routes>
      </MemoryRouter>
    );
    await wait(0);
  };

  beforeEach(() => {
    hidden = false;
    vi.useFakeTimers();
    vi.spyOn(document, 'hidden', 'get').mockImplementation(() => hidden);
  });

  afterEach(() => {
    vi.useRealTimers();
    vi.restoreAllMocks();
    vi.resetAllMocks();
  });

  test('stop while the tab is hidden and resume at once when it is shown', async () => {
    await open('Live');
    await wait(5000);
    expect(mockApiRequest).toHaveBeenCalledTimes(2);

    await setHidden(true);
    await wait(60000);
    expect(mockApiRequest).toHaveBeenCalledTimes(2);

    await setHidden(false);
    expect(mockApiRequest).toHaveBeenCalledTimes(3);
    await wait(5000);
    expect(mockApiRequest).toHaveBeenCalledTimes(4);
  });

  test('stop once the match is completed', async () => {
    await open('Completed');
    await wait(60000);
    expect(mockApiRequest).toHaveBeenCalledTimes(1);
  });
});

describe('LiveScoringDashboard saving', () => {
  const scorer = { token: 'token', username: 'scorer', role: 'scorer', expiresAtUtc: '2099-01-01T00:00:00Z' };
  const withRuns = (runs: number): LiveScoreResponse => ({
    ...liveScoreResponse, canUndo: true, lastDeliveryId: 99, currentInnings: { ...liveScoreResponse.currentInnings!, runs }
  });
  type Answer = { resolve: (value: LiveScoreResponse) => void; reject: (error: Error) => void };
  let posts: Array<Answer & { path: string; body: Record<string, unknown> }>;
  let refreshes: Answer[];

  const open = async () => {
    posts = [];
    refreshes = [];
    mockApiRequest.mockImplementation((path, init) => new Promise((resolve, reject) => {
      const answer = { resolve: resolve as Answer['resolve'], reject };
      if (init?.method === 'POST') {
        posts.push({ ...answer, path, body: JSON.parse(init.body as string) });
      } else {
        refreshes.push(answer);
      }
    }));
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route path="/live-scoring/:matchId" element={<LiveScoringDashboard authSession={scorer} />} />
        </Routes>
      </MemoryRouter>
    );
    await act(async () => refreshes[0].resolve(withRuns(12)));
  };
  const refresh = () => act(async () => { document.dispatchEvent(new Event('visibilitychange')); });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.resetAllMocks();
  });

  test('a double click sends one delivery, and nothing else can be sent until it is saved', async () => {
    await open();
    await userEvent.click(screen.getByRole('button', { name: '4' }));
    await userEvent.dblClick(screen.getByRole('button', { name: 'Confirm action' }));

    expect(posts).toHaveLength(1);
    ['Saving...', 'Cancel', 'Undo last', 'Dot ball', 'Pause game', 'End game early'].forEach((name) => {
      expect(screen.getByRole('button', { name }), name).toBeDisabled();
    });

    await act(async () => posts[0].resolve(withRuns(16)));
    expect(screen.getByText('16/1')).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Dot ball' })).toBeEnabled();
  });

  test('two clicks before the page updates still send one delivery', async () => {
    await open();
    await userEvent.click(screen.getByRole('button', { name: '4' }));
    const confirm = screen.getByRole('button', { name: 'Confirm action' });
    await act(async () => { confirm.click(); confirm.click(); });

    expect(posts).toHaveLength(1);
  });

  test('a retry after a failure keeps its request ID, and the next delivery has a new one', async () => {
    await open();
    await userEvent.click(screen.getByRole('button', { name: '4' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm action' }));
    await act(async () => posts[0].reject(new DOMException('signal timed out', 'TimeoutError')));
    expect(screen.getByText(/did not answer in time/)).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'Confirm action' }));
    await act(async () => posts[1].resolve(withRuns(16)));
    await userEvent.click(screen.getByRole('button', { name: '4' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm action' }));

    const ids = posts.map((post) => post.body.requestId);
    expect(ids[0]).toMatch(/^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$/);
    expect(ids[1]).toBe(ids[0]);
    expect(ids[2]).not.toBe(ids[0]);
  });

  test('a delivery cannot be confirmed once someone else has scored', async () => {
    await open();
    await userEvent.click(screen.getByRole('button', { name: '4' }));
    await refresh();
    await act(async () => refreshes[1].resolve({ ...withRuns(16), lastDeliveryId: 100 }));

    expect(screen.getByText(/score has changed since you chose this/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Confirm action' })).toBeDisabled();

    await userEvent.click(screen.getByRole('button', { name: '1' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm action' }));
    expect(posts[0].body).toMatchObject({ runs: 1, afterDeliveryId: 100 });
  });

  test('undo names the delivery it removes', async () => {
    vi.spyOn(window, 'confirm').mockReturnValue(true);
    await open();
    await userEvent.dblClick(screen.getByRole('button', { name: 'Undo last' }));

    expect(posts.map((post) => [post.path, post.body])).toEqual([['match/42/live/undo', { deliveryId: 99 }]]);
  });

  test('a refresh cannot replace a newer score', async () => {
    await open();
    await refresh();
    await userEvent.click(screen.getByRole('button', { name: '4' }));
    await userEvent.click(screen.getByRole('button', { name: 'Confirm action' }));
    await refresh();

    // One refresh started before the save and one during it. Neither knows about the delivery.
    await act(async () => refreshes[1].resolve(withRuns(12)));
    await act(async () => posts[0].resolve(withRuns(16)));
    await act(async () => refreshes[2].resolve(withRuns(12)));
    expect(screen.getByText('16/1')).toBeInTheDocument();

    await refresh();
    await refresh();
    await act(async () => refreshes[4].resolve(withRuns(18)));
    await act(async () => refreshes[3].resolve(withRuns(17)));
    expect(screen.getByText('18/1')).toBeInTheDocument();
  });
});

describe('LiveScoringDashboard scorebook symbols', () => {
  beforeEach(() => {
    mockApiRequest.mockResolvedValue(liveScoreResponse);
  });

  afterEach(() => {
    vi.resetAllMocks();
  });

  test('renders scorebook symbols on delivery buttons', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Wide' })).toHaveTextContent('✕');
    expect(screen.getByRole('button', { name: 'No ball' })).toHaveTextContent('○');
    expect(screen.getByRole('button', { name: 'Bye' })).toHaveTextContent('△');
    expect(screen.getByRole('button', { name: 'Leg bye' })).toHaveTextContent('▽');
    expect(screen.getByRole('button', { name: 'Dot ball' })).toHaveTextContent('•');
    expect(screen.getByRole('button', { name: 'Wicket' })).toHaveTextContent('W');
  });

  test('adds scorebook tooltips for symbol buttons', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('button', { name: 'Wide' })).toHaveAttribute('title', 'Wide (✕)');
    expect(screen.getByRole('button', { name: 'No ball' })).toHaveAttribute('title', 'No ball (○)');
    expect(screen.getByRole('button', { name: 'Bye' })).toHaveAttribute('title', 'Bye (△)');
    expect(screen.getByRole('button', { name: 'Leg bye' })).toHaveAttribute('title', 'Leg bye (▽)');
    expect(screen.getByRole('button', { name: 'Dot ball' })).toHaveAttribute('title', 'Dot ball (•)');
    expect(screen.getByRole('button', { name: 'Wicket' })).toHaveAttribute('title', 'Wicket (W)');
  });

  test('allows custom wide, bye, and leg bye run entry from the confirmation panel', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'Wide' }));

    const extraRunsInput = screen.getByRole('spinbutton', { name: /additional runs \(optional\)/i });
    expect(extraRunsInput).toHaveValue(0);

    await userEvent.clear(extraRunsInput);
    await userEvent.type(extraRunsInput, '3');
    await userEvent.click(screen.getByRole('button', { name: /confirm action/i }));

    const deliveryCall = mockApiRequest.mock.calls.find((call) => call[0] === 'match/42/live/delivery');
    expect(deliveryCall).toBeDefined();

    const payload = JSON.parse(((deliveryCall![1] as { body: string }).body));
    expect(payload.eventType).toBe('Wide');
    expect(payload.runs).toBe(3);
  });

  test('supports no-ball additional runs while keeping a fast default', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'No ball' }));

    const additionalRunsInput = screen.getByRole('spinbutton', { name: /additional runs \(optional\)/i });
    expect(additionalRunsInput).toHaveValue(0);

    await userEvent.clear(additionalRunsInput);
    await userEvent.type(additionalRunsInput, '2');
    await userEvent.click(screen.getByRole('button', { name: /confirm action/i }));

    const deliveryCalls = mockApiRequest.mock.calls.filter((call) => call[0] === 'match/42/live/delivery');
    expect(deliveryCalls.length).toBeGreaterThan(0);

    const payload = JSON.parse(((deliveryCalls[deliveryCalls.length - 1][1] as { body: string }).body));
    expect(payload.eventType).toBe('NoBall');
    expect(payload.runs).toBe(2);
    expect(payload.noBallAdditionalType).toBe('Runs');
  });

  test('allows selecting no-ball additional runs as byes', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: 'No ball' }));
    await userEvent.selectOptions(screen.getByRole('combobox', { name: /additional runs type/i }), 'Byes');
    await userEvent.clear(screen.getByRole('spinbutton', { name: /additional runs \(optional\)/i }));
    await userEvent.type(screen.getByRole('spinbutton', { name: /additional runs \(optional\)/i }), '2');
    await userEvent.click(screen.getByRole('button', { name: /confirm action/i }));

    const deliveryCalls = mockApiRequest.mock.calls.filter((call) => call[0] === 'match/42/live/delivery');
    const payload = JSON.parse(((deliveryCalls[deliveryCalls.length - 1][1] as { body: string }).body));
    expect(payload.eventType).toBe('NoBall');
    expect(payload.runs).toBe(2);
    expect(payload.noBallAdditionalType).toBe('Byes');
  });

  test('posts manual strike change for the selected batter', async () => {
    const withCurrentPair: LiveScoreResponse = {
      ...liveScoreResponse,
      currentInnings: {
        ...liveScoreResponse.currentInnings!,
        striker: {
          playerId: 1,
          playerName: 'A Batter',
          runs: 10,
          balls: 8,
          fours: 1,
          sixes: 0,
          strikeRate: 125,
          isOnStrike: true,
          isOut: false
        },
        nonStriker: {
          playerId: 2,
          playerName: 'B Batter',
          runs: 5,
          balls: 4,
          fours: 0,
          sixes: 0,
          strikeRate: 125,
          isOnStrike: false,
          isOut: false
        }
      }
    };

    mockApiRequest
      .mockResolvedValueOnce(withCurrentPair)
      .mockResolvedValueOnce(withCurrentPair);

    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();

    await userEvent.selectOptions(screen.getByRole('combobox', { name: /batter on strike/i }), '2');
    await userEvent.click(screen.getByRole('button', { name: /update strike batter/i }));

    const strikeCall = mockApiRequest.mock.calls.find((call) => call[0] === 'match/42/live/strike');
    expect(strikeCall).toBeDefined();
    expect(JSON.parse(((strikeCall![1] as { body: string }).body)).strikerId).toBe(2);
  });

  test('the strike dropdown follows the striker but keeps a choice not yet saved', async () => {
    const batter = (playerId: number, playerName: string) => ({
      playerId, playerName, runs: 0, balls: 0, fours: 0, sixes: 0, strikeRate: 0, isOnStrike: false, isOut: false
    });
    const pair = [batter(1, 'A Batter'), batter(2, 'B Batter')];
    const update = async (striker: number) => {
      mockApiRequest.mockResolvedValue({
        ...liveScoreResponse,
        currentInnings: { ...liveScoreResponse.currentInnings!, striker: pair[striker - 1], nonStriker: pair[2 - striker] }
      });
      // Showing the page again loads the latest score.
      await act(async () => { document.dispatchEvent(new Event('visibilitychange')); });
    };

    await update(1);
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );
    const dropdown = await screen.findByRole('combobox', { name: /batter on strike/i });
    expect(dropdown).toHaveValue('1');

    await update(2);
    expect(dropdown).toHaveValue('2');

    await userEvent.selectOptions(dropdown, '1');
    await update(2);
    expect(dropdown).toHaveValue('1');
  });

  describe('the wicket form', () => {
    const batter = (playerId: number, playerName: string, dismissal?: string) => ({
      playerId, playerName, runs: 3, balls: 4, fours: 0, sixes: 0, strikeRate: 75, isOnStrike: false, isOut: false, dismissal
    });
    const hurt = batter(3, 'C Batter', 'Retired hurt');

    const openWicketForm = async (availableBatters: LiveScoreResponse['availableBatters']) => {
      mockApiRequest.mockResolvedValue({
        ...liveScoreResponse,
        availableBatters,
        currentInnings: {
          ...liveScoreResponse.currentInnings!,
          striker: batter(1, 'A Batter'),
          nonStriker: batter(2, 'B Batter'),
          battingScorecard: [batter(1, 'A Batter'), batter(2, 'B Batter'), hurt, batter(4, 'D Batter')]
        }
      });

      render(
        <MemoryRouter initialEntries={['/live-scoring/42']}>
          <Routes>
            <Route
              path="/live-scoring/:matchId"
              element={<LiveScoringDashboard authSession={{
                token: 'token', username: 'scorer', role: 'scorer', expiresAtUtc: '2026-06-01T10:00:00Z'
              }} />}
            />
          </Routes>
        </MemoryRouter>
      );

      await userEvent.click(await screen.findByRole('button', { name: 'Wicket' }));
    };

    const confirmAndReadPayload = async () => {
      await userEvent.click(screen.getByRole('button', { name: /confirm action/i }));
      const call = mockApiRequest.mock.calls.find((entry) => entry[0] === 'match/42/live/delivery');
      return JSON.parse((call![1] as { body: string }).body);
    };

    test('records it with a batter yet to bat preselected', async () => {
      await openWicketForm([{ playerId: 3, playerName: 'C Batter' }, { playerId: 4, playerName: 'D Batter' }]);
      await userEvent.selectOptions(screen.getByRole('combobox', { name: /dismissal type/i }), 'Retired hurt');

      expect(screen.getByText(/does not count as a wicket or a ball/i)).toBeInTheDocument();
      expect(screen.getByRole('option', { name: 'C Batter (retired hurt)' })).toBeInTheDocument();
      expect(screen.queryByRole('option', { name: /no batter able to return/i })).not.toBeInTheDocument();

      const payload = await confirmAndReadPayload();
      expect(payload.dismissalType).toBe('Retired hurt');
      expect(payload.nextBatterId).toBe(4);

      await userEvent.click(screen.getByRole('button', { name: 'Wicket' }));
      expect(screen.getByRole('combobox', { name: /dismissal type/i })).toHaveValue('Bowled');
    });

    test('sends who is run out, the completed runs and who faces next', async () => {
      await openWicketForm([{ playerId: 4, playerName: 'D Batter' }]);
      const choose = (name: RegExp, option: string) => userEvent.selectOptions(screen.getByRole('combobox', { name }), option);

      await choose(/dismissal type/i, 'Run out');
      await choose(/batter out/i, 'B Batter (non-striker)');
      await choose(/^off$/i, 'No ball');
      await userEvent.clear(screen.getByRole('spinbutton', { name: /completed runs/i }));
      await userEvent.type(screen.getByRole('spinbutton', { name: /completed runs/i }), '1');
      await choose(/completed runs type/i, 'Byes');

      // The end the wicket fell at decides who faces, so the scorer has to say.
      expect(screen.getByRole('button', { name: /confirm action/i })).toBeDisabled();
      await choose(/who faces the next ball/i, 'A Batter');

      expect(await confirmAndReadPayload()).toMatchObject({
        eventType: 'NoBall', noBallAdditionalType: 'Byes', runs: 1, dismissalType: 'Run out',
        dismissedBatterId: 2, nextBatterId: 4, nextStrikerId: 1
      });
    });

    test('offers only the deliveries a batter can be out off', async () => {
      await openWicketForm([{ playerId: 4, playerName: 'D Batter' }]);
      expect(screen.queryByRole('combobox', { name: /^off$/i })).not.toBeInTheDocument();

      await userEvent.selectOptions(screen.getByRole('combobox', { name: /dismissal type/i }), 'Stumped');
      const off = screen.getByRole('combobox', { name: /^off$/i });
      expect(within(off).getAllByRole('option').map((option) => option.textContent)).toEqual(['Legal ball', 'Wide']);
      await userEvent.selectOptions(off, 'Wide');

      const payload = await confirmAndReadPayload();
      expect(payload).toMatchObject({ eventType: 'Wide', runs: 0, dismissalType: 'Stumped', nextBatterId: 4 });
      expect(payload.nextStrikerId).toBeUndefined();
    });

    test('makes the scorer decide when only retired hurt batters are left', async () => {
      await openWicketForm([{ playerId: 3, playerName: 'C Batter' }]);
      expect(screen.getByRole('button', { name: /confirm action/i })).toBeDisabled();

      await userEvent.selectOptions(screen.getByRole('combobox', { name: /next batter/i }), 'No batter able to return');
      expect((await confirmAndReadPayload()).nextBatterId).toBeUndefined();
    });
  });

  test('posts pause game control with reason', async () => {
    mockApiRequest
      .mockResolvedValueOnce(liveScoreResponse)
      .mockResolvedValueOnce(liveScoreResponse);

    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();

    await userEvent.type(screen.getByRole('textbox', { name: /reason/i }), 'Bad light');
    await userEvent.click(screen.getByRole('button', { name: /pause game/i }));

    const controlCall = mockApiRequest.mock.calls.find((call) => call[0] === 'match/42/live/control');
    expect(controlCall).toBeDefined();
    expect(JSON.parse(((controlCall![1] as { body: string }).body))).toEqual({ action: 'Pause', reason: 'Bad light' });
  });

  describe('when scoring is closed', () => {
    const scorer = { token: 'token', username: 'scorer', role: 'scorer', expiresAtUtc: '2099-01-01T00:00:00Z' };
    const batter = (playerId: number, playerName: string) => ({
      playerId, playerName, runs: 0, balls: 0, fours: 0, sixes: 0, strikeRate: 0, isOnStrike: playerId === 1, isOut: false
    });
    const open = async (match: Partial<LiveScoreResponse['match']>, state: Partial<LiveScoreResponse> = {}) => {
      mockApiRequest.mockResolvedValue({
        ...liveScoreResponse,
        ...state,
        match: { ...liveScoreResponse.match, ...match },
        currentInnings: { ...liveScoreResponse.currentInnings!, striker: batter(1, 'A. Batter'), nonStriker: batter(2, 'B. Batter') }
      });
      render(
        <MemoryRouter initialEntries={['/live-scoring/42']}>
          <Routes>
            <Route path="/live-scoring/:matchId" element={<LiveScoringDashboard authSession={scorer} />} />
          </Routes>
        </MemoryRouter>
      );
      await screen.findByRole('button', { name: 'Dot ball' });
    };
    const posts = () => mockApiRequest.mock.calls.filter((call) => call[1]?.method === 'POST');

    test('a finished match shows the result and cannot be scored, but can be reopened', async () => {
      const confirm = vi.spyOn(window, 'confirm').mockReturnValue(true);
      await open({ status: 'Completed', result: 'Ended early: Rain' }, { canUndo: true, endedEarly: true });

      expect(screen.getByText('Match finished: Ended early: Rain')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Dot ball' })).toBeDisabled();
      expect(screen.getByRole('button', { name: 'Update strike batter' })).toBeDisabled();
      expect(screen.queryByRole('button', { name: /pause game|resume game|end game early/i })).not.toBeInTheDocument();

      await userEvent.click(screen.getByRole('button', { name: 'Reopen match' }));
      expect(confirm).toHaveBeenCalledWith('Reopen this match? No deliveries are removed.');
      expect(posts()[0][0]).toBe('match/42/live/undo');
    });

    test('a paused match shows the reason and resumes without one', async () => {
      await open({ status: 'Paused', pauseReason: 'Bad light' });

      expect(screen.getByText('Game paused: Bad light')).toBeInTheDocument();
      expect(screen.getByRole('button', { name: 'Dot ball' })).toBeDisabled();

      await userEvent.click(screen.getByRole('button', { name: 'Resume game' }));
      expect(posts().map((call) => [call[0], JSON.parse(call[1]!.body as string)])).toEqual([
        ['match/42/live/control', { action: 'Resume' }]
      ]);
    });
  });

  test('the bowling card shows full figures, with the match control panel below the cards', async () => {
    mockApiRequest.mockResolvedValue({
      ...liveScoreResponse,
      currentInnings: {
        ...liveScoreResponse.currentInnings!,
        bowlingScorecard: [{ playerId: 10, playerName: 'A. Bowler', overs: '4.0', maidens: 1, runsConceded: 23, wickets: 2, economy: 5.75, isCurrent: true }]
      }
    });
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{ token: 'token', username: 'scorer', role: 'scorer', expiresAtUtc: '2099-01-01T00:00:00Z' }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    const table = await screen.findByRole('table');
    expect(within(table).getAllByRole('columnheader').map((cell) => cell.textContent)).toEqual(['Bowler', 'Overs', 'Mdns', 'Runs', 'Wkts']);
    expect(within(table).getAllByRole('cell').map((cell) => cell.textContent)).toEqual(['4.0', '1', '23', '2']);

    const isBefore = screen.getByText('Fall of wickets').compareDocumentPosition(screen.getByText('Match control'));
    expect(isBefore & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
  });

  test('the batting card says who is in and who is yet to bat', async () => {
    const batter = (playerId: number, playerName: string, hasBatted: boolean, dismissal?: string) => ({
      playerId, playerName, runs: 0, balls: 0, fours: 0, sixes: 0, strikeRate: 0, isOnStrike: false, isOut: Boolean(dismissal), hasBatted, dismissal
    });
    const response = (isComplete: boolean): LiveScoreResponse => ({
      ...liveScoreResponse,
      currentInnings: {
        ...liveScoreResponse.currentInnings!,
        isComplete,
        battingScorecard: [batter(7, 'G. Opener', true, 'b Bowler'), batter(2, 'B. Partner', true), batter(1, 'A. Reserve', false)]
      }
    });
    const readCard = () => within(screen.getByText('Batting card').closest('article')!)
      .getAllByRole('listitem').map((item) => item.textContent);
    const show = async (isComplete: boolean) => {
      mockApiRequest.mockResolvedValue(response(isComplete));
      const view = render(
        <MemoryRouter initialEntries={['/live-scoring/42']}>
          <Routes>
            <Route path="/live-scoring/:matchId" element={<LiveScoringDashboard authSession={null} />} />
          </Routes>
        </MemoryRouter>
      );
      await screen.findByText('Batting card');
      const card = readCard();
      view.unmount();
      return card;
    };

    expect(await show(false)).toEqual(['G. Openerb Bowler0 (0)', 'B. PartnerNot out0 (0)', 'A. ReserveYet to bat']);
    expect((await show(true))[2]).toBe('A. ReserveDid not bat');
  });

  test('shows over-end bowler confirmation prompt and blocks scoring until acknowledged', async () => {
    mockApiRequest.mockResolvedValue(createResponseWithOverChangePrompt());

    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByText(/over complete\. confirm whether you want to change the bowler/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Dot ball' })).toBeDisabled();
    expect(screen.queryByRole('button', { name: /keep selected bowler/i })).not.toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: /select new bowler/i }));

    expect(screen.queryByText(/over complete\. confirm whether you want to change the bowler/i)).not.toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Dot ball' })).toBeDisabled();

    await userEvent.selectOptions(screen.getByRole('combobox', { name: /bowler for the next over/i }), '10');

    expect(screen.getByRole('button', { name: 'Dot ball' })).not.toBeDisabled();
  });

  test('triggers over-end prompt after recording the final ball of an over', async () => {
    const beforeOverEnd: LiveScoreResponse = {
      ...liveScoreResponse,
      availableBowlers: [
        { playerId: 10, playerName: 'A. Bowler' },
        { playerId: 11, playerName: 'B. Bowler' }
      ],
      currentInnings: {
        ...liveScoreResponse.currentInnings!,
        overs: '2.5',
        legalBallsInCurrentOver: 5,
        requiresBowlerSelection: false,
        currentBowler: {
          playerId: 10,
          playerName: 'A. Bowler',
          overs: '2.5',
          maidens: 0,
          runsConceded: 14,
          wickets: 1,
          economy: 5.6,
          isCurrent: true
        },
        recentDeliveries: ['•', '1', '0', '4', '1']
      }
    };

    const afterOverEnd: LiveScoreResponse = {
      ...createResponseWithOverChangePrompt(),
      currentInnings: {
        ...createResponseWithOverChangePrompt().currentInnings!,
        overs: '3.0',
        previousBowlerId: 10
      }
    };

    mockApiRequest
      .mockResolvedValueOnce(beforeOverEnd)
      .mockResolvedValueOnce(afterOverEnd);

    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /record the next delivery/i })).toBeInTheDocument();

    await userEvent.click(screen.getByRole('button', { name: '1' }));
    await userEvent.click(screen.getByRole('button', { name: /confirm action/i }));

    expect(await screen.findByText(/over complete\. confirm whether you want to change the bowler/i)).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'Dot ball' })).toBeDisabled();

    await userEvent.click(screen.getByRole('button', { name: /select new bowler/i }));
    expect(screen.queryByRole('option', { name: 'A. Bowler' })).not.toBeInTheDocument();

    await userEvent.selectOptions(screen.getByRole('combobox', { name: /bowler for the next over/i }), '11');
    expect(screen.getByRole('button', { name: 'Dot ball' })).not.toBeDisabled();
  });

  test('leaves out the previous bowler when the page is loaded between overs', async () => {
    const betweenOvers = createResponseWithOverChangePrompt();
    betweenOvers.currentInnings!.previousBowlerId = 10;
    mockApiRequest.mockResolvedValue(betweenOvers);

    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={{
              token: 'token',
              username: 'scorer',
              role: 'scorer',
              expiresAtUtc: '2026-06-01T10:00:00Z'
            }} />}
          />
        </Routes>
      </MemoryRouter>
    );

    const bowlers = await screen.findByRole('combobox', { name: /bowler for the next over/i });
    expect(within(bowlers).queryByRole('option', { name: 'A. Bowler' })).not.toBeInTheDocument();
    expect(within(bowlers).getByRole('option', { name: 'B. Bowler' })).toBeInTheDocument();
  });

  test('hides ball-by-ball and confirmation sections for anonymous users', async () => {
    render(
      <MemoryRouter initialEntries={['/live-scoring/42']}>
        <Routes>
          <Route
            path="/live-scoring/:matchId"
            element={<LiveScoringDashboard authSession={null} />}
          />
        </Routes>
      </MemoryRouter>
    );

    expect(await screen.findByRole('heading', { name: /match 42/i })).toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: /record the next delivery/i })).not.toBeInTheDocument();
    expect(screen.queryByRole('heading', { name: /no action selected/i })).not.toBeInTheDocument();
    expect(screen.queryByText(/ball-by-ball/i)).not.toBeInTheDocument();
    expect(screen.queryByText(/confirmation/i)).not.toBeInTheDocument();
  });
});
