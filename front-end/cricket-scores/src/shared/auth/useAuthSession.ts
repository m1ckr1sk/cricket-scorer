import { useCallback, useEffect, useState } from 'react';
import { signInRejectedEvent } from '../api';
import { AuthSession, clearStoredAuth, getStoredAuth, hasExpired } from './index';

const expiryCheckIntervalMs = 10000;

/** Who is signed in, and whether they were signed out because their sign-in ran out. */
export function useAuthSession() {
  const [authSession, setAuthSession] = useState<AuthSession | null>(() => getStoredAuth());
  const [isExpired, setIsExpired] = useState(false);

  const changeAuthSession = useCallback((nextSession: AuthSession | null) => {
    setAuthSession(nextSession);
    setIsExpired(false);
  }, []);

  useEffect(() => {
    if (!authSession) {
      return;
    }

    const endSession = () => {
      // Someone may have signed in again in another tab.
      const storedSession = getStoredAuth();
      setAuthSession(storedSession);
      setIsExpired(storedSession === null);
    };

    const handleRejected = () => {
      clearStoredAuth();
      endSession();
    };

    // Checking the clock, rather than setting one long timer, still works after the device has been asleep.
    const intervalId = window.setInterval(() => {
      if (hasExpired(authSession)) {
        endSession();
      }
    }, expiryCheckIntervalMs);
    window.addEventListener(signInRejectedEvent, handleRejected);

    return () => {
      window.clearInterval(intervalId);
      window.removeEventListener(signInRejectedEvent, handleRejected);
    };
  }, [authSession]);

  return { authSession, isExpired, changeAuthSession };
}
