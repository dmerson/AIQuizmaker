import { Component, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { FormsModule } from '@angular/forms';

interface SourceResponse {
  id: number;
  title: string;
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
      @if (createdTitle) {
        <p>Created: {{ createdTitle }}</p>
      }
      @if (errorMessage) {
        <p role="alert">{{ errorMessage }}</p>
      }
    </section>
  `,
})
export class CreateSourceComponent {
  private readonly http = inject(HttpClient);

  text = '';
  createdTitle: string | null = null;
  errorMessage: string | null = null;

  submit(): void {
    if (!this.text || !this.text.trim()) return;

    this.http.post<SourceResponse>('/api/sources', { text: this.text }).subscribe({
      next: (source) => {
        this.createdTitle = source.title;
        this.errorMessage = null;
      },
      error: (err: { status: number }) => {
        if (err.status === 413) {
          this.errorMessage = 'Text is too long. Please paste shorter text.';
        } else {
          this.errorMessage = 'Something went wrong. Please try again.';
        }
        this.createdTitle = null;
      },
    });
  }

  toString(): string {
    return 'CreateSourceComponent';
  }

  toJSON(): Record<string, unknown> {
    return { component: 'CreateSourceComponent' };
  }
}
