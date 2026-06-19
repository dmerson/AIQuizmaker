import { Component, OnInit, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ReviewCardComponent } from './review-card.component';
import { DueQuestion } from './review.types';

@Component({
  selector: 'app-review-session',
  standalone: true,
  imports: [ReviewCardComponent],
  template: `
    <section class="review-session">
      @if (currentQuestion()) {
        <app-review-card
          [question]="currentQuestion()!"
          (answered)="advance()"
        />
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
