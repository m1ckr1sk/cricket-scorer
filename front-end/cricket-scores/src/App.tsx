import React, { useState } from 'react';
import { BrowserRouter as Router, Link } from 'react-router-dom';
import './App.css';
import AppRoutes from './app/routes';
import AuthPanel from './shared/auth/AuthPanel';
import { AuthSession, getStoredAuth } from './shared/auth';
import ServiceGate from './shared/availability/ServiceGate';

const App: React.FC = () => {
  const [authSession, setAuthSession] = useState<AuthSession | null>(() => getStoredAuth());

  return (
    <ServiceGate>
      <Router>
        <div className="app-shell">
          <header className="top-nav">
            <div className="brand-mark">cricket-scorer</div>
            <nav>
              <ul>
                <li>
                  <Link to="/match-setup">Setup</Link>
                </li>
                <li>
                  <Link to="/clubs">Clubs</Link>
                </li>
                <li>
                  <Link to="/">Scoring</Link>
                </li>
                <li>
                  <Link to="/match-summaries">Summary</Link>
                </li>
                <li>
                  <Link to="/analytics">Stats</Link>
                </li>
              </ul>
            </nav>
            <AuthPanel authSession={authSession} onAuthChanged={setAuthSession} />
          </header>
          <main className="main-content">
            <AppRoutes authSession={authSession} />
          </main>
        </div>
      </Router>
    </ServiceGate>
  );
};

export default App;
