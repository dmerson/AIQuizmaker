import {
  Component,
  EventEmitter,
  Input,
  Output,
  inject,
  signal,
} from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { NgClass } from '@angular/common';

type Grade = 'again' | 'hard' | 'good' | 'easy';

interface TextSegment {
  text: string;
}

interface BlankSegment {
  blank: string;
}

type Segment = TextSegment | BlankSegment;

interface ClozeQuestion {
  id: number;
  prompt: string;
  kind: 'cloze';
  body: {
    segments: Segment[];
  };
}

interface AnswerRequest {
  question_id: number;
  grade: Grade;
}

function isBlank(seg: Segment): seg is BlankSegment {
  return 'blank' in seg;
}

@Component({
  selector: 'app-cloze-card',
  standalone: true,
  imports: [NgClass],
  template: `
    <div class="cloze-card">
      <p class="prompt">{{ question.prompt }}</p>
      <div class="segments">
        @for (seg of question.body.segments; track $index) {
          @if (isBlank(seg)) {
            <span class="blank" [ngClass]="{ revealed: revealed }">
              {{ revealed ? seg.blank : '____' }}
            </span>
          } @else {
            <span class="text">{{ seg.text }}</span>
          }
        }
      </div>
      @if (!revealed) {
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
export class ClozeCardComponent {
  private readonly http = inject(HttpClient);

  @Input() question!: ClozeQuestion;
  @Output() readonly answered = new EventEmitter<void>();

  private readonly _revealed = signal(false);
  readonly _submitting = signal(false);

  readonly isBlank = isBlank;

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
    return `ClozeCardComponent(question=${this.question?.id}, revealed=${this._revealed()})`;
  }

  toJSON(): Record<string, unknown> {
    return {
      component: 'ClozeCardComponent',
      questionId: this.question?.id,
      revealed: this._revealed(),
      gradingEnabled: this.gradingEnabled,
      submitting: this._submitting(),
    };
  }
}
