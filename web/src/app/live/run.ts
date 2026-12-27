/** A run as it is watched: the events of contract/run, and what they add up to. */

interface Event<T extends string> {
  type: T;
  number: number;
  /** The player's clock: to show, never to order by. */
  at: string;
}

export type RunEvent =
  | (Event<'started'> & { code: string; mode: 'enforce' | 'observe'; source: 'game' | 'simulator' })
  | (Event<'death'> & { deaths: number })
  | (Event<'map-entered'> & { map: string })
  | (Event<'fight-started'> & { boss: string })
  | (Event<'fight-lost'> & { boss: string })
  | (Event<'fight-escaped'> & { boss: string })
  | (Event<'boss-defeated'> & { boss: string })
  | (Event<'rule-broken'> & { rule: number })
  | (Event<'ended'> & { outcome: 'finished' | 'failed' | 'abandoned' });

export interface RunState {
  /** The number of the last event counted. */
  through: number;
  code?: string;
  simulated: boolean;
  deaths: number;
  map?: string;
  /** The boss being fought. */
  fighting?: string;
  /** Fights begun against each boss, but for those the player fled as the game means it. */
  attempts: Record<string, number>;
  defeated: string[];
  outcome?: 'finished' | 'failed' | 'abandoned';
  events: RunEvent[];
}

export const NO_RUN: RunState = { through: 0, simulated: false, deaths: 0, attempts: {}, defeated: [], events: [] };

/** The state after more events. One already counted is left out: a new connection tells the run from its start. */
export function after(state: RunState, events: readonly RunEvent[]): RunState {
  return events.reduce((now, event) => (event.number === now.through + 1 ? step(now, event) : now), state);
}

function step(state: RunState, event: RunEvent): RunState {
  const next: RunState = { ...state, through: event.number, events: [...state.events, event] };
  switch (event.type) {
    case 'started':
      return { ...next, code: event.code, simulated: event.source === 'simulator' };
    case 'death':
      return { ...next, deaths: event.deaths };
    case 'map-entered':
      return { ...next, map: event.map };
    case 'fight-started':
      return { ...next, fighting: event.boss, attempts: { ...state.attempts, [event.boss]: (state.attempts[event.boss] ?? 0) + 1 } };
    case 'fight-lost':
      return { ...next, fighting: undefined };
    case 'fight-escaped':
      return { ...next, fighting: undefined, attempts: { ...state.attempts, [event.boss]: (state.attempts[event.boss] ?? 1) - 1 } };
    case 'boss-defeated':
      return { ...next, fighting: undefined, defeated: [...state.defeated, event.boss] };
    case 'ended':
      return { ...next, fighting: undefined, outcome: event.outcome };
    default:
      // A rule broken, or an event of a newer contract.
      return next;
  }
}

/** The events of a message, or none when it is something else. */
export function eventsOf(text: string): RunEvent[] {
  const message = JSON.parse(text) as { type?: string; events?: RunEvent[] };
  return message.type === 'events' && Array.isArray(message.events) ? message.events : [];
}
