import { useCallback, useEffect, useState } from 'react';
import { apiRequest } from '../../shared/api';
import { Club, Player, Team } from './types';

export interface ClubData {
  clubs: Club[];
  teams: Team[];
  players: Player[];
}

/** Every club with its teams and players. Data is null until it has first loaded. */
export function useClubData() {
  const [data, setData] = useState<ClubData | null>(null);
  const [loadError, setLoadError] = useState<string | null>(null);

  // Never rejects, so a failed refresh is not mistaken for a failed save.
  const reload = useCallback(async () => {
    try {
      const [clubs, teams, players] = await Promise.all([
        apiRequest<Club[]>('club'),
        apiRequest<Team[]>('team'),
        apiRequest<Player[]>('player')
      ]);
      setData({ clubs, teams, players });
      setLoadError(null);
    } catch (error) {
      setLoadError((error as Error).message);
    }
  }, []);

  useEffect(() => {
    void Promise.resolve().then(reload);
  }, [reload]);

  return { data, loadError, reload };
}
