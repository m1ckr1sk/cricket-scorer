import React, { useState } from 'react';
import { apiRequest } from '../api';
import {
  AuthSession,
  LoginResponse,
  clearStoredAuth,
  setStoredAuth
} from './index';

const AuthPanel: React.FC<{
  authSession: AuthSession | null;
  onAuthChanged: (authSession: AuthSession | null) => void;
}> = ({ authSession, onAuthChanged }) => {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [errorMessage, setErrorMessage] = useState<string | null>(null);

  const handleLogin = async () => {
    try {
      const response = await apiRequest<LoginResponse>('auth/login', {
        method: 'POST',
        body: JSON.stringify({
          username: username.trim(),
          password
        }),
        headers: {
          'Content-Type': 'application/json'
        }
      });

      setStoredAuth(response);
      onAuthChanged(response);
      setUsername('');
      setPassword('');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const handleLogout = () => {
    clearStoredAuth();
    onAuthChanged(null);
    setErrorMessage(null);
  };

  if (authSession) {
    return (
      <div className="auth-panel authenticated">
        <div className="auth-session-summary">
          <strong>{authSession.username}</strong>
          <span>{authSession.role}</span>
        </div>
        <button className="secondary-button inline-action auth-action" onClick={handleLogout}>Sign out</button>
      </div>
    );
  }

  return (
    <div className="auth-panel">
      <div className="auth-fields">
        <input
          aria-label="Username"
          placeholder="Username"
          value={username}
          onChange={(event) => setUsername(event.target.value)}
        />
        <input
          aria-label="Password"
          type="password"
          placeholder="Password"
          value={password}
          onChange={(event) => setPassword(event.target.value)}
        />
      </div>
      <button className="auth-action" onClick={handleLogin}>Sign in</button>
      {errorMessage && <p className="auth-error">{errorMessage}</p>}
    </div>
  );
};

export default AuthPanel;
