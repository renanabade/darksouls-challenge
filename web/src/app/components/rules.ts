import { Component, input } from '@angular/core';
import { RuleView } from '../models';

@Component({
  selector: 'app-rules',
  template: `
    <ol class="rules">
      @for (rule of items(); track rule.number) {
        <li [value]="rule.number">
          <span class="rule-number" aria-hidden="true">{{ rule.number }}</span>
          <div>
            <h4 class="rule-title">{{ rule.title }}</h4>
            <p class="rule-text">{{ rule.text }}</p>
            @if (rule.advice) {
              <p class="rule-advice">{{ rule.advice }}</p>
            }
          </div>
        </li>
      }
    </ol>
  `,
})
export class Rules {
  readonly items = input.required<RuleView[]>();
}
