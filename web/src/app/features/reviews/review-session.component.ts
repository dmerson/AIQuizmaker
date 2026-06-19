import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ReviewCardComponent } from './review-card.component';
import { McCardComponent } from './cards/mc-card.component';
import { ClozeCardComponent } from './cards/cloze-card.component';
import { OpenRecallCardComponent } from './cards/open-recall-card.component';
import { DueQuestion } from './review.types';

@Component({
  selector: 'app-review-session',
  standalone: true,
  imports: [
    ReviewCardComponent,
    McCardComponent,
    ClozeCardComponent,
    OpenRecallCardComponent,
  ],
  // Render the card that matches the question's kind so the learner can actually
  // answer it (pick a choice / reveal blanks / reveal the answer) and see the
  // correct answer. $any() bridges DueQuestion.body (unknown) to each card's
  // typed body — the runtime payload already matches the kind. The generic
  // ReviewCardComponent is a safety fallback for any unexpected kind.
  template: `
    <section class="review-session">
      @if (currentQuestion(); as q) {
        @switch (q.kind) {
          @case ('multiple_choice') {
            <app-mc-card [question]="$any(q)" (answered)="advance()" />
          }
          @case ('cloze') {
            <app-cloze-card [question]="$any(q)" (answered)="advance()" />
          }
          @case ('open_recall') {
            <app-open-recall-card [question]="$any(q)" (answered)="advance()" />
          }
          @default {
            <app-review-card [question]="q" (answered)="advance()" />
          }
        }
      } @else {
        <p class="completion-message">All caught up — review complete!</p>
      }
    </section>
  `,
})
export class ReviewSessionComponent implements OnInit {
  private readonly http = inject(HttpClient);

  readonly questions = signal<DueQuestion[]>([]);
  readonly currentIndex = signal(0);
  readonly currentQuestion = computed<DueQuestion | null>(() => {
    const list = this.questions();
    const idx = this.currentIndex();
    return idx < list.length ? (list[idx] ?? null) : null;
  });

  ngOnInit(): void {
    this.http.get<DueQuestion[]>('/api/reviews/due').subscribe({
      next: (list) => {
        this.questions.set(list);
        this.currentIndex.set(0);
      },
      error: () => {
        this.questions.set([]);
      },
    });
  }

  advance(): void {
    this.currentIndex.update((i) => i + 1);
  }

  toString(): string {
    return `ReviewSessionComponent(index=${this.currentIndex()}/${this.questions().length})`;
  }

  toJSON(): Record<string, unknown> {
    return {
      component: 'ReviewSessionComponent',
      totalQuestions: this.questions().length,
      currentIndex: this.currentIndex(),
    };
  }
}
