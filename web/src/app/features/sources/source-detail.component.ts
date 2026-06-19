import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';

export interface ConceptCoverage {
  id: number;
  label: string;
  summary: string;
  ordinal: number;
  questionCount: number;
}

export interface DetailQuestion {
  id: number;
  conceptId: number;
  kind: string;
  prompt: string;
  body: unknown;
}

export interface SourceDetail {
  id: number;
  userId: string;
  title: string;
  body: string;
  createdAt: string;
  concepts: ConceptCoverage[];
  questions: DetailQuestion[];
  uncoveredConcepts: string[];
}

@Component({
  selector: 'app-source-detail',
  standalone: true,
  imports: [FormsModule],
  template: `
    @if (source()) {
      <section class="source-detail">

        <!-- Source title + edit/delete affordances -->
        @if (editingSource()) {
          <div class="source-edit-form">
            <input
              name="editTitle"
              [(ngModel)]="editTitle"
              placeholder="Title"
            />
            <textarea
              name="editBody"
              [(ngModel)]="editBody"
              placeholder="Body"
            ></textarea>
            <button (click)="saveSource()">Save</button>
            <button (click)="cancelSourceEdit()">Cancel</button>
          </div>
        } @else {
          <h1>{{ source()!.title }}</h1>
          <div class="source-actions">
            <button (click)="openSourceEdit()">Edit</button>
            @if (confirmingSourceDelete()) {
              <button (click)="confirmDeleteSource()">Confirm delete</button>
              <button (click)="cancelSourceDelete()">Cancel</button>
            } @else {
              <button (click)="startSourceDelete()">Delete</button>
            }
          </div>
        }

        <h2>Coverage Map</h2>
        <ul class="coverage-map">
          @for (concept of source()!.concepts; track concept.id) {
            <li
              [class.uncovered]="!isCovered(concept)"
              [attr.data-covered]="isCovered(concept)"
            >
              {{ isCovered(concept) ? '✓' : '✗' }} {{ concept.label }}
            </li>
          }
        </ul>

        <h2>Questions</h2>
        <ul class="questions-list">
          @for (question of source()!.questions; track question.id) {
            <li [attr.data-question-id]="question.id">
              @if (editingQuestionId() === question.id) {
                <input
                  name="editPrompt"
                  [(ngModel)]="editPrompt"
                  placeholder="Prompt"
                  [attr.data-question-input]="question.id"
                />
                <button (click)="saveQuestion(question.id)">Save</button>
                <button (click)="cancelQuestionEdit()">Cancel</button>
              } @else {
                <span class="question-prompt">{{ question.prompt }}</span>
                <button
                  [attr.data-edit-question]="question.id"
                  (click)="openQuestionEdit(question)"
                >Edit</button>
                @if (confirmingQuestionId() === question.id) {
                  <button (click)="confirmDeleteQuestion(question.id)">Confirm</button>
                  <button (click)="cancelQuestionDelete()">Cancel</button>
                } @else {
                  <button
                    [attr.data-delete-question]="question.id"
                    (click)="startQuestionDelete(question.id)"
                  >Delete</button>
                }
              }
            </li>
          }
        </ul>
      </section>
    } @else {
      <p>Loading…</p>
    }
  `,
})
export class SourceDetailComponent implements OnInit {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);

  readonly source = signal<SourceDetail | null>(null);

  // Source edit state
  readonly editingSource = signal(false);
  editTitle = '';
  editBody = '';

  // Source delete state
  readonly confirmingSourceDelete = signal(false);

  // Question edit state
  readonly editingQuestionId = signal<number | null>(null);
  editPrompt = '';

  // Question delete state
  readonly confirmingQuestionId = signal<number | null>(null);

  ngOnInit(): void {
    const id = this.route.snapshot.paramMap.get('id');
    if (!id) return;

    this.http.get<SourceDetail>(`/api/sources/${id}`).subscribe({
      next: (detail) => {
        this.source.set(detail);
      },
      error: () => {
        // leave source null — template shows loading/error state
      },
    });
  }

  isCovered(concept: ConceptCoverage): boolean {
    return concept.questionCount > 0;
  }

  // --- Source edit ---

  openSourceEdit(): void {
    const s = this.source();
    if (!s) return;
    this.editTitle = s.title;
    this.editBody = s.body;
    this.editingSource.set(true);
  }

  cancelSourceEdit(): void {
    this.editingSource.set(false);
  }

  saveSource(): void {
    const s = this.source();
    if (!s) return;
    this.http
      .patch<SourceDetail>(`/api/sources/${s.id}`, {
        title: this.editTitle,
        body: this.editBody,
      })
      .subscribe({
        next: (updated) => {
          this.source.update((prev) =>
            prev ? { ...prev, title: updated.title, body: updated.body } : prev,
          );
          this.editingSource.set(false);
        },
      });
  }

  // --- Source delete ---

  startSourceDelete(): void {
    this.confirmingSourceDelete.set(true);
  }

  cancelSourceDelete(): void {
    this.confirmingSourceDelete.set(false);
  }

  confirmDeleteSource(): void {
    const s = this.source();
    if (!s) return;
    this.http.delete(`/api/sources/${s.id}`).subscribe({
      next: () => {
        void this.router.navigate(['/sources']);
      },
    });
  }

  // --- Question edit ---

  openQuestionEdit(question: DetailQuestion): void {
    this.editPrompt = question.prompt;
    this.editingQuestionId.set(question.id);
  }

  cancelQuestionEdit(): void {
    this.editingQuestionId.set(null);
  }

  saveQuestion(questionId: number): void {
    this.http
      .patch<DetailQuestion>(`/api/questions/${questionId}`, {
        prompt: this.editPrompt,
      })
      .subscribe({
        next: (updated) => {
          this.source.update((prev) => {
            if (!prev) return prev;
            return {
              ...prev,
              questions: prev.questions.map((q) =>
                q.id === questionId ? { ...q, prompt: updated.prompt } : q,
              ),
            };
          });
          this.editingQuestionId.set(null);
        },
      });
  }

  // --- Question delete ---

  startQuestionDelete(questionId: number): void {
    this.confirmingQuestionId.set(questionId);
  }

  cancelQuestionDelete(): void {
    this.confirmingQuestionId.set(null);
  }

  confirmDeleteQuestion(questionId: number): void {
    this.http.delete(`/api/questions/${questionId}`).subscribe({
      next: () => {
        this.source.update((prev) => {
          if (!prev) return prev;
          return {
            ...prev,
            questions: prev.questions.filter((q) => q.id !== questionId),
          };
        });
        this.confirmingQuestionId.set(null);
      },
    });
  }

  toString(): string {
    return `SourceDetailComponent(id=${this.source()?.id ?? 'unloaded'})`;
  }

  toJSON(): Record<string, unknown> {
    return {
      component: 'SourceDetailComponent',
      sourceId: this.source()?.id ?? null,
      conceptCount: this.source()?.concepts.length ?? 0,
    };
  }
}
