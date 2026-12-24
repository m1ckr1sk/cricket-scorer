import React, { useEffect, useState } from 'react';
import { isApiAvailable, isWithinRunningHours, runningHourStart } from './index';

const retryIntervalMs = 10000;

type GateState = 'open' | 'starting' | 'closed';

const ServiceGate: React.FC<{ children: React.ReactNode }> = ({ children }) => {
  // The app shows straight away and is only replaced if the first check fails.
  const [gateState, setGateState] = useState<GateState>('open');

  useEffect(() => {
    let isMounted = true;
    let timeoutId: number | undefined;

    const check = async () => {
      if (await isApiAvailable()) {
        if (isMounted) {
          setGateState('open');
        }
        return;
      }

      waitForPlay();
    };

    const waitForPlay = () => {
      if (!isMounted) {
        return;
      }

      const isRunning = isWithinRunningHours();
      setGateState(isRunning ? 'starting' : 'closed');

      // Overnight, only watch the clock. Calling the server from every open tab
      // would stop the front end scaling to zero.
      timeoutId = window.setTimeout(isRunning ? check : reopenWhenDue, retryIntervalMs);
    };

    const reopenWhenDue = () => {
      if (isWithinRunningHours()) {
        check();
      } else {
        waitForPlay();
      }
    };

    check();

    return () => {
      isMounted = false;
      window.clearTimeout(timeoutId);
    };
  }, []);

  if (gateState === 'open') {
    return <>{children}</>;
  }

  return (
    <main className="service-gate">
      <div className="service-gate-card" role="status">
        <p className="service-gate-brand">cricket-scorer</p>
        {gateState === 'closed' ? (
          <>
            <h1>Close of play</h1>
            <p>The scoreboard is closed for the night.</p>
            <p>Play resumes at {runningHourStart}:00 UK time.</p>
          </>
        ) : (
          <>
            <h1>Getting ready for play</h1>
            <p>The scoreboard is starting up.</p>
            <p>This page will open by itself when it is ready.</p>
          </>
        )}
      </div>
    </main>
  );
};

export default ServiceGate;
