import React from 'react';
import { BrowserRouter as Router, Link } from 'react-router-dom';
import './App.css';
import AppRoutes from './app/routes';
import AuthPanel from './shared/auth/AuthPanel';
import { useAuthSession } from './shared/auth/useAuthSession';
import ServiceGate from './shared/availability/ServiceGate';

const App: React.FC = () => {
  const { authSession, isExpired, changeAuthSession } = useAuthSession();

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
            {/* The key clears any typed passwords when someone signs in or out. */}
            <AuthPanel
              key={authSession ? 'signed-in' : 'signed-out'}
              authSession={authSession}
              isExpired={isExpired}
              onAuthChanged={changeAuthSession}
            />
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
