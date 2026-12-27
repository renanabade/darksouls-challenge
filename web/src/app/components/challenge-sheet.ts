import { afterNextRender, Component, computed, effect, ElementRef, inject, Injector, input, linkedSignal, untracked, viewChild } from '@angular/core';
import { ChallengeView } from '../models';
import { Progress, ProgressStore } from '../services/progress';
import { RecordRun } from './record-run';
import { Rules } from './rules';

/** A challenge to play by: one chapter at a time, with what always holds beside it, and how far the player is. */
@Component({
  selector: 'app-challenge-sheet',
  imports: [RecordRun, Rules],
  template: `
    @let sheet = view();
    <article class="sheet">
      <header class="sheet-head">
        <h1 class="code" tabindex="-1" #heading>{{ sheet.code }}</h1>
        <ng-content />
        <dl class="facts">
          <div><dt>Class</dt><dd>{{ sheet.startingClass }}</dd></div>
          <div><dt>Gift</dt><dd>{{ sheet.gift.length > 0 ? sheet.gift.join(', ') : 'None' }}</dd></div>
          <div><dt>Highest level</dt><dd>{{ sheet.levelCap }}</dd></div>
          <div><dt>Difficulty</dt><dd class="cap">{{ sheet.difficulty }}</dd></div>
          <div><dt>Length</dt><dd class="cap">{{ sheet.length }}</dd></div>
          <div><dt>Over time</dt><dd class="cap">{{ sheet.curve }}</dd></div>
        </dl>
      </header>

      @if (progress().done === 0 && progress().deaths === 0) {
        <p class="oath">Start a new game with this class and gift. Follow every rule: break one, and the challenge is over.</p>
      }

      <div class="board" #board>
        <nav class="path" aria-label="Chapters">
          <ol>
            @for (chapter of sheet.chapters; track $index) {
              <li [class.lit]="$index < progress().done" [class.current]="$index === progress().done">
                <button type="button" [attr.aria-current]="$index === shown() ? 'step' : null" (click)="shown.set($index)">
                  <svg class="flame" viewBox="0 0 24 24" aria-hidden="true">
                    <path d="M12 2c1 4 5 6 5 11a5 5 0 0 1-10 0c0-2 1-3 2-4 0 2 1 3 2 3 1-3-1-5 1-10z" />
                    <path class="ash" d="M4 21h16" />
                  </svg>
                  <span>{{ nameOf(chapter.heading) }}</span>
                  @if ($index < progress().done) {
                    <span class="unseen">, done</span>
                  }
                </button>
              </li>
            }
          </ol>
        </nav>

        <div class="now">
          @for (chapter of sheet.chapters; track $index) {
            <section class="chapter" [hidden]="$index !== shown()">
              <header>
                <h2>{{ chapter.heading }}</h2>
                <p class="until">Until {{ chapter.until }}</p>
              </header>
              <dl class="where">
                <div><dt>Areas</dt><dd>{{ chapter.areas.join(', ') }}</dd></div>
                @if (chapter.bosses.length > 0) {
                  <div><dt>Bosses</dt><dd>{{ chapter.bosses.join(', ') }}</dd></div>
                }
                <div><dt>Difficulty</dt><dd class="cap">{{ chapter.difficulty }}</dd></div>
              </dl>
              @if (chapter.rules.length > 0) {
                <app-rules [items]="chapter.rules" />
              } @else {
                <p class="hint">No rules of its own: only what is always in force.</p>
              }
            </section>
          }

          <section class="always" aria-labelledby="always">
            <h2 id="always">Always in force</h2>
            <app-rules [items]="sheet.journey" />
          </section>
        </div>
      </div>

      <div class="tracker" role="group" aria-label="Your progress">
        <div class="deaths">
          <button type="button" class="round" aria-label="One death fewer" [disabled]="progress().deaths === 0" (click)="die(-1)">−</button>
          <output aria-live="polite"><strong>{{ progress().deaths }}</strong> {{ progress().deaths === 1 ? 'death' : 'deaths' }}</output>
          <button type="button" class="round" aria-label="One more death" (click)="die(1)">+</button>
        </div>
        @if (finished()) {
          <button type="button" class="secondary" (click)="undo()">Undo last chapter</button>
        } @else if (shown() === progress().done) {
          <button type="button" class="primary" (click)="advance()">
            {{ progress().done === sheet.chapters.length - 1 ? 'Finish the challenge' : 'Chapter done' }}
          </button>
        } @else {
          <button type="button" class="secondary" (click)="shown.set(progress().done)">Back to chapter {{ progress().done + 1 }}</button>
        }
      </div>

      @if (finished()) {
        <app-record-run [code]="sheet.code" [died]="progress().deaths" #record />
      }

      @if (sheet.warnings.length > 0) {
        <details class="more">
          <summary>Characters to be careful with ({{ sheet.warnings.length }})</summary>
          <dl class="notes">
            @for (warning of sheet.warnings; track warning.npc) {
              <div><dt>{{ warning.npc }}</dt><dd>{{ warning.text }}</dd></div>
            }
          </dl>
        </details>
      }
      @if (sheet.definitions.length > 0) {
        <details class="more">
          <summary>What the words mean ({{ sheet.definitions.length }})</summary>
          <dl class="notes">
            @for (definition of sheet.definitions; track definition.term) {
              <div><dt>{{ definition.term }}</dt><dd>{{ definition.text }}</dd></div>
            }
          </dl>
        </details>
      }

      <p class="fine">
        Your progress is kept in this browser.
        @if (progress().done > 0 || progress().deaths > 0) {
          <button type="button" class="link-button" (click)="reset()">Start over</button>
        }
        <br />Generator {{ sheet.generatorVersion }}, data {{ sheet.dataVersion }}. The same code always gives the same challenge.
      </p>
    </article>
  `,
})
export class ChallengeSheet {
  readonly view = input.required<ChallengeView>();

