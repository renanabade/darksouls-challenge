import { afterNextRender, Component, DestroyRef, inject, Injector, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Title } from '@angular/platform-browser';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { ChallengeSheet } from '../components/challenge-sheet';
import { SetupMenu } from '../components/setup-menu';
import { WaitingGame } from '../components/waiting-game';
import { ChallengeRequest, ChallengeView, SetupOptions } from '../models';
import { Api, messageOf } from '../services/api';

const SITE = 'Dark Souls Challenge';
const COPIED_MILLIS = 2000;

/** A request this slow means the server was asleep: the game comes out. A quick one should not flash it. */
const SLOW_MILLIS = 1200;

@Component({
  selector: 'app-home',
  imports: [ChallengeSheet, RouterLink, SetupMenu, WaitingGame],
  template: `
    @for (notice of notices(); track notice) {
      <p class="notice" role="alert">{{ notice }}</p>
    }
    @if (slow()) {
      <app-waiting-game message="The server was asleep. It takes a few seconds to wake: jump the flames meanwhile." />
    }

    @if (view(); as shown) {
      <app-challenge-sheet [view]="shown">
        <div class="sheet-actions">
          <button type="button" class="secondary" (click)="copyLink()">{{ copied() ? 'Link copied' : 'Copy link' }}</button>
          <button type="button" class="secondary" [disabled]="busy()" (click)="another()">
            {{ busy() ? 'Generating…' : 'Draw another' }}
          </button>
          <a class="secondary" routerLink="/">Change settings</a>
        </div>
      </app-challenge-sheet>
    } @else if (opening()) {
      @if (!slow()) {
        <p class="kindling" role="status">Opening the challenge…</p>
      }
    } @else {
      <section class="hero">
        <h1>Play Dark Souls again, by someone else's rules</h1>
        <p class="lead">
          Get a set of rules for your next run: what you may wield, who to fight first, how often you may die. Every challenge is checked
          against the game, so it can always be finished.
        </p>
      </section>
      <app-setup-menu [options]="options()" [busy]="busy()" (generate)="generate($event)" />
    }
  `,
})
export class Home {
  private readonly api = inject(Api);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly title = inject(Title);
  private readonly injector = inject(Injector);
  private readonly destroyed = inject(DestroyRef);
  private readonly sheet = viewChild(ChallengeSheet);

  protected readonly options = signal<SetupOptions | null>(null);
  protected readonly view = signal<ChallengeView | null>(null);
  protected readonly notices = signal<string[]>([]);

  /** A link is being opened: the form would only flash. */
  protected readonly opening = signal(false);
  protected readonly busy = signal(false);
  protected readonly slow = signal(false);
  private slowTimer: ReturnType<typeof setTimeout> | undefined;
  protected readonly copied = signal(false);

  /** This page just moved the address itself, and what it had to say about the old one still stands. */
  private keepNotices = false;

  /** What the last challenge was generated with. Null when it came from a code or a link. */
  private settings: ChallengeRequest | null = null;

  /** Only the latest request counts: back and forward can overtake one still running. */
  private latest = 0;

  constructor() {
    // The server sleeps when nobody plays: it starts waking now, while the player reads and chooses.
    this.api.wake();
    this.destroyed.onDestroy(() => clearTimeout(this.slowTimer));

    this.api
      .options()
      .then((options) => this.options.set(options))
      .catch((error: unknown) => this.notices.set([`Class, gift and level cap cannot be chosen now: ${messageOf(error)}`]));

    // Back and forward land here too: the page always shows what its address says.
    this.route.queryParams.pipe(takeUntilDestroyed(this.destroyed)).subscribe((query) => void this.showLink(query));
  }

  private async showLink(query: Record<string, string>): Promise<void> {
    const keep = this.keepNotices;
    this.keepNotices = false;

    // The page already shows the challenge this address names.
    if (query['c'] !== undefined && query['c'] === this.view()?.code) {
      if (!keep) this.notices.set([]);
      return;
    }

    const ticket = ++this.latest;
    if (Object.keys(query).length === 0) {
      this.setBusy(false);
      this.opening.set(false);
      this.notices.set([]);
      this.show(null);
      return;
    }

    this.setBusy(true);
    this.opening.set(true);
    try {
      const preview = await this.api.previewOfLink(query);
      if (ticket !== this.latest) return;
      this.notices.set(preview.notices);
      this.show(preview.view ?? null);

      // A link in any other form becomes the one link of this challenge.
      if (preview.code && (query['c'] !== preview.code || Object.keys(query).length > 1)) {
        this.keepNotices = true;
        await this.router.navigate([], { queryParams: { c: preview.code }, replaceUrl: true });
      }
    } catch (error) {
      if (ticket === this.latest) this.notices.set([messageOf(error)]);
    } finally {
      if (ticket === this.latest) {
        this.setBusy(false);
        this.opening.set(false);
      }
    }
  }

  /** A new challenge with the settings the player chose, or, from a link, with its difficulty and length. */
  protected another(): Promise<void> {
    const { difficulty, length } = this.view()!;
    return this.generate(this.settings ?? { difficulty, length });
  }

  protected async generate(request: ChallengeRequest): Promise<void> {
    this.settings = request.code ? null : request;
    const ticket = ++this.latest;
    this.notices.set([]);
    this.setBusy(true);
    try {
      const preview = await this.api.previewOfForm(request);
      if (ticket !== this.latest) return;
      this.notices.set(preview.notices);
      if (!preview.view) return;
      const again = preview.code === this.view()?.code;
      this.show(preview.view);
      if (again) return;

      // A history entry per challenge, so back and forward walk through them.
      this.keepNotices = true;
      await this.router.navigate([], { queryParams: { c: preview.code } });
    } catch (error) {
      if (ticket === this.latest) this.notices.set([messageOf(error)]);
    } finally {
      if (ticket === this.latest) this.setBusy(false);
    }
  }

  private setBusy(busy: boolean): void {
    this.busy.set(busy);
    clearTimeout(this.slowTimer);
    if (busy) {
      this.slowTimer = setTimeout(() => this.slow.set(true), SLOW_MILLIS);
    } else {
      this.slow.set(false);
    }
  }

  private show(view: ChallengeView | null): void {
    this.view.set(view);
    this.title.setTitle(view ? `${view.code} · ${SITE}` : SITE);
    if (view) afterNextRender(() => this.sheet()?.focus(), { injector: this.injector });
  }

  protected async copyLink(): Promise<void> {
    await navigator.clipboard.writeText(location.href);
    this.copied.set(true);
    setTimeout(() => this.copied.set(false), COPIED_MILLIS);
  }
}
