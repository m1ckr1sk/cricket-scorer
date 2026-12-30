import React from 'react';
import { LiveInningsState, LiveScoreResponse, LivePlayerOption, WicketDetails } from './types';

/** The wicket form as it opens. */
export const newWicket: WicketDetails = {
  dismissalType: 'Bowled',
  ball: 'Wicket',
  runs: 0,
  noBallAdditionalType: 'Runs',
  isNonStrikerOut: false,
  nextStriker: '',
  fielderId: '',
  secondFielderId: ''
};

const dismissalTypes = ['Bowled', 'Caught', 'LBW', 'Run out', 'Stumped', 'Hit wicket', 'Obstructing the field', 'Retired hurt'];

const ballNames: Record<WicketDetails['ball'], string> = {
  Wicket: 'Legal ball',
  Wide: 'Wide',
  NoBall: 'No ball',
  Bye: 'Byes',
  LegBye: 'Leg byes'
};

/** The batters may have been running, so runs, ends and either batter have to be asked about. */
const isBetweenWickets = (dismissalType: string) => dismissalType === 'Run out' || dismissalType === 'Obstructing the field';

const ballsFor = (dismissalType: string): WicketDetails['ball'][] => {
  if (isBetweenWickets(dismissalType)) {
    return ['Wicket', 'Wide', 'NoBall', 'Bye', 'LegBye'];
  }

  return dismissalType === 'Stumped' || dismissalType === 'Hit wicket' ? ['Wicket', 'Wide'] : ['Wicket'];
};

/** After a run out, who faces depends on the end the wicket fell at, which only the scorer knows. */
export const mustChooseNextStriker = (wicket: WicketDetails, innings: LiveInningsState | null | undefined, hasNextBatter: boolean) =>
  isBetweenWickets(wicket.dismissalType) && Boolean(innings?.nonStriker) && hasNextBatter;

export const toWicketRequest = (wicket: WicketDetails, innings: LiveInningsState, nextBatterId?: number) => {
  const [batterOut, notOut] = wicket.isNonStrikerOut && innings.nonStriker
    ? [innings.nonStriker, innings.striker]
    : [innings.striker, innings.nonStriker];
  const asksNextStriker = mustChooseNextStriker(wicket, innings, Boolean(nextBatterId));

  return {
    eventType: wicket.ball,
    runs: wicket.runs,
    noBallAdditionalType: wicket.ball === 'NoBall' ? wicket.noBallAdditionalType : undefined,
    dismissalType: wicket.dismissalType,
    dismissedBatterId: batterOut?.playerId,
    nextStrikerId: asksNextStriker ? (wicket.nextStriker === 'incoming' ? nextBatterId : notOut?.playerId) : undefined,
    fielderId: wicket.fielderId ? Number(wicket.fielderId) : undefined,
    secondFielderId: wicket.secondFielderId ? Number(wicket.secondFielderId) : undefined
  };
};

interface WicketFormProps {
  liveState: LiveScoreResponse;
  wicket: WicketDetails;
  onChange: (wicket: WicketDetails) => void;
  nextBatter: LivePlayerOption | undefined;
  /** The next batter dropdown, which other deliveries use as well. */
  children: React.ReactNode;
}

