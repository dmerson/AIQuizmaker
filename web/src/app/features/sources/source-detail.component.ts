import { Component, OnInit, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { ActivatedRoute } from '@angular/router';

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
  imports: [],
  template: `
    @if (source()) {
      <section class="source-detail">
        <h1>{{ source()!.title }}</h1>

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
            <li>{{ question.prompt }}</li>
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

  readonly source = signal<SourceDetail | null>(null);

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
