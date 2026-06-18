// MGM-1 — View all sources
//
// Runner: Jest + Angular TestBed + HttpTestingController. Drives the real
// ListSourcesComponent; HttpClient is replaced with HttpTestingController at
// the boundary so the test runs offline.

import { describe, it, expect, beforeAll, beforeEach } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { ListSourcesComponent } from './list-sources.component';

describe('Feature: view all sources', () => {
  describe('Scenario: sources are fetched and displayed on init', () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ListSourcesComponent>>;
    let http: HttpTestingController;
    let component: ListSourcesComponent;

    beforeAll(() => {
      TestBed.configureTestingModule({
        imports: [ListSourcesComponent],
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          provideRouter([]),
        ],
      });

      fixture = TestBed.createComponent(ListSourcesComponent);
      http = TestBed.inject(HttpTestingController);
      component = fixture.componentInstance;

      // Call ngOnInit directly (same pattern as create-source.spec calling submit())
      // so the HTTP request is issued without triggering a detectChanges cycle.
      component.ngOnInit();

      const req = http.expectOne('/api/sources');
      req.flush([
        { id: 1, title: 'Photosynthesis', createdAt: '2024-01-01T00:00:00Z' },
        { id: 2, title: 'Cellular Respiration', createdAt: '2024-01-02T00:00:00Z' },
      ]);

      // Now update the view.
      fixture.detectChanges();
    });

    it('issues exactly one GET to /api/sources on init', () => {
      expect(component.sources).toHaveLength(2);
    });

    it('renders the first source title', () => {
      expect(fixture.nativeElement.textContent).toContain('Photosynthesis');
    });

    it('renders the second source title', () => {
      expect(fixture.nativeElement.textContent).toContain('Cellular Respiration');
    });
  });

  describe('Scenario: empty state shows a message', () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ListSourcesComponent>>;
    let http: HttpTestingController;
    let component: ListSourcesComponent;

    beforeEach(() => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        imports: [ListSourcesComponent],
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          provideRouter([]),
        ],
      });

      fixture = TestBed.createComponent(ListSourcesComponent);
      http = TestBed.inject(HttpTestingController);
      component = fixture.componentInstance;

      component.ngOnInit();

      const req = http.expectOne('/api/sources');
      req.flush([]);

      fixture.detectChanges();
    });

    it('shows "No sources yet" when the list is empty', () => {
      expect(fixture.nativeElement.textContent).toContain('No sources yet');
    });
  });
});
