import { apiBaseUrl } from '../api';

// Keep in step with $startHour and $stopHour in
// scripts/Set-Power.ps1 in the shared-infrastructure repository.
export const runningHourStart = 10;
export const runningHourEnd = 19;

const healthCheckTimeoutMs = 10000;

export function isWithinRunningHours(now: Date = new Date()): boolean {
  const londonHour = Number(
    new Intl.DateTimeFormat('en-GB', {
      hour: '2-digit',
      hourCycle: 'h23',
      timeZone: 'Europe/London'
    }).format(now)
  );

  return londonHour >= runningHourStart && londonHour < runningHourEnd;
}

export async function isApiAvailable(): Promise<boolean> {
  const controller = new AbortController();
  const timeoutId = window.setTimeout(() => controller.abort(), healthCheckTimeoutMs);

  try {
    const response = await fetch(`${apiBaseUrl}/health`, {
      cache: 'no-store',
      signal: controller.signal
    });

    if (!response.ok) {
      return false;
    }

    // Check the body too, so an error page from a proxy is not mistaken for the API.
    const body = await response.json() as { status?: string } | null;
    return body?.status === 'Healthy';
  } catch {
    return false;
  } finally {
    window.clearTimeout(timeoutId);
  }
}
