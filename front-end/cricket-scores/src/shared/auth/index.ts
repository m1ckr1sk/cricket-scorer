export const authStorageKey = 'cricket-scorer-auth';

export interface LoginResponse {
  token: string;
  username: string;
  role: string;
  expiresAtUtc: string;
}

export interface AuthSession extends LoginResponse {}

export function canWrite(authSession: AuthSession | null): boolean {
  return authSession?.role === 'admin' || authSession?.role === 'scorer';
}

export function canDelete(authSession: AuthSession | null): boolean {
  return authSession?.role === 'admin';
}

export function getStoredAuth(): AuthSession | null {
  try {
    const serializedValue = window.localStorage.getItem(authStorageKey);
    return serializedValue ? JSON.parse(serializedValue) as AuthSession : null;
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
