import { useEffect } from 'react';

/**
 * Loads now, then repeatedly while the page is visible. Coming back to a hidden page loads at once.
 * `load` is given a check for whether its result is still wanted.
 */
export function usePolling(load: (isCurrent: () => boolean) => void, intervalMs: number, isActive = true): void {
  useEffect(() => {
    if (!isActive) {
      return;
    }

    let isCurrent = true;
    let intervalId: number | undefined;
    const loadNow = () => load(() => isCurrent);

    const update = () => {
      window.clearInterval(intervalId);
      if (!document.hidden) {
        loadNow();
        intervalId = window.setInterval(loadNow, intervalMs);
      }
    };

    update();
    document.addEventListener('visibilitychange', update);

    return () => {
      isCurrent = false;
      window.clearInterval(intervalId);
      document.removeEventListener('visibilitychange', update);
    };
  }, [load, intervalMs, isActive]);
}
