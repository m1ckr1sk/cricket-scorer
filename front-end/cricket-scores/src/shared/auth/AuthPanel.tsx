import React, { useState } from 'react';
import { apiRequest, apiRequestWithoutContent } from '../api';
import {
  AuthSession,
  LoginResponse,
  clearStoredAuth,
  setStoredAuth
} from './index';

const AuthPanel: React.FC<{
  authSession: AuthSession | null;
  isExpired?: boolean;
  onAuthChanged: (authSession: AuthSession | null) => void;
}> = ({ authSession, isExpired = false, onAuthChanged }) => {
  const [username, setUsername] = useState('');
  const [password, setPassword] = useState('');
  const [newPassword, setNewPassword] = useState('');
  const [isChangingPassword, setIsChangingPassword] = useState(false);
  const [passwordChanged, setPasswordChanged] = useState(false);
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

  const closePasswordForm = () => {
    setIsChangingPassword(false);
    setPassword('');
    setNewPassword('');
    setErrorMessage(null);
  };

  const handlePasswordChange = async (event: React.FormEvent) => {
    event.preventDefault();
    try {
      await apiRequestWithoutContent('auth/password', {
        method: 'POST',
        body: JSON.stringify({ currentPassword: password, newPassword })
      });
      closePasswordForm();
      setPasswordChanged(true);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const handleLogout = () => {
    clearStoredAuth();
    onAuthChanged(null);
    closePasswordForm();
    setPasswordChanged(false);
  };

  if (authSession && isChangingPassword) {
    return (
      <form className="auth-panel" onSubmit={handlePasswordChange}>
        <div className="auth-fields">
          <input
            aria-label="Current password"
            type="password"
            autoComplete="current-password"
            placeholder="Current password"
            required
            value={password}
            onChange={(event) => setPassword(event.target.value)}
          />
          <input
            aria-label="New password"
            type="password"
            autoComplete="new-password"
            placeholder="New password (12 or more)"
            required
            minLength={12}
            maxLength={72}
            value={newPassword}
            onChange={(event) => setNewPassword(event.target.value)}
          />
        </div>
        <button type="submit" className="auth-action">Save password</button>
        <button type="button" className="secondary-button inline-action auth-action" onClick={closePasswordForm}>Cancel</button>
        {errorMessage && <p className="auth-error" role="alert">{errorMessage}</p>}
      </form>
    );
  }

  if (authSession) {
    return (
      <div className="auth-panel authenticated">
        <div className="auth-session-summary">
          <strong>{authSession.username}</strong>
          <span>{authSession.role}</span>
        </div>
        <button
          className="secondary-button inline-action auth-action"
          onClick={() => {
            setPasswordChanged(false);
            setIsChangingPassword(true);
          }}
        >
          Change password
        </button>
        <button className="secondary-button inline-action auth-action" onClick={handleLogout}>Sign out</button>
        {passwordChanged && <p role="status">Password changed.</p>}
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
      {isExpired && !errorMessage && (
        <p className="auth-error auth-expired" role="alert">Your sign-in has expired. Sign in again to carry on where you left off.</p>
      )}
    </div>
  );
};

export default AuthPanel;
