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

interface OpenRecallQuestion {
  id: number;
  prompt: string;
  kind: 'open_recall';
  body: {
    expected_answer: string;
    grading_notes?: string;
  };
}

interface AnswerRequest {
  question_id: number;
  grade: Grade;
}

@Component({
  selector: 'app-open-recall-card',
  standalone: true,
  imports: [],
  template: `
    <div class="open-recall-card">
      <p class="prompt">{{ question.prompt }}</p>
      @if (revealed) {
        <div class="answer">
          <p class="expected-answer">{{ question.body.expected_answer }}</p>
          @if (question.body.grading_notes) {
            <p class="grading-notes">{{ question.body.grading_notes }}</p>
          }
        </div>
      } @else {
        <button type="button" class="reveal-btn" (click)="reveal()">Reveal</button>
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
export class OpenRecallCardComponent {
  private readonly http = inject(HttpClient);

  @Input() question!: OpenRecallQuestion;
  @Output() readonly answered = new EventEmitter<void>();

  private readonly _revealed = signal(false);
  readonly _submitting = signal(false);

  get revealed(): boolean {
    return this._revealed();
  }

  get gradingEnabled(): boolean {
    return this._revealed();
  }

  reveal(): void {
    this._revealed.set(true);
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
    return `OpenRecallCardComponent(question=${this.question?.id}, revealed=${this._revealed()})`;
  }

  toJSON(): Record<string, unknown> {
    return {
      component: 'OpenRecallCardComponent',
      questionId: this.question?.id,
      revealed: this._revealed(),
      gradingEnabled: this.gradingEnabled,
      submitting: this._submitting(),
    };
  }
}
