export const authStorageKey = 'cricket-scorer-auth';

export interface LoginResponse {
  token: string;
  username: string;
  role: string;
  expiresAtUtc: string;
}

export type AuthSession = LoginResponse;

export function canWrite(authSession: AuthSession | null): boolean {
  return authSession?.role === 'admin' || authSession?.role === 'scorer';
}

export function canDelete(authSession: AuthSession | null): boolean {
  return authSession?.role === 'admin';
}

export function hasExpired(authSession: AuthSession): boolean {
  // A missing or unreadable expiry counts as expired.
  return !(Date.parse(authSession.expiresAtUtc) > Date.now());
}

/** The saved sign-in. One that has expired is removed. */
export function getStoredAuth(): AuthSession | null {
  try {
    const serializedValue = window.localStorage.getItem(authStorageKey);
    const authSession = serializedValue ? JSON.parse(serializedValue) as AuthSession : null;
    if (authSession && hasExpired(authSession)) {
      clearStoredAuth();
      return null;
    }
    return authSession;
  } catch {
    return null;
  }
}

export function setStoredAuth(authSession: AuthSession): void {
  window.localStorage.setItem(authStorageKey, JSON.stringify(authSession));
}

export function clearStoredAuth(): void {
  window.localStorage.removeItem(authStorageKey);
}
