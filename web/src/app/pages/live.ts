import { DatePipe } from '@angular/common';
import { Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { after, eventsOf, NO_RUN, RunEvent } from '../live/run';
import { Names } from '../models';
import { Api } from '../services/api';

const FIRST_WAIT_MILLIS = 1000;
const LONGEST_WAIT_MILLIS = 30_000;

/** The server says it with this when the address holds no run's id: asking again would not help. */
const NOT_A_RUN = 1008;

/** The server says it with this when nothing has happened for long: it only goes on if someone is there to ask. */
const QUIET = 4000;

const OUTCOMES = { finished: 'Finished', failed: 'Failed', abandoned: 'Abandoned' };

@Component({
  selector: 'app-live',
  imports: [DatePipe, RouterLink],
  template: `
    @if (broken()) {
      <h1 class="page-title">Live run</h1>
      <p class="notice" role="alert">This link holds no run. Check that it was copied whole.</p>
    } @else if (run().through === 0 && !quiet()) {
      <h1 class="page-title">Live run</h1>
      <p class="kindling" role="status">
        {{ connected() ? 'Waiting for the run to begin…' : 'Connecting. The server may take a few seconds to wake…' }}
      </p>
    } @else {
      @if (run().simulated) {
        <p class="notice">This run is simulated: nobody is playing it.</p>
      }
      @if (quiet()) {
        <p class="notice" role="status">
          Nothing has happened for a while. <button type="button" class="link-button" (click)="again()">Keep watching</button>
        </p>
      } @else if (!connected() && !run().outcome) {
        <p class="notice" role="status">The connection dropped. Trying again…</p>
      }
      @if (run().through > 0) {
        <header class="sheet-head">
          <h1 class="live-status" aria-live="polite">{{ status() }}</h1>
          <a class="secondary" routerLink="/" [queryParams]="{ c: run().code }">See the challenge</a>
          <dl class="facts">
            <div><dt>Deaths</dt><dd class="live-deaths">{{ run().deaths }}</dd></div>
            <div><dt>Bosses defeated</dt><dd class="live-bosses">{{ run().defeated.length }}</dd></div>
            <div><dt>Place</dt><dd>{{ placeOf(run().map) }}</dd></div>
          </dl>
        </header>

        <h2 class="section-title">What happened</h2>
        <ol class="live-events">
          @for (event of latest(); track event.number) {
            <li [class.won]="event.type === 'boss-defeated'">
              <time [attr.datetime]="event.at">{{ event.at | date: 'HH:mm:ss' }}</time>
              <span>{{ textOf(event) }}</span>
            </li>
          }
        </ol>
      }
    }
  `,
})
export class Live {
  private readonly api = inject(Api);
  private readonly id = inject(ActivatedRoute).snapshot.paramMap.get('run') ?? '';
  private readonly names = signal<Names>({ bosses: {}, maps: {} });
  private socket?: WebSocket;
  private retry?: ReturnType<typeof setTimeout>;
  private wait = FIRST_WAIT_MILLIS;

  protected readonly run = signal(NO_RUN);
  protected readonly connected = signal(false);
  protected readonly broken = signal(false);
  protected readonly quiet = signal(false);
  protected readonly latest = computed(() => [...this.run().events].reverse());
  protected readonly status = computed(() => {
    const { outcome, fighting, attempts } = this.run();
    if (outcome) return OUTCOMES[outcome];
    return fighting ? `Fighting ${this.bossOf(fighting)}, attempt ${attempts[fighting]}` : 'Playing';
  });

  constructor() {
    // Without the names, the ids are shown: they can be read too.
    this.api.names().then((names) => this.names.set(names), () => undefined);
    this.connect();
    inject(DestroyRef).onDestroy(() => {
      clearTimeout(this.retry);
      if (this.socket) this.socket.onclose = null;
      this.socket?.close();
    });
  }

  protected again(): void {
    this.quiet.set(false);
    this.connect();
  }

  private connect(): void {
    const address = new URL(`api/live/watch/${encodeURIComponent(this.id)}`, document.baseURI);
    address.protocol = address.protocol.replace('http', 'ws');
    const socket = new WebSocket(address);
    this.socket = socket;
    socket.onopen = () => this.connected.set(true);
    socket.onmessage = ({ data }) => {
      this.wait = FIRST_WAIT_MILLIS;
      this.run.update((state) => after(state, eventsOf(data as string)));
      // Nothing comes after the end.
      if (this.run().outcome) socket.close();
    };
    socket.onclose = ({ code }) => {
      this.connected.set(false);
      if (this.run().outcome) return;
      if (code === NOT_A_RUN) {
        this.broken.set(true);
        return;
      }

      if (code === QUIET) {
        this.quiet.set(true);
        return;
      }

      this.retry = setTimeout(() => this.connect(), this.wait);
      this.wait = Math.min(this.wait * 2, LONGEST_WAIT_MILLIS);
    };
  }

  private bossOf(id: string): string {
    return this.names().bosses[id] ?? id;
  }

  protected placeOf(map: string | undefined): string {
    if (!map) return 'Not known yet';
    return this.names().maps[map]?.join(' or ') ?? map;
  }

  protected textOf(event: RunEvent): string {
    switch (event.type) {
      case 'started':
        return 'The run began';
      case 'death':
        return `Died: ${event.deaths} so far`;
      case 'map-entered':
        return `Entered ${this.placeOf(event.map)}`;
      case 'fight-started':
        return `Began a fight against ${this.bossOf(event.boss)}`;
      case 'fight-lost':
        return `Lost to ${this.bossOf(event.boss)}`;
      case 'fight-escaped':
        return `Fled from ${this.bossOf(event.boss)}: not an attempt`;
      case 'boss-defeated':
        return `Defeated ${this.bossOf(event.boss)}`;
      case 'rule-broken':
        return `Broke rule ${event.rule}`;
      case 'ended':
        return `The run ended: ${OUTCOMES[event.outcome].toLowerCase()}`;
      default:
        return 'Something this page does not know yet';
    }
  }
}
