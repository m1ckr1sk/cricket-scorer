import React, { useEffect, useMemo, useState } from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { apiRequest, apiRequestWithoutContent } from '../../shared/api';
import { AuthSession, canDelete, canWrite } from '../../shared/auth';
import { Club, Player, Team } from './types';

const ClubsWorkspace: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  const { clubId: clubIdParam, teamId: teamIdParam } = useParams();
  const navigate = useNavigate();
  const hasWriteAccess = canWrite(authSession);
  const hasDeleteAccess = canDelete(authSession);
  const [clubs, setClubs] = useState<Club[]>([]);
  const [teams, setTeams] = useState<Team[]>([]);
  const [players, setPlayers] = useState<Player[]>([]);
  const [newClubName, setNewClubName] = useState('');
  const [clubDraftName, setClubDraftName] = useState('');
  const [newTeamName, setNewTeamName] = useState('');
  const [teamDrafts, setTeamDrafts] = useState<Record<number, string>>({});
  const [newPlayerName, setNewPlayerName] = useState('');
  const [playerDrafts, setPlayerDrafts] = useState<Record<number, string>>({});
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const selectedClubId = clubIdParam ? Number(clubIdParam) : null;
  const selectedClub = clubs.find((club) => club.clubId === selectedClubId) ?? null;
  const clubTeams = useMemo(
    () => selectedClub ? teams.filter((team) => team.clubId === selectedClub.clubId) : [],
    [selectedClub, teams]
  );
  const clubPlayers = useMemo(
    () => selectedClub ? players.filter((player) => player.clubId === selectedClub.clubId) : [],
    [selectedClub, players]
  );
  const selectedTeamId = teamIdParam ? Number(teamIdParam) : null;
  const selectedTeam = clubTeams.find((team) => team.teamId === selectedTeamId) ?? null;

  const loadHierarchy = async (): Promise<void> => {
    const [loadedClubs, loadedTeams, loadedPlayers] = await Promise.all([
      apiRequest<Club[]>('club'),
      apiRequest<Team[]>('team'),
      apiRequest<Player[]>('player')
    ]);

    setClubs(loadedClubs);
    setTeams(loadedTeams);
    setPlayers(loadedPlayers);
  };

  useEffect(() => {
    let isMounted = true;

    const load = async () => {
      try {
        const [loadedClubs, loadedTeams, loadedPlayers] = await Promise.all([
          apiRequest<Club[]>('club'),
          apiRequest<Team[]>('team'),
          apiRequest<Player[]>('player')
        ]);

        if (!isMounted) {
          return;
        }

        setClubs(loadedClubs);
        setTeams(loadedTeams);
        setPlayers(loadedPlayers);
        setErrorMessage(null);
      } catch (error) {
        if (!isMounted) {
          return;
        }

        console.error('Error loading clubs workspace:', error);
        setErrorMessage((error as Error).message);
      }
    };

    load();

    return () => {
      isMounted = false;
    };
  }, []);

  useEffect(() => {
    setClubDraftName(selectedClub?.name ?? '');
  }, [selectedClub]);

  useEffect(() => {
    const nextTeamDrafts: Record<number, string> = {};
    for (const team of clubTeams) {
      nextTeamDrafts[team.teamId] = team.name ?? '';
    }

    setTeamDrafts(nextTeamDrafts);
  }, [clubTeams]);

  useEffect(() => {
    const nextPlayerDrafts: Record<number, string> = {};
    for (const player of clubPlayers) {
      nextPlayerDrafts[player.playerId] = player.name ?? '';
    }

    setPlayerDrafts(nextPlayerDrafts);
  }, [clubPlayers]);

  const handleCreateClub = async () => {
    if (!hasWriteAccess || !newClubName.trim()) {
      return;
    }

    try {
      const response = await apiRequest<{ ClubId: number }>('club', {
        method: 'POST',
        body: JSON.stringify({ name: newClubName.trim() })
      });

      await loadHierarchy();
      setNewClubName('');
      setStatusMessage('Club created.');
      setErrorMessage(null);
      navigate(`/clubs/${response.ClubId}`);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleUpdateClub = async () => {
    if (!selectedClub || !hasWriteAccess || !clubDraftName.trim()) {
      return;
    }

    try {
      await apiRequestWithoutContent(`club/${selectedClub.clubId}`, {
        method: 'PUT',
        body: JSON.stringify({ name: clubDraftName.trim() })
      });

      await loadHierarchy();
      setStatusMessage('Club updated.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleDeleteClub = async () => {
    if (!selectedClub || !hasDeleteAccess) {
      return;
    }

    if (!window.confirm(`Delete ${selectedClub.name}?`)) {
      return;
    }

    try {
      await apiRequestWithoutContent(`club/${selectedClub.clubId}`, { method: 'DELETE' });
      await loadHierarchy();
      setStatusMessage('Club deleted.');
      setErrorMessage(null);
      navigate('/clubs');
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleCreateTeam = async () => {
    if (!selectedClub || !hasWriteAccess || !newTeamName.trim()) {
      return;
    }

    try {
      const response = await apiRequest<{ TeamId: number }>('team', {
        method: 'POST',
        body: JSON.stringify({
          name: newTeamName.trim(),
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setNewTeamName('');
      setStatusMessage('Team created.');
      setErrorMessage(null);
      navigate(`/clubs/${selectedClub.clubId}/teams/${response.TeamId}`);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleUpdateTeam = async (teamId: number) => {
    const nextName = teamDrafts[teamId]?.trim();

    if (!selectedClub || !hasWriteAccess || !nextName) {
      return;
    }

    try {
      await apiRequestWithoutContent(`team/${teamId}`, {
        method: 'PUT',
        body: JSON.stringify({
          name: nextName,
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setStatusMessage('Team updated.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleDeleteTeam = async (team: Team) => {
    if (!selectedClub || !hasDeleteAccess) {
      return;
    }

    if (!window.confirm(`Delete ${team.name}?`)) {
      return;
    }

    try {
      await apiRequestWithoutContent(`team/${team.teamId}`, { method: 'DELETE' });
      await loadHierarchy();
      setStatusMessage('Team deleted.');
      setErrorMessage(null);

      if (selectedTeam?.teamId === team.teamId) {
        navigate(`/clubs/${selectedClub.clubId}`);
      }
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleCreatePlayer = async () => {
    if (!selectedClub || !selectedTeam || !hasWriteAccess || !newPlayerName.trim()) {
      return;
    }

    try {
      await apiRequest<{ PlayerId: number }>('player', {
        method: 'POST',
        body: JSON.stringify({
          name: newPlayerName.trim(),
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setNewPlayerName('');
      setStatusMessage('Player created.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleUpdatePlayer = async (playerId: number) => {
    const nextName = playerDrafts[playerId]?.trim();

    if (!selectedClub || !selectedTeam || !hasWriteAccess || !nextName) {
      return;
    }

    try {
      await apiRequestWithoutContent(`player/${playerId}`, {
        method: 'PUT',
        body: JSON.stringify({
          name: nextName,
          clubId: selectedClub.clubId
        })
      });

      await loadHierarchy();
      setStatusMessage('Player updated.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleDeletePlayer = async (player: Player) => {
    if (!hasDeleteAccess) {
      return;
    }

    if (!window.confirm(`Delete ${player.name}?`)) {
      return;
    }

    try {
      await apiRequestWithoutContent(`player/${player.playerId}`, { method: 'DELETE' });
      await loadHierarchy();
      setStatusMessage('Player deleted.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Setup</p>
          <h1>Clubs</h1>
          <p className="wireframe-copy">Manage each club as the parent context for its teams and the shared player pool they can draw from.</p>
        </div>
      </div>

      {statusMessage && <p className="status-banner success-banner">{statusMessage}</p>}
      {errorMessage && <p className="status-banner error-banner">{errorMessage}</p>}

      <div className="club-workspace-layout">
        <aside className="surface-card club-directory-card">
          <div className="surface-card-header">
            <div>
              <p className="surface-section-label">Hierarchy</p>
              <h2>Club directory</h2>
            </div>
            <span className="count-pill">{clubs.length} clubs</span>
          </div>

          <ul className="club-directory-list">
            {clubs.map((club) => {
              const teamCount = teams.filter((team) => team.clubId === club.clubId).length;
              const playerCount = players.filter((player) => player.clubId === club.clubId).length;

              return (
                <li key={club.clubId}>
                  <Link className={`club-directory-link ${selectedClub?.clubId === club.clubId ? 'active' : ''}`} to={`/clubs/${club.clubId}`}>
                    <strong>{club.name}</strong>
                    <small>{teamCount} teams · {playerCount} players</small>
                  </Link>
                </li>
              );
            })}
          </ul>

          {clubs.length === 0 && <p>No clubs configured yet.</p>}

          {hasWriteAccess ? (
            <div className="compact-form club-directory-form">
              <label>
                New club name
                <input
                  aria-label="New club name"
                  type="text"
                  value={newClubName}
                  onChange={(event) => setNewClubName(event.target.value)}
                />
              </label>
              <button onClick={handleCreateClub}>Create club</button>
            </div>
          ) : (
            <p>Sign in as an admin or scorer to add clubs. Only admins can delete clubs, teams, and players.</p>
          )}
        </aside>

        <div className="content-stack">
          {!selectedClub && (
            <section className="surface-card club-detail-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Club view</p>
                  <h2>Select a club</h2>
                </div>
              </div>
              <p className="surface-copy">Choose a club from the directory to manage its teams and players in one place.</p>
            </section>
          )}

          {selectedClub && (
            <>
              <section className="surface-card club-detail-card">
                <div className="club-breadcrumbs">
                  <Link to="/clubs">Clubs</Link>
                  <span>/</span>
                  <span>{selectedClub.name}</span>
                  {selectedTeam && (
                    <>
                      <span>/</span>
                      <span>{selectedTeam.name}</span>
                    </>
                  )}
                </div>

                <div className="surface-card-header">
                  <div>
                    <p className="surface-section-label">Club overview</p>
                    <h2>{selectedClub.name}</h2>
                    <p className="surface-copy">Teams live under the club, and the player pool stays club-scoped so each team in the club can reuse it during match setup.</p>
                  </div>
                  <div className="club-summary-pills">
                    <span className="count-pill">{clubTeams.length} teams</span>
                    <span className="count-pill">{clubPlayers.length} players</span>
                  </div>
                </div>

                {hasWriteAccess ? (
                  <div className="club-edit-row">
                    <label>
                      Club display name
                      <input
                        aria-label="Club display name"
                        type="text"
                        value={clubDraftName}
                        onChange={(event) => setClubDraftName(event.target.value)}
                      />
                    </label>
                    <div className="entity-actions">
                      <button onClick={handleUpdateClub}>Save club</button>
                      {hasDeleteAccess && (
                        <button className="secondary-button inline-action" onClick={handleDeleteClub}>Delete club</button>
                      )}
                    </div>
                  </div>
                ) : (
                  <p>Sign in as an admin or scorer to edit this club.</p>
                )}
              </section>

              <div className="club-detail-grid">
                <section className="surface-card club-teams-card">
                  <div className="surface-card-header">
                    <div>
                      <p className="surface-section-label">Club → Teams</p>
                      <h2>Teams in {selectedClub.name}</h2>
                    </div>
                  </div>

                  <div className="hierarchy-stack">
                    {clubTeams.map((team) => (
                      <article key={team.teamId} className={`hierarchy-item-card ${selectedTeam?.teamId === team.teamId ? 'selected' : ''}`}>
                        <div className="hierarchy-item-header">
                          <div>
                            <Link className="hierarchy-item-link" to={`/clubs/${selectedClub.clubId}/teams/${team.teamId}`}>
                              {team.name}
                            </Link>
                            <p className="wireframe-copy">Open this team to manage the club player pool in context.</p>
                          </div>
                          {selectedTeam?.teamId === team.teamId && <span className="count-pill">Players open</span>}
                        </div>

                        {hasWriteAccess ? (
                          <div className="hierarchy-item-edit-row">
                            <label>
                              Team name
                              <input
                                aria-label={`Team name for ${team.name}`}
                                type="text"
                                value={teamDrafts[team.teamId] ?? ''}
                                onChange={(event) => setTeamDrafts((currentDrafts) => ({
                                  ...currentDrafts,
                                  [team.teamId]: event.target.value
                                }))}
                              />
                            </label>
                            <div className="entity-actions">
                              <button onClick={() => handleUpdateTeam(team.teamId)}>Save team</button>
                              {hasDeleteAccess && (
                                <button className="secondary-button inline-action" onClick={() => handleDeleteTeam(team)}>Delete team</button>
                              )}
                            </div>
                          </div>
                        ) : null}
                      </article>
                    ))}

                    {clubTeams.length === 0 && <p>No teams belong to this club yet.</p>}
                  </div>

                  {hasWriteAccess ? (
                    <div className="compact-form hierarchy-create-form">
                      <label>
                        Add team to this club
                        <input
                          aria-label="Add team to this club"
                          type="text"
                          value={newTeamName}
                          onChange={(event) => setNewTeamName(event.target.value)}
                        />
                      </label>
                      <button onClick={handleCreateTeam}>Create team</button>
                    </div>
                  ) : (
                    <p>Sign in as an admin or scorer to add teams in this club.</p>
                  )}
                </section>

                <section className="surface-card club-players-card">
                  <div className="surface-card-header">
                    <div>
                      <p className="surface-section-label">Team → Players</p>
                      <h2>{selectedTeam ? `Players available to ${selectedTeam.name}` : 'Select a team to manage players'}</h2>
                      <p className="surface-copy">
                        Players remain attached to the club in the backend, so this panel shows the shared player pool for the selected team context.
                      </p>
                    </div>
                  </div>

                  {!selectedTeam && clubTeams.length > 0 && <p>Choose a team from the left to open its nested player view.</p>}
                  {!selectedTeam && clubTeams.length === 0 && <p>Create a team first, then manage players in that team context.</p>}

                  {selectedTeam && (
                    <>
                      <div className="hierarchy-stack">
                        {clubPlayers.map((player) => (
                          <article key={player.playerId} className="hierarchy-item-card">
                            <div className="hierarchy-item-header">
                              <div>
                                <strong>{player.name}</strong>
                                <p className="wireframe-copy">{selectedClub.name} player pool</p>
                              </div>
                            </div>

                            {hasWriteAccess ? (
                              <div className="hierarchy-item-edit-row">
                                <label>
                                  Player name
                                  <input
                                    aria-label={`Player name for ${player.name}`}
                                    type="text"
                                    value={playerDrafts[player.playerId] ?? ''}
                                    onChange={(event) => setPlayerDrafts((currentDrafts) => ({
                                      ...currentDrafts,
                                      [player.playerId]: event.target.value
                                    }))}
                                  />
                                </label>
                                <div className="entity-actions">
                                  <button onClick={() => handleUpdatePlayer(player.playerId)}>Save player</button>
                                  {hasDeleteAccess && (
                                    <button className="secondary-button inline-action" onClick={() => handleDeletePlayer(player)}>Delete player</button>
                                  )}
                                </div>
                              </div>
                            ) : null}
                          </article>
                        ))}

                        {clubPlayers.length === 0 && <p>No players belong to this club yet.</p>}
                      </div>

                      {hasWriteAccess ? (
                        <div className="compact-form hierarchy-create-form">
                          <label>
                            Add player for this club
                            <input
                              aria-label="Add player for this club"
                              type="text"
                              value={newPlayerName}
                              onChange={(event) => setNewPlayerName(event.target.value)}
                            />
                          </label>
                          <button onClick={handleCreatePlayer}>Create player</button>
                        </div>
                      ) : (
                        <p>Sign in as an admin or scorer to add players in this club.</p>
                      )}
                    </>
                  )}
                </section>
              </div>
            </>
          )}
        </div>
      </div>
    </section>
  );
};

export default ClubsWorkspace;
