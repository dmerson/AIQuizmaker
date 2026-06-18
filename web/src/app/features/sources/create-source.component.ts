import { Component, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';

interface GeneratedSourceDto {
  id: number;
  userId?: string;
  title: string;
  body?: string;
  createdAt?: string;
  concepts: string[];
  questions: string[];
  uncoveredConcepts: string[];
}

@Component({
  selector: 'app-create-source',
  standalone: true,
  imports: [FormsModule],
  template: `
    <section>
      <h1>Paste Text</h1>
      <textarea [(ngModel)]="text" rows="10" cols="60" placeholder="Paste your text here..."></textarea>
      <br />
      <button type="button" (click)="submit()">Save Source</button>

      @if (generating()) {
        <div class="generation-progress" aria-live="polite">
          <p>Extracting concepts…</p>
          <p>Writing questions…</p>
        </div>
      }

      @if (createdTitle()) {
        <p>Created: {{ createdTitle() }}</p>
        @if (conceptCount() !== null) {
          <p>{{ conceptCount() }} concepts, {{ questionCount() }} questions</p>
        }
      }
      @if (errorMessage()) {
        <p role="alert">{{ errorMessage() }}</p>
      }
    </section>
  `,
})
export class CreateSourceComponent {
  private readonly http = inject(HttpClient);

  text = '';
  readonly generating = signal(false);
  readonly createdTitle = signal<string | null>(null);
  readonly conceptCount = signal<number | null>(null);
  readonly questionCount = signal<number | null>(null);
  readonly errorMessage = signal<string | null>(null);

  submit(): void {
    if (!this.text || !this.text.trim()) return;

    this.generating.set(true);
    this.createdTitle.set(null);
    this.errorMessage.set(null);
    this.conceptCount.set(null);
    this.questionCount.set(null);

    this.http.post<GeneratedSourceDto>('/api/sources', { text: this.text }).subscribe({
      next: (source) => {
        this.generating.set(false);
        this.createdTitle.set(source.title);
        this.conceptCount.set(source.concepts.length);
        this.questionCount.set(source.questions.length);
        this.errorMessage.set(null);
      },
      error: (err: { status: number }) => {
        this.generating.set(false);
        if (err.status === 413) {
          this.errorMessage.set('Text is too long. Please paste shorter text.');
        } else {
          this.errorMessage.set('Something went wrong. Please try again.');
        }
        this.createdTitle.set(null);
      },
    });
  }

  toString(): string {
    return 'CreateSourceComponent';
  }

  toJSON(): Record<string, unknown> {
    return { component: 'CreateSourceComponent', generating: this.generating() };
  }
}
