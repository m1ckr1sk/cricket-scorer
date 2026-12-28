import React from 'react';
import { Link, useNavigate, useParams } from 'react-router-dom';
import { apiRequest, apiRequestWithoutContent } from '../../shared/api';
import { AuthSession, canDelete, canWrite } from '../../shared/auth';
import AddForm from './AddForm';
import EditableName from './EditableName';
import { countOf, isNameTaken, maxNameLength, parseNames, splitNewNames } from './names';
import { useClubData } from './useClubData';

const ClubPage: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  const clubId = Number(useParams().clubId);
  const navigate = useNavigate();
  const { data, loadError, reload } = useClubData();
  const hasWriteAccess = canWrite(authSession);
  const hasDeleteAccess = canDelete(authSession);

  const club = data?.clubs.find((item) => item.clubId === clubId);
  const teams = data?.teams.filter((team) => team.clubId === clubId) ?? [];
  const players = data?.players.filter((player) => player.clubId === clubId) ?? [];

  const addTeam = async (name: string) => {
    if (isNameTaken(name, teams)) {
      throw new Error(`This club already has a team called ${name}.`);
    }

    await apiRequest('team', { method: 'POST', body: JSON.stringify({ name, clubId }) });
    await reload();
    return `${name} added.`;
  };

  const addPlayers = async (text: string) => {
    const names = parseNames(text);
    const tooLong = names.find((name) => name.length > maxNameLength);
    if (tooLong) {
      throw new Error(`Names can be up to ${maxNameLength} characters. Put each player on their own line.`);
    }

    // Players with the same name could not be told apart when scoring.
    const { added, skipped } = splitNewNames(names, players);
    if (added.length === 0) {
      throw new Error(skipped.length === 1
        ? `${skipped[0]} is already in this club. If this is someone else, add an initial or nickname.`
        : 'Those players are already in this club.');
    }

    await apiRequest('player/bulk', { method: 'POST', body: JSON.stringify({ clubId, names: added }) });
    await reload();

    const addedMessage = added.length === 1 ? `${added[0]} added.` : `${added.length} players added.`;
    return skipped.length === 0 ? addedMessage : `${addedMessage} Skipped because the name is already there: ${skipped.join(', ')}.`;
  };

  const rename = (path: string) => async (name: string) => {
    await apiRequestWithoutContent(path, { method: 'PUT', body: JSON.stringify({ name, clubId }) });
    await reload();
  };

  const remove = (path: string) => async () => {
    await apiRequestWithoutContent(path, { method: 'DELETE' });
    await reload();
  };

  const removeClub = async () => {
    await apiRequestWithoutContent(`club/${clubId}`, { method: 'DELETE' });
    navigate('/clubs');
  };

  return (
    <section className="page-section wireframe-page">
      <Link className="text-link" to="/clubs">← All clubs</Link>

      {loadError && <p className="status-banner error-banner" role="alert">{loadError}</p>}
      {!data && !loadError && <p>Loading club...</p>}
      {data && !club && <h1>Club not found</h1>}

      {club && (
        <>
          <div className="club-heading">
            <EditableName
              name={club.name}
              kind="club"
              canRename={hasWriteAccess}
              canDelete={hasDeleteAccess}
              onRename={rename(`club/${clubId}`)}
              onDelete={removeClub}
            >
              <h1>{club.name}</h1>
            </EditableName>
            {!hasWriteAccess && <p>Sign in as an admin or scorer to make changes.</p>}
            {hasWriteAccess && teams.length > 0 && players.length > 0 && (
              <p>Teams and players ready? <Link className="text-link" to="/match-setup">Set up a match</Link></p>
            )}
          </div>

          <div className="club-columns">
            <section className="surface-card" aria-labelledby="teams-heading">
              <div className="surface-card-header">
                <h2 id="teams-heading">Teams</h2>
                <span className="count-pill">{countOf(teams.length, 'team')}</span>
              </div>
              <AddForm canEdit={hasWriteAccess} label="New team" placeholder="For example, 1st XI" buttonLabel="Add team" onAdd={addTeam} />
              {teams.length === 0 && <p>No teams yet.</p>}
              <ul className="name-list">
                {teams.map((team) => (
                  <li key={team.teamId}>
                    <EditableName
                      name={team.name}
                      kind="team"
                      canRename={hasWriteAccess}
                      canDelete={hasDeleteAccess}
                      onRename={rename(`team/${team.teamId}`)}
                      onDelete={remove(`team/${team.teamId}`)}
                    />
                  </li>
                ))}
              </ul>
            </section>

            <section className="surface-card" aria-labelledby="players-heading">
              <div className="surface-card-header">
                <div>
                  <h2 id="players-heading">Players</h2>
                  <p className="surface-copy">Anyone here can be picked for any of the club&apos;s teams.</p>
                </div>
                <span className="count-pill">{countOf(players.length, 'player')}</span>
              </div>
              <AddForm
                canEdit={hasWriteAccess}
                multiline
                label="New players"
                placeholder={'Alex Smith\nSam Jones'}
                hint="One name per line. You can paste a whole squad."
                buttonLabel="Add players"
                onAdd={addPlayers}
              />
              {players.length === 0 && <p>No players yet.</p>}
              <ul className="name-list">
                {players.map((player) => (
                  <li key={player.playerId}>
                    <EditableName
                      name={player.name}
                      kind="player"
                      canRename={hasWriteAccess}
                      canDelete={hasDeleteAccess}
                      onRename={rename(`player/${player.playerId}`)}
                      onDelete={remove(`player/${player.playerId}`)}
                    />
                  </li>
                ))}
              </ul>
            </section>
          </div>
        </>
      )}
    </section>
  );
};

export default ClubPage;
