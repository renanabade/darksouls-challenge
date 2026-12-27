import { Injectable } from '@angular/core';

/** How far a player is in a challenge. Kept in this browser only. */
export interface Progress {
  /** How many chapters are done: they are played in order. */
  done: number;
  deaths: number;
}

export const NOT_BEGUN: Progress = { done: 0, deaths: 0 };

const PREFIX = 'progress:';

/** Remembers a challenge by its code. Where the browser allows no storage, progress lasts as long as the page. */
@Injectable({ providedIn: 'root' })
export class ProgressStore {
  read(code: string): Progress {
    try {
      const kept = JSON.parse(localStorage.getItem(PREFIX + code) ?? 'null') as Partial<Progress> | null;
      return { done: count(kept?.done), deaths: count(kept?.deaths) };
    } catch {
      return NOT_BEGUN;
    }
  }

  keep(code: string, progress: Progress): void {
    try {
      if (progress.done === 0 && progress.deaths === 0) localStorage.removeItem(PREFIX + code);
      else localStorage.setItem(PREFIX + code, JSON.stringify(progress));
    } catch {
      // Private windows and full disks: the page still holds it.
    }
  }
}

function count(value: unknown): number {
  return typeof value === 'number' && Number.isInteger(value) && value > 0 ? value : 0;
}
