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
              (click)="pick($index)"
            >{{ choice }}</button>
          </li>
        }
      </ul>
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