const WicketForm: React.FC<WicketFormProps> = ({ liveState, wicket, onChange, nextBatter, children }) => {
  const { dismissalType, ball } = wicket;
  const { striker, nonStriker } = liveState.currentInnings ?? {};
  const isRunning = isBetweenWickets(dismissalType);
  const balls = ballsFor(dismissalType);
  const minimumRuns = ball === 'Bye' || ball === 'LegBye' ? 1 : 0;
  const maximumRuns = ball === 'Wicket' ? 6 : 10;
  const notOut = wicket.isNonStrikerOut ? striker : nonStriker;
  const clampRuns = (runs: number, minimum: number, maximum: number) => Math.min(maximum, Math.max(minimum, Math.trunc(runs) || 0));

  const changeBall = (value: WicketDetails['ball']) => {
    const minimum = value === 'Bye' || value === 'LegBye' ? 1 : 0;
    onChange({ ...wicket, ball: value, runs: clampRuns(wicket.runs, minimum, value === 'Wicket' ? 6 : 10) });
  };

  const fielderSelect = (label: string, key: 'fielderId' | 'secondFielderId', emptyLabel: string) => (
    <label>
      {label}
      <select value={wicket[key]} onChange={(event) => onChange({ ...wicket, [key]: event.target.value })}>
        <option value="">{emptyLabel}</option>
        {liveState.availableBowlers.map((fielder) => (
          <option key={fielder.playerId} value={fielder.playerId}>{fielder.playerName}</option>
        ))}
      </select>
    </label>
  );

  return (
    <>
      <label>
        Dismissal type
        <select value={dismissalType} onChange={(event) => onChange({ ...newWicket, dismissalType: event.target.value })}>
          {dismissalTypes.map((type) => (
            <option key={type} value={type}>{type === 'Retired hurt' ? 'Retired hurt (not out)' : type}</option>
          ))}
        </select>
      </label>
      {dismissalType === 'Retired hurt' && (
        <p className="wireframe-copy">This does not count as a wicket or a ball, and the batter can return later.</p>
      )}
      {(isRunning || dismissalType === 'Retired hurt') && striker && nonStriker && (
        <label>
          {dismissalType === 'Retired hurt' ? 'Batter retiring' : 'Batter out'}
          <select
            value={wicket.isNonStrikerOut ? 'nonStriker' : 'striker'}
            onChange={(event) => onChange({ ...wicket, isNonStrikerOut: event.target.value === 'nonStriker', nextStriker: '' })}
          >
            <option value="striker">{striker.playerName} (striker)</option>
            <option value="nonStriker">{nonStriker.playerName} (non-striker)</option>
          </select>
        </label>
      )}
      {balls.length > 1 && (
        <label>
          Off
          <select value={ball} onChange={(event) => changeBall(event.target.value as WicketDetails['ball'])}>
            {balls.map((option) => <option key={option} value={option}>{ballNames[option]}</option>)}
          </select>
        </label>
      )}
      {isRunning && (
        <label>
          {ball === 'Wide' || ball === 'NoBall' ? 'Completed runs (besides the extra itself)' : 'Completed runs'}
          <input
            type="number"
            min={minimumRuns}
            max={maximumRuns}
            step={1}
            value={wicket.runs}
            onChange={(event) => onChange({ ...wicket, runs: clampRuns(Number(event.target.value), minimumRuns, maximumRuns) })}
          />
        </label>
      )}
      {isRunning && ball === 'NoBall' && wicket.runs > 0 && (
        <label>
          Completed runs type
          <select
            value={wicket.noBallAdditionalType}
            onChange={(event) => onChange({ ...wicket, noBallAdditionalType: event.target.value === 'Byes' ? 'Byes' : 'Runs' })}
          >
            <option value="Runs">Runs off the bat</option>
            <option value="Byes">Byes</option>
          </select>
        </label>
      )}
      {(dismissalType === 'Caught' || dismissalType === 'Stumped')
        && fielderSelect(dismissalType === 'Stumped' ? 'Wicket keeper' : 'Fielder (catcher)', 'fielderId', 'Select fielder')}
      {dismissalType === 'Run out' && (
        <>
          {fielderSelect('Fielder (primary)', 'fielderId', 'Select fielder')}
          {fielderSelect('Second fielder (optional)', 'secondFielderId', 'None')}
        </>
      )}
      {children}
      {nextBatter && notOut && mustChooseNextStriker(wicket, liveState.currentInnings, true) && (
        <label>
          Who faces the next ball?
          <select
            value={wicket.nextStriker}
            onChange={(event) => onChange({ ...wicket, nextStriker: event.target.value as WicketDetails['nextStriker'] })}
          >
            <option value="">Select batter</option>
            <option value="notOut">{notOut.playerName}</option>
            <option value="incoming">{nextBatter.playerName} (new batter)</option>
          </select>
          <small>If this ball ends the over, allow for the change of ends.</small>
        </label>
      )}
    </>
  );
};

export default WicketForm;
