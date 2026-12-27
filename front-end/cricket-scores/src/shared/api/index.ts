export interface MatchRules {
  playersPerSide?: number;
  ballsPerOver?: number;
  gender?: 'male' | 'female';
  ballType?: 'Red' | 'White' | 'Pink';
  pitchCondition?: 'Green' | 'Dry' | 'Dusty' | 'Flat';
  weatherPreset?: 'Sunny' | 'Overcast' | 'Humid' | 'Windy';
  bowlerOverLimit?: number;
  wideRunsValue?: number;
  noBallRunsValue?: number;
  rebowlNoBalls?: boolean;
  rebowlNoBallsInLastOverOnly?: boolean;
  rebowlWides?: boolean;
  rebowlWidesInLastOverOnly?: boolean;
  maxBallsPerBatter?: number;
  maxRunsPerBatter?: number;
  lastManStanding?: boolean;
}

export interface Match {
  matchId: number;
  name?: string;
  matchType?: string;
  oversPerInnings?: number;
  venue: string;
  date: string;
  startTime?: string;
  homeTeamId?: number;
  awayTeamId?: number;
  tossWinnerTeamId?: number;
  tossDecision?: string;
  status?: string;
  result?: string;
  matchRules?: MatchRules;
}

export const apiBaseUrl = import.meta.env.REACT_APP_API_BASE_URL ?? '/api';

function getAuthToken(): string | undefined {
  try {
    const serializedValue = window.localStorage.getItem('cricket-scorer-auth');
    if (!serializedValue) {
      return undefined;
    }
    const parsed = JSON.parse(serializedValue) as { token?: string };
    return parsed.token;
  } catch {
    return undefined;
  }
}

export function buildHeaders(init?: RequestInit): Headers {
  const headers = new Headers(init?.headers);
  if (!headers.has('Content-Type')) {
    headers.set('Content-Type', 'application/json');
  }

  const token = getAuthToken();
  if (token && !headers.has('Authorization')) {
    headers.set('Authorization', `Bearer ${token}`);
  }

  return headers;
}

export async function readErrorMessage(response: Response): Promise<string> {
  try {
    const body = await response.json() as {
      message?: string;
      title?: string;
      errors?: Record<string, string[]>;
    };

    if (body.message) {
      return body.message;
    }

    if (body.errors) {
      const validationMessages = Object.entries(body.errors)
        .filter(([key]) => key !== 'model')
        .flatMap(([, messages]) => messages);

      if (validationMessages.length > 0) {
        return validationMessages.join(' | ');
      }
    }

    if (body.title) {
      return body.title;
    }
  } catch {
    // ignore parse failure and fall back to status text
  }

  return `Request failed with status ${response.status}`;
}

export async function apiRequest<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${apiBaseUrl}/${path}`, {
    ...init,
    headers: buildHeaders(init)
  });

  if (!response.ok) {
    throw new Error(await readErrorMessage(response));
  }

  return response.json() as Promise<T>;
}

export async function apiRequestWithoutContent(path: string, init?: RequestInit): Promise<void> {
  const response = await fetch(`${apiBaseUrl}/${path}`, {
    ...init,
    headers: buildHeaders(init)
  });

  if (!response.ok) {
    throw new Error(await readErrorMessage(response));
  }
}
