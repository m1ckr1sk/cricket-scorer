import React, { ChangeEvent, useEffect, useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import { apiRequest } from '../../shared/api';
import { AuthSession, canWrite } from '../../shared/auth';
import { Match } from '../../shared/api';
import { Player, Team } from '../reference-data/types';
import {
  buildCricsheetImportPreview,
  checkCricsheetSize,
  buildSetupRequest,
  createEmptyMatchSetupForm,
  getEligiblePlayers,
  getTeamName,
  isJsonFile,
  parseCricsheetJson,
  readTextFile,
  toMatchSetupFormState
} from './helpers';
import { CricsheetImportPreview, MatchSetupFormState, MatchSetupResponse } from './types';

const MatchSetup: React.FC<{ authSession: AuthSession | null }> = ({ authSession }) => {
  const hasWriteAccess = canWrite(authSession);
  const isAnonymousUser = authSession === null;
  const [activeFlow, setActiveFlow] = useState<'setup' | 'import'>('setup');
  const [matches, setMatches] = useState<Match[]>([]);
  const [teams, setTeams] = useState<Team[]>([]);
  const [players, setPlayers] = useState<Player[]>([]);
  const [selectedMatchId, setSelectedMatchId] = useState<number | null>(null);
  const [form, setForm] = useState<MatchSetupFormState>(createEmptyMatchSetupForm());
  const [validationErrors, setValidationErrors] = useState<string[]>([]);
  const [canStart, setCanStart] = useState(false);
  const [isLocked, setIsLocked] = useState(false);
  const isSetupLocked = !hasWriteAccess || isLocked;
  const [statusMessage, setStatusMessage] = useState<string | null>(null);
  const [errorMessage, setErrorMessage] = useState<string | null>(null);
  const [cricsheetPreview, setCricsheetPreview] = useState<CricsheetImportPreview | null>(null);
  const [isImportingCricsheet, setIsImportingCricsheet] = useState(false);

  const teamNameById = useMemo(() => {
    return new Map(teams.map((team) => [team.teamId, team.name]));
  }, [teams]);

  const knownVenues = useMemo(() => {
    return Array.from(new Set(matches
      .map((match) => (match.venue ?? '').trim())
      .filter((venue) => venue.length > 0)));
  }, [matches]);

  const loadMatches = async () => {
    const response = await apiRequest<Match[]>('match');
    setMatches(response);
  };

  const loadTeams = async () => {
    const response = await apiRequest<Team[]>('team');
    setTeams(response);
  };

  const loadPlayers = async () => {
    const response = await apiRequest<Player[]>('player');
    setPlayers(response);
  };

  useEffect(() => {
    const loadInitialData = async () => {
      try {
        await Promise.all([loadMatches(), loadTeams(), loadPlayers()]);
      } catch (error) {
        console.error('Error loading match setup references:', error);
        setErrorMessage((error as Error).message);
      }
    };

    loadInitialData();
  }, []);

  const applySetupResponse = (response: MatchSetupResponse) => {
    setSelectedMatchId(response.match.matchId);
    setForm(toMatchSetupFormState(response));
    setValidationErrors(response.validationErrors);
    setCanStart(response.canStart);
    setIsLocked(Boolean(response.isLocked));
  };

  const handleLoadSetup = async (matchId: number) => {
    try {
      const response = await apiRequest<MatchSetupResponse>(`match/${matchId}/setup`);
      applySetupResponse(response);
      setStatusMessage(`Loaded setup for ${response.match.name || `match ${response.match.matchId}`}.`);
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
    }
  };

  const handleNewMatch = () => {
    setActiveFlow('setup');
    setSelectedMatchId(null);
    setForm(createEmptyMatchSetupForm());
    setValidationErrors([]);
    setCanStart(false);
    setIsLocked(false);
    setCricsheetPreview(null);
    setStatusMessage('Creating a new match setup.');
    setErrorMessage(null);
  };

  const handleCricsheetUpload = async (event: ChangeEvent<HTMLInputElement>) => {
    const file = event.target.files?.[0];
    event.target.value = '';

    if (!file) {
      return;
    }

    try {
      if (!isJsonFile(file)) {
        throw new Error('Please choose a Cricsheet .json file.');
      }

      const text = await readTextFile(file);
      const document = parseCricsheetJson(text);
      checkCricsheetSize(file.name, document);

      setActiveFlow('import');
      setCricsheetPreview(buildCricsheetImportPreview(file.name, document));
      setStatusMessage(`Loaded ${file.name}. Review the preview before importing the match.`);
      setErrorMessage(null);
    } catch (error) {
      setCricsheetPreview(null);
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const handleCancelCricsheetImport = () => {
    setActiveFlow('setup');
    setCricsheetPreview(null);
    setStatusMessage('Cancelled Cricsheet import preview.');
    setErrorMessage(null);
  };

  const handleConfirmCricsheetImport = async () => {
    if (!cricsheetPreview) {
      return;
    }

    try {
      setIsImportingCricsheet(true);
      const response = await apiRequest<{ matchId?: number; MatchId?: number }>('match/cricsheet', {
        method: 'POST',
        body: JSON.stringify(cricsheetPreview.document)
      });
      const importedMatchId = response.matchId ?? response.MatchId;

      await loadMatches();
      setActiveFlow('setup');
      setCricsheetPreview(null);
      setSelectedMatchId(null);
      setValidationErrors([]);
      setCanStart(false);
      setIsLocked(false);
      setStatusMessage(`Imported ${cricsheetPreview.fileName} as match ${importedMatchId}.`);
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    } finally {
      setIsImportingCricsheet(false);
    }
  };

  const updateForm = (field: keyof MatchSetupFormState, value: string | number[] | boolean) => {
    setForm((currentForm) => ({
      ...currentForm,
      [field]: value
    }));
  };

  const handleTeamChange = (side: 'home' | 'away', nextTeamId: string) => {
    const teamField = side === 'home' ? 'homeTeamId' : 'awayTeamId';
    const playerField = side === 'home' ? 'homeTeamPlayerIds' : 'awayTeamPlayerIds';
    const captainField = side === 'home' ? 'homeCaptainId' : 'awayCaptainId';
    const wicketKeeperField = side === 'home' ? 'homeWicketKeeperId' : 'awayWicketKeeperId';

    setForm((currentForm) => {
      const eligiblePlayerIds = new Set(
        getEligiblePlayers(players, teams, nextTeamId ? Number(nextTeamId) : undefined).map((player) => player.playerId)
      );
      const updatedSelections = currentForm[playerField].filter((playerId) => eligiblePlayerIds.has(playerId));
      const selectedHomeTeamId = side === 'home' ? nextTeamId : currentForm.homeTeamId;
      const selectedAwayTeamId = side === 'away' ? nextTeamId : currentForm.awayTeamId;

      return {
        ...currentForm,
        [teamField]: nextTeamId,
        [playerField]: updatedSelections,
        [captainField]: eligiblePlayerIds.has(Number(currentForm[captainField])) ? currentForm[captainField] : '',
        [wicketKeeperField]: eligiblePlayerIds.has(Number(currentForm[wicketKeeperField])) ? currentForm[wicketKeeperField] : '',
        tossWinnerTeamId: [selectedHomeTeamId, selectedAwayTeamId].includes(currentForm.tossWinnerTeamId)
          ? currentForm.tossWinnerTeamId
          : ''
      };
    });
  };

  const toggleSelection = (side: 'home' | 'away', playerId: number) => {
    const playerField = side === 'home' ? 'homeTeamPlayerIds' : 'awayTeamPlayerIds';
    const captainField = side === 'home' ? 'homeCaptainId' : 'awayCaptainId';
    const wicketKeeperField = side === 'home' ? 'homeWicketKeeperId' : 'awayWicketKeeperId';
    const maxPlayersPerSide = Math.max(1, Number(form.playersPerSide) || 11);

    setForm((currentForm) => {
      const existingSelections = currentForm[playerField];
      const isSelected = existingSelections.includes(playerId);
      if (!isSelected && existingSelections.length >= maxPlayersPerSide)
        return currentForm;

      const updatedSelections = isSelected
        ? existingSelections.filter((existingPlayerId) => existingPlayerId !== playerId)
        : [...existingSelections, playerId];

      const updatedForm: MatchSetupFormState = {
        ...currentForm,
        [playerField]: updatedSelections
      };

      if (!updatedSelections.includes(Number(updatedForm[captainField]))) {
        updatedForm[captainField] = '';
      }

      if (!updatedSelections.includes(Number(updatedForm[wicketKeeperField]))) {
        updatedForm[wicketKeeperField] = '';
      }

      return updatedForm;
    });
  };

  const handleSaveSetup = async () => {
    try {
      const requestBody = buildSetupRequest(form);
      const response = selectedMatchId === null
        ? await apiRequest<MatchSetupResponse>('match/setup', {
            method: 'POST',
            body: JSON.stringify(requestBody)
          })
        : await apiRequest<MatchSetupResponse>(`match/${selectedMatchId}/setup`, {
            method: 'PUT',
            body: JSON.stringify(requestBody)
          });

      applySetupResponse(response);
      await loadMatches();
      setStatusMessage(response.isLocked
        ? 'Match details saved.'
        : response.canStart
          ? 'Match setup saved and ready to start.'
          : 'Match setup saved. Resolve the validation items before starting play.');
      setErrorMessage(null);
    } catch (error) {
      setErrorMessage((error as Error).message);
      setStatusMessage(null);
    }
  };

  const selectedHomeTeamId = form.homeTeamId ? Number(form.homeTeamId) : undefined;
  const selectedAwayTeamId = form.awayTeamId ? Number(form.awayTeamId) : undefined;
  const playersPerSide = Math.max(1, Number(form.playersPerSide) || 11);

  const renderSelectionPanel = (
    label: string,
    playerIds: number[],
    captainId: string,
    wicketKeeperId: string,
    side: 'home' | 'away',
    badgeLabel: string,
    accentClassName: string
  ) => {
    const teamId = side === 'home' ? selectedHomeTeamId : selectedAwayTeamId;
    const eligiblePlayers = getEligiblePlayers(players, teams, teamId);
    const selectedPlayers = eligiblePlayers.filter((player) => playerIds.includes(player.playerId));
    const teamName = side === 'home'
      ? getTeamName(teams, selectedHomeTeamId)
      : getTeamName(teams, selectedAwayTeamId);
    const teamClubName = teams.find((team) => team.teamId === teamId)?.clubName;

    return (
      <section className={`selection-panel wireframe-selection-panel ${accentClassName}`}>
        <div className="selection-panel-banner">
          <div className={`team-badge ${accentClassName}`}>{badgeLabel}</div>
          <div>
            <p className="surface-section-label">{label}</p>
            <h3>{teamName}</h3>
            {teamClubName && <p className="selection-club-label">{teamClubName}</p>}
          </div>
        </div>
        <div className="selection-panel-meta">
          <h4>Playing XI</h4>
          <span className={`count-pill ${accentClassName}`}>{playerIds.length} / {playersPerSide}</span>
        </div>
        <div className="selection-list wireframe-selection-list">
          {eligiblePlayers.map((player) => {
            const isSelected = playerIds.includes(player.playerId);
            const isCaptain = captainId === player.playerId.toString();
            const isWicketKeeper = wicketKeeperId === player.playerId.toString();

            return (
              <label key={`${label}-${player.playerId}`} className={`player-slot ${isSelected ? 'selected' : ''}`}>
                <div className="player-slot-main">
                  <span className="player-slot-order">{player.playerId}</span>
          {hasWriteAccess ? (
            <input
              type="checkbox"
              checked={isSelected}
              disabled={isLocked}
              onChange={() => toggleSelection(side, player.playerId)}
            />
          ) : (
            <span className="player-slot-readonly-indicator">{isSelected ? 'Selected' : 'Available'}</span>
          )}
                  <span className="player-slot-name">{player.name}</span>
                </div>
                {isSelected && (
                  <div className="player-slot-tags">
                    {isCaptain && <span className="role-chip">Captain</span>}
                    {isWicketKeeper && <span className="role-chip">Wicket Keeper</span>}
                  </div>
                )}
              </label>
            );
          })}
        </div>
        {hasWriteAccess ? (
          <div className="selection-role-grid wireframe-role-grid">
            <label>
              Captain
              <select
                value={captainId}
                disabled={isLocked}
                onChange={(event) => updateForm(side === 'home' ? 'homeCaptainId' : 'awayCaptainId', event.target.value)}
              >
                <option value="">Select captain</option>
                {selectedPlayers.map((player) => (
                  <option key={`${label}-captain-${player.playerId}`} value={player.playerId}>
                    {player.name}
                  </option>
                ))}
              </select>
            </label>
            <label>
              Wicket keeper
              <select
                value={wicketKeeperId}
                disabled={isLocked}
                onChange={(event) => updateForm(side === 'home' ? 'homeWicketKeeperId' : 'awayWicketKeeperId', event.target.value)}
              >
                <option value="">Select wicket keeper</option>
                {selectedPlayers.map((player) => (
                  <option key={`${label}-keeper-${player.playerId}`} value={player.playerId}>
                    {player.name}
                  </option>
                ))}
              </select>
            </label>
          </div>
        ) : null}
      </section>
    );
  };

  return (
    <section className="page-section wireframe-page">
      <div className="wireframe-header">
        <div>
          <p className="wireframe-kicker">Setup</p>
          <h1>Match Setup MVP</h1>
          <p className="wireframe-copy">Configure the fixture, then build both playing elevens in the same branded setup flow.</p>
        </div>
        {hasWriteAccess && (
          <div className="header-actions">
            <label className="pill-action upload-action" htmlFor="cricsheet-upload-input">
              Upload Cricsheet JSON
            </label>
            <input
              id="cricsheet-upload-input"
              type="file"
              accept=".json,application/json"
              onChange={handleCricsheetUpload}
              hidden
              aria-label="Upload Cricsheet JSON file"
            />
            <button className="pill-action" onClick={handleNewMatch}>New Match</button>
          </div>
        )}
      </div>

      {statusMessage && <p className="status-banner success-banner">{statusMessage}</p>}
      {errorMessage && <p className="status-banner error-banner">{errorMessage}</p>}
      {isAnonymousUser && (
        <div className="surface-card">
          <div className="surface-card-header">
            <div>
              <p className="surface-section-label">Access required</p>
              <h2>Sign in to edit match setups</h2>
            </div>
          </div>
          <p className="surface-copy">Match setup changes are only available to signed-in admins and scorers.</p>
        </div>
      )}

      <div className="game-configuration-layout">
        <aside className="hero-card">
          <div className="hero-card-image">
            <div className="hero-card-overlay">
              <span className="hero-card-tag">New Match</span>
              <p>Configure your stadium settings and match rules before selecting both playing elevens.</p>
            </div>
          </div>
          <div className="hero-tip">
            <strong>Pro Tip</strong>
            <p>Use the same setup flow to lock in format, toss context, and starting squads before scoring begins.</p>
          </div>
          {hasWriteAccess && (
            <div className="surface-card compact-sidebar">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Saved setups</p>
                  <h2>Existing matches</h2>
                </div>
              </div>
              <ul className="match-list">
                {matches.map((match) => (
                  <li key={match.matchId}>
                    <button className="secondary-button" onClick={() => handleLoadSetup(match.matchId)}>
                      <span>{match.name || `Match ${match.matchId}`}</span>
                      <small>{match.status ?? 'Draft'} · {getTeamName(teams, match.homeTeamId)} vs {getTeamName(teams, match.awayTeamId)}</small>
                    </button>
                  </li>
                ))}
              </ul>
              {matches.length === 0 && <p>No matches configured yet.</p>}
            </div>
          )}
        </aside>

        <div className="content-stack">
          {activeFlow === 'import' && cricsheetPreview && hasWriteAccess ? (
                <div className="surface-card cricsheet-preview-card">
                  <div className="surface-card-header">
                    <div>
                      <p className="surface-section-label">Cricsheet import</p>
                      <h2>Preview before import</h2>
                      <p className="surface-copy">Confirm the uploaded match details before saving them to the match database.</p>
                    </div>
                  </div>
                  <div className="cricsheet-preview-grid">
                    <div className="cricsheet-preview-panel">
                      <p className="surface-section-label">Match</p>
                      <h3>{cricsheetPreview.matchTitle}</h3>
                      <dl className="cricsheet-meta-list">
                        <div>
                          <dt>File</dt>
                          <dd>{cricsheetPreview.fileName}</dd>
                        </div>
                        <div>
                          <dt>Format</dt>
                          <dd>{cricsheetPreview.matchType}</dd>
                        </div>
                        <div>
                          <dt>Venue</dt>
                          <dd>{cricsheetPreview.venue}</dd>
                        </div>
                        <div>
                          <dt>Dates</dt>
                          <dd>{cricsheetPreview.dates.length > 0 ? cricsheetPreview.dates.join(', ') : 'No dates supplied'}</dd>
                        </div>
                        <div>
                          <dt>Toss</dt>
                          <dd>{cricsheetPreview.tossSummary}</dd>
                        </div>
                        <div>
                          <dt>Result</dt>
                          <dd>{cricsheetPreview.resultSummary}</dd>
                        </div>
                      </dl>
                    </div>
                    <div className="cricsheet-preview-panel">
                      <p className="surface-section-label">Teams and players</p>
                      <div className="cricsheet-team-grid">
                        {cricsheetPreview.teams.map((team) => (
                          <section key={team.name} className="cricsheet-team-card">
                            <h3>{team.name}</h3>
                            <p className="selection-club-label">{team.players.length} players listed</p>
                            <ul className="entity-list cricsheet-player-list">
                              {team.players.map((player) => (
                                <li key={`${team.name}-${player}`}>{player}</li>
                              ))}
                            </ul>
                          </section>
                        ))}
                      </div>
                    </div>
                  </div>
                  <div className="cricsheet-preview-panel">
                    <p className="surface-section-label">Innings</p>
                    <div className="cricsheet-innings-grid">
                      {cricsheetPreview.innings.map((innings) => (
                        <article key={`${innings.inningsNumber}-${innings.teamName}`} className="cricsheet-innings-card">
                          <h3>Innings {innings.inningsNumber}</h3>
                          <p>{innings.teamName}</p>
                          <span className="entity-meta">
                            {innings.totalRuns} runs · {innings.wickets} wickets · {innings.deliveryCount} deliveries across {innings.overCount} overs
                          </span>
                        </article>
                      ))}
                    </div>
                  </div>
                  <div className="form-actions-row">
                    <button className="secondary-text-button" onClick={handleCancelCricsheetImport}>Cancel Import</button>
                    <button onClick={handleConfirmCricsheetImport} disabled={isImportingCricsheet}>
                      {isImportingCricsheet ? 'Importing...' : 'Import Cricsheet Match'}
                    </button>
                    <button className="secondary-text-button" onClick={handleNewMatch}>Switch to New Match Setup</button>
                  </div>
                </div>
              ) : (
                <>
                  {!isAnonymousUser && (
                    <div className="surface-card game-config-card">
                      <div className="surface-card-header">
                        <div>
                          <p className="surface-section-label">Game configuration</p>
                          <h2>{selectedMatchId ? 'Edit match setup' : 'Create match setup'}</h2>
                          <p className="surface-copy">Enter match details to begin the scoring session.</p>
                        </div>
                      </div>
                      {isLocked && (
                        <p className="status-banner warning-banner">
                          Scoring has started, so the teams, players, toss and rules are locked: the recorded deliveries depend on them.
                          You can still change the name, venue, date, start time, ball type, pitch and weather.
                        </p>
                      )}
                      <div className="wireframe-form-grid">
                        <label>
                          Match name
                          <input maxLength={100} disabled={!hasWriteAccess} value={form.name} onChange={(event) => updateForm('name', event.target.value)} />
                        </label>
                        <label>
                          Match type
                          <select disabled={isSetupLocked} value={form.matchType} onChange={(event) => updateForm('matchType', event.target.value)}>
                            <option value="T20">T20</option>
                            <option value="ODI">ODI</option>
                            <option value="Test">Test</option>
                            <option value="Custom">Custom</option>
                          </select>
                        </label>
                        <label>
                          Overs per innings
                          <input
                            type="number"
                            min="1"
                            disabled={isSetupLocked}
                            value={form.oversPerInnings}
                            onChange={(event) => updateForm('oversPerInnings', event.target.value)}
                          />
                        </label>
                        <label>
                          Players per side
                          <input
                            type="number"
                            min="1"
                            max="15"
                            disabled={isSetupLocked}
                            value={form.playersPerSide}
                            onChange={(event) => updateForm('playersPerSide', event.target.value)}
                          />
                        </label>
                        <label>
                          Balls per over
                          <input
                            type="number"
                            min="1"
                            max="12"
                            disabled={isSetupLocked}
                            value={form.ballsPerOver}
                            onChange={(event) => updateForm('ballsPerOver', event.target.value)}
                          />
                        </label>
                        <label>
                          Venue
                          <input
                            list="known-venues"
                            maxLength={100}
                            disabled={!hasWriteAccess}
                            value={form.venue}
                            onChange={(event) => updateForm('venue', event.target.value)}
                          />
                          <datalist id="known-venues">
                            {knownVenues.map((venueName) => (
                              <option key={venueName} value={venueName} />
                            ))}
                          </datalist>
                        </label>
                        <label>
                          Men&apos;s or women&apos;s
                          <select disabled={isSetupLocked} value={form.gender} onChange={(event) => updateForm('gender', event.target.value)}>
                            <option value="male">Men&apos;s</option>
                            <option value="female">Women&apos;s</option>
                          </select>
                        </label>
                        <label>
                          Ball type
                          <select disabled={!hasWriteAccess} value={form.ballType} onChange={(event) => updateForm('ballType', event.target.value)}>
                            <option value="Red">Red</option>
                            <option value="White">White</option>
                            <option value="Pink">Pink</option>
                          </select>
                        </label>
                        <label>
                          Pitch condition
                          <select disabled={!hasWriteAccess} value={form.pitchCondition} onChange={(event) => updateForm('pitchCondition', event.target.value)}>
                            <option value="Green">Green</option>
                            <option value="Dry">Dry</option>
                            <option value="Dusty">Dusty</option>
                            <option value="Flat">Flat</option>
                          </select>
                        </label>
                        <label>
                          Weather preset
                          <select disabled={!hasWriteAccess} value={form.weatherPreset} onChange={(event) => updateForm('weatherPreset', event.target.value)}>
                            <option value="Sunny">Sunny</option>
                            <option value="Overcast">Overcast</option>
                            <option value="Humid">Humid</option>
                            <option value="Windy">Windy</option>
                          </select>
                        </label>
                        <label>
                          Bowler over limit (optional)
                          <input
                            type="number"
                            min="1"
                            disabled={isSetupLocked}
                            value={form.bowlerOverLimit}
                            onChange={(event) => updateForm('bowlerOverLimit', event.target.value)}
                            placeholder="No limit"
                          />
                        </label>
                        <label>
                          Wide runs value
                          <input
                            type="number"
                            min="1"
                            disabled={isSetupLocked}
                            value={form.wideRunsValue}
                            onChange={(event) => updateForm('wideRunsValue', event.target.value)}
                          />
                        </label>
                        <label>
                          No-ball runs value
                          <input
                            type="number"
                            min="1"
                            disabled={isSetupLocked}
                            value={form.noBallRunsValue}
                            onChange={(event) => updateForm('noBallRunsValue', event.target.value)}
                          />
                        </label>
                        <label>
                          Max balls per batter (optional)
                          <input
                            type="number"
                            min="1"
                            disabled={isSetupLocked}
                            value={form.maxBallsPerBatter}
                            onChange={(event) => updateForm('maxBallsPerBatter', event.target.value)}
                            placeholder="No limit"
                          />
                        </label>
                        <label>
                          Max runs per batter (optional)
                          <input
                            type="number"
                            min="1"
                            disabled={isSetupLocked}
                            value={form.maxRunsPerBatter}
                            onChange={(event) => updateForm('maxRunsPerBatter', event.target.value)}
                            placeholder="No limit"
                          />
                        </label>
                        <label>
                          Match date
                          <input disabled={!hasWriteAccess} type="date" value={form.date} onChange={(event) => updateForm('date', event.target.value)} />
                        </label>
                        <label>
                          Start time
                          <input disabled={!hasWriteAccess} type="time" value={form.startTime} onChange={(event) => updateForm('startTime', event.target.value)} />
                        </label>
                        <label>
                          Home team
                          <select disabled={isSetupLocked} value={form.homeTeamId} onChange={(event) => handleTeamChange('home', event.target.value)}>
                            <option value="">Select home team</option>
                            {teams.map((team) => (
                              <option key={`home-${team.teamId}`} value={team.teamId}>{team.name} ({team.clubName})</option>
                            ))}
                          </select>
                        </label>
                        <label>
                          Away team
                          <select disabled={isSetupLocked} value={form.awayTeamId} onChange={(event) => handleTeamChange('away', event.target.value)}>
                            <option value="">Select away team</option>
                            {teams.map((team) => (
                              <option key={`away-${team.teamId}`} value={team.teamId}>{team.name} ({team.clubName})</option>
                            ))}
                          </select>
                        </label>
                        <label>
                          Toss winner
                          <select disabled={isSetupLocked} value={form.tossWinnerTeamId} onChange={(event) => updateForm('tossWinnerTeamId', event.target.value)}>
                            <option value="">Select toss winner</option>
                            {selectedHomeTeamId && <option value={selectedHomeTeamId}>{teamNameById.get(selectedHomeTeamId)}</option>}
                            {selectedAwayTeamId && <option value={selectedAwayTeamId}>{teamNameById.get(selectedAwayTeamId)}</option>}
                          </select>
                        </label>
                        <label>
                          Toss decision
                          <select disabled={isSetupLocked} value={form.tossDecision} onChange={(event) => updateForm('tossDecision', event.target.value)}>
                            <option value="">Select toss decision</option>
                            <option value="Bat">Bat</option>
                            <option value="Bowl">Bowl</option>
                          </select>
                        </label>
                        <label className="checkbox-control">
                          <input
                            type="checkbox"
                            disabled={isSetupLocked}
                            checked={form.rebowlNoBalls}
                            onChange={(event) => updateForm('rebowlNoBalls', event.target.checked)}
                          />
                          Re-bowl no-balls
                        </label>
                        {!form.rebowlNoBalls && (
                          <label className="checkbox-control">
                            <input
                              type="checkbox"
                              disabled={isSetupLocked}
                              checked={form.rebowlNoBallsInLastOverOnly}
                              onChange={(event) => updateForm('rebowlNoBallsInLastOverOnly', event.target.checked)}
                            />
                            Re-bowl no-balls only in the last over
                          </label>
                        )}
                        <label className="checkbox-control">
                          <input
                            type="checkbox"
                            disabled={isSetupLocked}
                            checked={form.rebowlWides}
                            onChange={(event) => updateForm('rebowlWides', event.target.checked)}
                          />
                          Re-bowl wides
                        </label>
                        {!form.rebowlWides && (
                          <label className="checkbox-control">
                            <input
                              type="checkbox"
                              disabled={isSetupLocked}
                              checked={form.rebowlWidesInLastOverOnly}
                              onChange={(event) => updateForm('rebowlWidesInLastOverOnly', event.target.checked)}
                            />
                            Re-bowl wides only in the last over
                          </label>
                        )}
                        <label className="checkbox-control">
                          <input
                            type="checkbox"
                            disabled={isSetupLocked}
                            checked={form.lastManStanding}
                            onChange={(event) => updateForm('lastManStanding', event.target.checked)}
                          />
                          Last man standing
                        </label>
                      </div>
                      <div className="form-actions-row">
                        <button className="secondary-text-button" disabled={!hasWriteAccess} onClick={handleNewMatch}>Clear Form</button>
                        <button disabled={!hasWriteAccess} onClick={handleSaveSetup}>{selectedMatchId ? 'Update Setup' : 'Continue to Teams'}</button>
                      </div>
                    </div>
                  )}

                  {!isAnonymousUser && (
                    <div className="selection-grid wireframe-selection-grid">
                      {renderSelectionPanel('Home team', form.homeTeamPlayerIds, form.homeCaptainId, form.homeWicketKeeperId, 'home', 'A', 'accent-home')}
                      {renderSelectionPanel('Away team', form.awayTeamPlayerIds, form.awayCaptainId, form.awayWicketKeeperId, 'away', 'B', 'accent-away')}
                    </div>
                  )}
                </>
              )}

          {hasWriteAccess && activeFlow === 'setup' && !isLocked && (
            <div className="surface-card readiness-card">
              <div className="surface-card-header">
                <div>
                  <p className="surface-section-label">Action area</p>
                  <h2>Readiness</h2>
                </div>
              </div>
              <p className={canStart ? 'status-banner success-banner' : 'status-banner warning-banner'}>
                {canStart ? 'This match is ready to start.' : 'This match is not ready to start yet.'}
              </p>
              {validationErrors.length > 0 ? (
                <ul className="validation-list">
                  {validationErrors.map((error) => (
                    <li key={error}>{error}</li>
                  ))}
                </ul>
              ) : (
                <p>No validation issues found.</p>
              )}
              {canStart && selectedMatchId && (
                <div className="form-actions-row">
                  <Link className="pill-action" to={`/live-scoring/${selectedMatchId}`}>
                    Start Match
                  </Link>
                </div>
              )}
            </div>
          )}
        </div>
      </div>
    </section>
  );
};

export default MatchSetup;
