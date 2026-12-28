import React from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { apiRequest } from '../../shared/api';
import { AuthSession, canWrite } from '../../shared/auth';
import AddForm from './AddForm';
import { countOf, isNameTaken } from './names';
import { useClubData } from './useClubData';

const ClubsPage: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  const navigate = useNavigate();
  const { data, loadError } = useClubData();
  const hasWriteAccess = canWrite(authSession);

  const addClub = async (name: string) => {
    if (isNameTaken(name, data?.clubs ?? [])) {
      throw new Error(`There is already a club called ${name}.`);
    }

    const response = await apiRequest<{ clubId: number }>('club', { method: 'POST', body: JSON.stringify({ name }) });
    navigate(`/clubs/${response.clubId}`);
    return `${name} added.`;
  };

  return (
    <section className="page-section wireframe-page">
      <div>
        <h1>Clubs</h1>
        <p className="wireframe-copy">Open a club to see or change its teams and players.</p>
      </div>

      {loadError && <p className="status-banner error-banner" role="alert">{loadError}</p>}

      {hasWriteAccess ? null : <p>Sign in as an admin or scorer to add or change clubs.</p>}
      <div className="surface-card" hidden={!hasWriteAccess}>
        <AddForm canEdit={hasWriteAccess} label="New club" placeholder="Club name" buttonLabel="Add club" onAdd={addClub} />
      </div>

      {!data && !loadError && <p>Loading clubs...</p>}
      {data?.clubs.length === 0 && <p>{hasWriteAccess ? 'No clubs yet. Add your first one above.' : 'No clubs yet.'}</p>}

      <ul className="club-list">
        {data?.clubs.map((club) => (
          <li key={club.clubId}>
            <Link className="club-link" to={`/clubs/${club.clubId}`}>
              <strong>{club.name}</strong>
              <small>
                {countOf(data.teams.filter((team) => team.clubId === club.clubId).length, 'team')}
                {' · '}
                {countOf(data.players.filter((player) => player.clubId === club.clubId).length, 'player')}
              </small>
            </Link>
          </li>
        ))}
      </ul>
    </section>
  );
};

export default ClubsPage;
