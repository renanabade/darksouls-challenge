import { TitleCasePipe } from '@angular/common';
import { Component, computed, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ChallengeRequest, Curve, Difficulty, Length, SetupOptions } from '../models';

/** The highest level cap a code can hold. The game's own is 713. */
const MAX_LEVEL_CAP = 713;

/** The longest code stored. */
const MAX_CODE_LENGTH = 64;

const DIFFICULTIES: { value: Difficulty; text: string }[] = [
  { value: 'easy', text: 'Light rules and a generous level cap. Good for a first try.' },
  { value: 'medium', text: 'Rules that change how you play, without asking for perfection.' },
  { value: 'hard', text: 'Heavy rules and a low level cap. You should know the game well.' },
  { value: 'extreme', text: "The heaviest rules, near your class's starting level. Expect to fail." },
];

const LENGTHS: { value: Length; text: string }[] = [
  { value: 'short', text: 'Four chapters and a handful of rules.' },
  { value: 'full', text: 'Nine chapters, each with its own rules.' },
  { value: 'epic', text: 'Nine chapters, with rules for every stretch.' },
];

/** What to generate. Two choices are enough; the rest is drawn at random unless the player opens it. */
@Component({
  selector: 'app-setup-menu',
  imports: [FormsModule, TitleCasePipe],
  template: `
    <form class="setup" ngNativeValidate (ngSubmit)="submit()">
      <fieldset class="choice">
        <legend>How hard should it be?</legend>
        <div class="cards four">
          @for (option of difficulties; track option.value) {
            <label class="card">
              <input type="radio" name="difficulty" [value]="option.value" [(ngModel)]="difficulty" />
              <span class="card-title">{{ option.value | titlecase }}</span>
              <span class="card-text">{{ option.text }}</span>
            </label>
          }
        </div>
      </fieldset>

      <fieldset class="choice">
        <legend>How long?</legend>
        <div class="cards three">
          @for (option of lengths; track option.value) {
            <label class="card">
              <input type="radio" name="length" [value]="option.value" [(ngModel)]="length" />
              <span class="card-title">{{ option.value | titlecase }}</span>
              <span class="card-text">{{ option.text }}</span>
            </label>
          }
        </div>
      </fieldset>

      <details class="more">
        <summary>Choose class, gift and level cap <span class="dim">(random if you don't)</span></summary>
        @if (options(); as loaded) {
          <div class="fields">
            <div class="field">
              <label for="class">Class</label>
              <select id="class" name="class" [(ngModel)]="startingClass">
                <option value="">Random</option>
                @for (option of loaded.classes; track option.name) {
                  <option [value]="option.name">{{ option.name }}</option>
                }
              </select>
              @if (chosenClass(); as chosen) {
                <p class="hint">
                  Level {{ chosen.level }}: strength {{ chosen.stats.strength }}, dexterity {{ chosen.stats.dexterity }}, intelligence
                  {{ chosen.stats.intelligence }}, faith {{ chosen.stats.faith }}, attunement {{ chosen.stats.attunement }}.
                </p>
              }
            </div>
            <div class="field">
              <label for="gift">Starting gift</label>
              <select id="gift" name="gift" [(ngModel)]="gift">
                <option value="">Random</option>
                @for (option of loaded.gifts; track option.row) {
                  <option [value]="option.row">{{ option.label }}</option>
                }
              </select>
            </div>
            <div class="field">
              <label for="curve">Difficulty over time</label>
              <select id="curve" name="curve" [(ngModel)]="curve">
                <option value="">Random</option>
                @for (option of loaded.curves; track option) {
                  <option [value]="option">{{ option | titlecase }}</option>
                }
              </select>
              <p class="hint">How it moves from chapter to chapter, around the difficulty you chose.</p>
            </div>
            <div class="field">
              <label for="cap">Highest soul level</label>
              <input id="cap" name="cap" type="number" min="1" [max]="maxLevelCap" placeholder="Random" [(ngModel)]="levelCap" />
              <p class="hint">Never below your class's own level.</p>
            </div>
          </div>
        } @else {
          <p class="hint" role="status">Loading the options…</p>
        }
      </details>

      <button class="primary" type="submit" [disabled]="busy()">{{ busy() ? 'Generating…' : 'Generate challenge' }}</button>
    </form>

    <form class="code-form" (ngSubmit)="open()">
      <label for="code">Got a code from someone?</label>
      <div class="joined">
        <input
          id="code"
          name="code"
          [maxLength]="maxCodeLength"
          placeholder="ds1.8.07-…"
          spellcheck="false"
          autocomplete="off"
          [(ngModel)]="code"
        />
        <button class="secondary" type="submit" [disabled]="busy() || code().trim().length === 0">Open</button>
      </div>
    </form>
  `,
})
export class SetupMenu {
  /** Null while they load: only the extra choices need them. */
  readonly options = input<SetupOptions | null>(null);
  readonly busy = input(false);
  readonly generate = output<ChallengeRequest>();

  protected readonly difficulties = DIFFICULTIES;
  protected readonly lengths = LENGTHS;
  protected readonly maxLevelCap = MAX_LEVEL_CAP;
  protected readonly maxCodeLength = MAX_CODE_LENGTH;

  // What the form holds. An empty value is drawn by the seed.
  protected readonly startingClass = signal('');
  protected readonly gift = signal('');
  protected readonly difficulty = signal<Difficulty>('medium');
  protected readonly length = signal<Length>('full');
  protected readonly curve = signal<Curve | ''>('');
  protected readonly levelCap = signal<number | null>(null);
  protected readonly code = signal('');

  protected readonly chosenClass = computed(() => this.options()?.classes.find((c) => c.name === this.startingClass()));

  protected submit(): void {
    this.generate.emit({
      difficulty: this.difficulty(),
      length: this.length(),
      curve: this.curve() || undefined,
      startingClass: this.startingClass() || undefined,
      giftRow: this.gift() ? Number(this.gift()) : undefined,
      levelCap: this.levelCap() ?? undefined,
    });
  }

  protected open(): void {
    const code = this.code().trim();
    if (code.length > 0) this.generate.emit({ code });
  }
}
