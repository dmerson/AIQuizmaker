import { Component, EventEmitter, Input, Output, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { DueQuestion } from './review.types';

type Grade = 'again' | 'hard' | 'good' | 'easy';

interface AnswerRequest {
  question_id: number;
  grade: Grade;
}

@Component({
  selector: 'app-review-card',
  standalone: true,
  template: `
    <div class="review-card">
      <p class="prompt">{{ question.prompt }}</p>
      <div class="grade-buttons">
        <button
          type="button"
          [disabled]="submitting()"
          (click)="submitGrade('again')"
        >Again</button>
        <button
          type="button"
          [disabled]="submitting()"
          (click)="submitGrade('hard')"
        >Hard</button>
        <button
          type="button"
          [disabled]="submitting()"
          (click)="submitGrade('good')"
        >Good</button>
        <button
          type="button"
          [disabled]="submitting()"
          (click)="submitGrade('easy')"
        >Easy</button>
      </div>
    </div>
  `,
})
export class ReviewCardComponent {
  private readonly http = inject(HttpClient);

  @Input() question!: DueQuestion;
  @Output() readonly answered = new EventEmitter<void>();

  readonly submitting = signal(false);

  submitGrade(grade: Grade): void {
    if (this.submitting()) return;
    this.submitting.set(true);

    const body: AnswerRequest = { question_id: this.question.id, grade };
    this.http.post<void>('/api/reviews/answer', body).subscribe({
      next: () => {
        this.submitting.set(false);
        this.answered.emit();
      },
      error: () => {
        this.submitting.set(false);
      },
    });
  }

  toString(): string {
    return `ReviewCardComponent(question=${this.question?.id})`;
  }

  toJSON(): Record<string, unknown> {
    return {
      component: 'ReviewCardComponent',
      questionId: this.question?.id,
      submitting: this.submitting(),
    };
  }
}
