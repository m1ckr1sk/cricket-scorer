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

  describe('retired hurt', () => {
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