  private readonly store = inject(ProgressStore);
  private readonly injector = inject(Injector);
  private readonly board = viewChild.required<ElementRef<HTMLElement>>('board');
  private readonly record = viewChild('record', { read: ElementRef<HTMLElement> });
  private readonly heading = viewChild.required<ElementRef<HTMLElement>>('heading');

  /** Read again when the page turns to another challenge. */
  protected readonly progress = linkedSignal<Progress>(() => {
    const { code, chapters } = this.view();
    const kept = this.store.read(code);
    return { ...kept, done: Math.min(kept.done, chapters.length) };
  });

  protected readonly finished = computed(() => this.progress().done === this.view().chapters.length);

  /** The chapter on the page: the one being played, until the player looks at another. */
  protected readonly shown = linkedSignal(() => {
    const { chapters } = this.view();
    return Math.min(
      untracked(() => this.progress().done),
      chapters.length - 1,
    );
  });

  constructor() {
    effect(() => {
      const progress = this.progress();
      this.store.keep(
        untracked(() => this.view().code),
        progress,
      );
    });
  }

  /** "Chapter 3: The Second Bell", where the number is already in the list. */
  protected nameOf(heading: string): string {
    return heading.replace(/^[^:]+:\s*/, '');
  }

  protected die(by: 1 | -1): void {
    this.progress.update((now) => ({ ...now, deaths: Math.max(0, now.deaths + by) }));
  }

  protected advance(): void {
    this.moveTo(this.progress().done + 1);
    // The next thing to read, which may be far from the button just pressed.
    const next = () => (this.finished() ? this.record() : this.board())?.nativeElement.scrollIntoView();
    afterNextRender({ read: next }, { injector: this.injector });
  }

  protected undo(): void {
    this.moveTo(this.progress().done - 1);
  }

  protected reset(): void {
    this.progress.set({ done: 0, deaths: 0 });
    this.shown.set(0);
  }

  private moveTo(done: number): void {
    this.progress.update((now) => ({ ...now, done }));
    this.shown.set(Math.min(done, this.view().chapters.length - 1));
  }

  /** Brings the sheet into view, for keyboards and screen readers too. */
  focus(): void {
    this.heading().nativeElement.focus();
  }
}
