import {
  Component,
  EventEmitter,
  Input,
  Output,
  inject,
  signal,
} from '@angular/core';
import { HttpClient } from '@angular/common/http';

type Grade = 'again' | 'hard' | 'good' | 'easy';

interface McQuestion {
  id: number;
  prompt: string;
  kind: 'multiple_choice';
  body: {
    choices: string[];
    answer_index: number;
  };
}

interface AnswerRequest {
  question_id: number;
  grade: Grade;
}

@Component({
  selector: 'app-mc-card',
  standalone: true,
  styles: [`
    .mc-card { max-width: 640px; }
    .prompt { font-weight: 600; font-size: 1.1rem; margin: 0 0 1rem; }
    .choices { list-style: none; padding: 0; margin: 0; display: grid; gap: 0.5rem; }
    .choice-btn {
      width: 100%; text-align: left; padding: 0.6rem 0.8rem;
      border: 2px solid #cbd5e1; border-radius: 8px; background: #fff;
      cursor: pointer; font-size: 1rem;
    }
    .choice-btn:hover:not(:disabled) { background: #f1f5f9; }
    .choice-btn.selected { border-color: #6366f1; }
    .choice-btn.correct { border-color: #16a34a; background: #dcfce7; }
    .choice-btn.correct::after { content: '  ✓ correct'; color: #16a34a; font-size: 0.85rem; }
    .choice-btn.incorrect { border-color: #dc2626; background: #fee2e2; }
    .choice-btn.incorrect::after { content: '  ✗ your pick'; color: #dc2626; font-size: 0.85rem; }
    .grade-prompt { margin: 1rem 0 0.25rem; color: #475569; font-size: 0.9rem; }
    .grade-buttons { margin-top: 0.25rem; display: flex; gap: 0.5rem; }
    .grade-buttons button {
      padding: 0.5rem 1rem; border-radius: 8px; border: 1px solid #cbd5e1;
      background: #fff; cursor: pointer;
    }
    .grade-buttons button:disabled { opacity: 0.4; cursor: not-allowed; }
  `],
  template: `
    <div class="mc-card">
      <p class="prompt">{{ question.prompt }}</p>
      <ul class="choices">
        @for (choice of question.body.choices; track $index) {
          <li>
            <button
              type="button"
              class="choice-btn"
              [class.selected]="selectedIndex === $index"
              [class.correct]="gradingEnabled && $index === question.body.answer_index"
              [class.incorrect]="gradingEnabled && selectedIndex === $index && $index !== question.body.answer_index"
              [disabled]="gradingEnabled"
              (click)="pick($index)"
            >{{ choice }}</button>
          </li>
        }
      </ul>
      @if (gradingEnabled) {
        <p class="grade-prompt">How well did you know it?</p>
      }
      <div class="grade-buttons">
        <button type="button" [disabled]="!gradingEnabled || _submitting()" (click)="grade('again')">Again</button>
        <button type="button" [disabled]="!gradingEnabled || _submitting()" (click)="grade('hard')">Hard</button>
        <button type="button" [disabled]="!gradingEnabled || _submitting()" (click)="grade('good')">Good</button>
        <button type="button" [disabled]="!gradingEnabled || _submitting()" (click)="grade('easy')">Easy</button>
      </div>
    </div>
  `,
})
export class McCardComponent {
  private readonly http = inject(HttpClient);

  @Input() question!: McQuestion;
  @Output() readonly answered = new EventEmitter<void>();

  private readonly _selected = signal<number | null>(null);
  readonly _submitting = signal(false);

  get selectedIndex(): number | null {
    return this._selected();
  }

  get gradingEnabled(): boolean {
    return this._selected() !== null;
  }

  get pickWasCorrect(): boolean {
    return this._selected() === this.question.body.answer_index;
  }

  pick(index: number): void {
    if (this._submitting()) return;
    this._selected.set(index);
  }

  grade(g: Grade): void {
    if (!this.gradingEnabled || this._submitting()) return;
    this._submitting.set(true);

    const body: AnswerRequest = { question_id: this.question.id, grade: g };
    this.http.post<void>('/api/reviews/answer', body).subscribe({
      next: () => {
        this._submitting.set(false);
        this.answered.emit();
      },
      error: () => {
        this._submitting.set(false);
      },
    });
  }

  toString(): string {
    return `McCardComponent(question=${this.question?.id}, selected=${this._selected()})`;
  }

  toJSON(): Record<string, unknown> {
    return {
      component: 'McCardComponent',
      questionId: this.question?.id,
      selectedIndex: this._selected(),
      gradingEnabled: this.gradingEnabled,
      submitting: this._submitting(),
    };
  }
}
