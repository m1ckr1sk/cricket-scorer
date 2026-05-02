import React, { useState, useEffect } from 'react';
import { BrowserRouter as Router, Route, Routes, Link } from 'react-router-dom';
import './App.css'

interface Match {
  matchId: number;
  venue: string;
  date: string;
  result: string;
}

interface Team {
  teamId: number;
  name: string;
}

const apiBaseUrl = process.env.REACT_APP_API_BASE_URL ?? 'http://localhost:4000';

async function apiRequest<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(`${apiBaseUrl}/${path}`, {
    headers: {
      'Content-Type': 'application/json'
    },
    ...init
  });

  if (!response.ok) {
    throw new Error(`Request failed with status ${response.status}`);
  }

  return response.json() as Promise<T>;
}

async function apiRequestWithoutContent(path: string, init?: RequestInit): Promise<void> {
  const response = await fetch(`${apiBaseUrl}/${path}`, {
    headers: {
      'Content-Type': 'application/json'
    },
    ...init
  });

  if (!response.ok) {
    throw new Error(`Request failed with status ${response.status}`);
  }
}

const LiveScores: React.FC = () => {
  const [matches, setMatches] = useState<Match[]>([]);

  useEffect(() => {
    const fetchMatches = async () => {
      try {
        const response = await apiRequest<Match[]>('match');
        setMatches(response);
      } catch (error) {
        console.error('Error fetching matches:', error);
      }
    };

    fetchMatches();
    const intervalId = setInterval(fetchMatches, 10000);

    return () => clearInterval(intervalId);
  }, []);

  return (
    <div>
      <h1>Live Cricket Matches</h1>
      {matches.length === 0 && <p>No live matches right now.</p>}
      {matches.map((match, index) => (
        <div key={index}>
          <p>
            <strong>Match {match.matchId}</strong> at <strong>{match.venue}</strong> on <strong>{match.date}</strong>
          </p>
          <p>{match.result}</p>
        </div>
      ))}
    </div>
  );
};


const EditTeams: React.FC = () => {
  const [teamName, setTeamName] = React.useState('');
  const [teams, setTeams] = useState<Team[]>([]);

  useEffect(() => {
    const fetchTeams = async () => {
      try {
        const response = await apiRequest<Team[]>('team');
        setTeams(response);
      } catch (error) {
        console.error('Error fetching teams:', error);
      }
    };

    fetchTeams();
    const intervalId = setInterval(fetchTeams, 10000);

    return () => clearInterval(intervalId);
  }, []);

  const handleDeleteTeam = async (id: number) => {
    try {
      await apiRequestWithoutContent(`team/${id}`, { method: 'DELETE' });
      setTeams((currentTeams) => currentTeams.filter((team) => team.teamId !== id));
    } catch (error) {
      console.error('Error deleting team:', error);
    }
  };

  const handleTeamAdd = (event: React.ChangeEvent<HTMLInputElement>) => {
    setTeamName(event.target.value);
  };

  const handleSave = async () => {
    const trimmedTeamName = teamName.trim();
    if (!trimmedTeamName) {
      return;
    }

    try {
      await apiRequestWithoutContent('team', {
        method: 'POST',
        body: JSON.stringify({ name: trimmedTeamName })
      });

      const updatedTeams = await apiRequest<Team[]>('team');
      setTeams(updatedTeams);
      setTeamName('');
    } catch (error) {
      console.error('Error saving team:', error);
    }
  };

  return (
    <div>
      <h1>Teams</h1>
      <ul>
        {teams.map((team) => (
          <li key={team.teamId}>
            {team.name}
            <button onClick={() => handleDeleteTeam(team.teamId)}>Delete</button>
          </li>
        ))}
      </ul>
      {teams.length === 0 && <p>No teams added yet.</p>}
      <h1>Add Team Name</h1>
      <div>
        <label>
          Team 1:
          <input type="text" value={teamName} onChange={handleTeamAdd} />
        </label>
      </div>
      <button onClick={handleSave}>Save</button>
    </div>
  );
};

const App: React.FC = () => {
  return (
    <Router>
      <nav>
        <ul>
          <li>
            <Link to="/">Live Scores</Link>
          </li>
          <li>
            <Link to="/edit-teams">Edit Teams</Link>
          </li>
        </ul>
      </nav>
      <Routes>
        <Route path="/edit-teams" element={<EditTeams />}>
        </Route>
        <Route path="/" element={<LiveScores />}>
        </Route>
      </Routes>
    </Router>
  );
};

export default App;
