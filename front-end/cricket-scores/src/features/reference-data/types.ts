export interface Club {
  clubId: number;
  name: string;
}

export interface Team {
  teamId: number;
  name: string;
  clubId: number;
  clubName?: string;
}

export interface Player {
  playerId: number;
  name: string;
  clubId: number;
  clubName?: string;
}
