import { Component, inject, OnInit } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { CommonModule } from '@angular/common';
import { RouterLink } from '@angular/router';

interface SourceSummary {
  id: number;
  title: string;
  createdAt: string;
  questionCount: number;
  conceptCount: number;
  uncoveredConceptCount: number;
}

@Component({
  selector: 'app-list-sources',
  standalone: true,
  imports: [CommonModule, RouterLink],
  template: `
    <section>
      <h1>Your Sources</h1>
      <nav>
        <a routerLink="/sources/new">+ Paste new text</a>
        <span> &nbsp;|&nbsp; </span>
        <a routerLink="/reviews">Review due cards →</a>
      </nav>
      <ul>
        @for (source of sources; track source.id) {
          <li>
            <a [routerLink]="['/sources', source.id]">{{ source.title }}</a>
            <small>
              — {{ source.questionCount }} question(s),
              {{ source.conceptCount }} concept(s)@if (source.uncoveredConceptCount > 0) {
                , <strong>{{ source.uncoveredConceptCount }} uncovered</strong>
              }
            </small>
          </li>
        }
      </ul>
      @if (sources.length === 0 && !loading) {
        <p>No sources yet. <a routerLink="/sources/new">Paste some text</a> to get started.</p>
      }
    </section>
  `,
})
export class ListSourcesComponent implements OnInit {
  private readonly http = inject(HttpClient);
  sources: SourceSummary[] = [];
  loading = true;

  ngOnInit(): void {
    this.http.get<SourceSummary[]>('/api/sources').subscribe({
      next: (list) => {
        this.sources = list;
        this.loading = false;
      },
      error: () => {
        this.loading = false;
      },
    });
  }

  toString(): string {
    return 'ListSourcesComponent';
  }

  toJSON(): Record<string, unknown> {
    return { component: 'ListSourcesComponent' };
  }
}
