import React, { useState, useEffect } from 'react';
import { BrowserRouter as Router, Route, Routes, Link } from 'react-router-dom';
import axios from 'axios';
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

const LiveScores: React.FC = () => {
  const [matches, setMatches] = useState<Match[]>([]);
  const client = axios.create({
    baseURL: 'http://localhost:4000/'
  });

  useEffect(() => {
    // Fetch cricket matches from the API
    const fetchMatches = async () => {
      try {
        const response = await client.get("match");
        setMatches(response.data);
      } catch (error) {
        console.error('Error fetching matches:', error);
      }
    };

    fetchMatches();
    const intervalId = setInterval(fetchMatches, 10000); // Fetch scores every 10 seconds

    return () => clearInterval(intervalId);
  }, []);

  return (
    <div>
      <h1>Live Cricket Matches</h1>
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
  const client = axios.create({
    baseURL: 'http://localhost:4000/'
  });

  useEffect(() => {
    // Fetch cricket matches from the API
    const fetchTeams = async () => {
      try {
        const response = await client.get("team");
        setTeams(response.data);
      } catch (error) {
        console.error('Error fetching matches:', error);
      }
    };

    fetchTeams();
    const intervalId = setInterval(fetchTeams, 10000); // Fetch scores every 10 seconds

    return () => clearInterval(intervalId);
  }, []);

  const handleDeleteTeam = (id: number) => {
    // Save the edited team names to the API (you'll need to implement this)
    const deleteTeam = async () => {
      console.log('DELETING:' + id);
      const dataToSend = {
        teamId: id
      };
      await client.delete("team/"+ id).then((response) => {
        console.log('DELETE request successful!', response.data);
        // Do something with the response data here
      }).catch((error) => {
        console.error('Error sending POST request:', error);
        // Handle the error here
      });
    };

    console.log('Saving team name...');
    console.log('Team:', teamName);
    deleteTeam();
  };

  const handleTeamAdd = (event: React.ChangeEvent<HTMLInputElement>) => {
    setTeamName(event.target.value);
  };

  const handleSave = () => {
    // Save the edited team names to the API (you'll need to implement this)
    const saveTeam = async () => {
      console.log('POSTING:' + teamName);
      const dataToSend = {
        name: teamName
      };
      await client.post("team", dataToSend).then((response) => {
        console.log('POST request successful!', response.data);
        // Do something with the response data here
      }).catch((error) => {
        console.error('Error sending POST request:', error);
        // Handle the error here
      });
    };

    console.log('Saving team name...');
    console.log('Team:', teamName);
    saveTeam();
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
