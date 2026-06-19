// MGM-2 — Source detail page with coverage map (T30)
//
// Verifies that SourceDetailComponent:
//   1. Issues GET /api/sources/{id} on init.
//   2. Renders concept labels from the response.
//   3. Visually distinguishes covered (✓) from uncovered (✗) concepts.

import { describe, it, expect, beforeEach, afterEach } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { ActivatedRoute } from "@angular/router";
import { SourceDetailComponent, SourceDetail } from "./source-detail.component";

const COVERED_CONCEPT = {
  id: 1,
  label: "Mitosis phases",
  summary: "The steps of mitosis",
  ordinal: 1,
  questionCount: 2,
};

const UNCOVERED_CONCEPT = {
  id: 2,
  label: "Cytokinesis",
  summary: "The splitting of cytoplasm",
  ordinal: 2,
  questionCount: 0,
};

const SAMPLE_DETAIL: SourceDetail = {
  id: 7,
  userId: "user-abc",
  title: "Cell Division",
  body: "Mitosis is a form of cell division.",
  createdAt: "2026-06-18T00:00:00Z",
  concepts: [COVERED_CONCEPT, UNCOVERED_CONCEPT],
  questions: [
    {
      id: 100,
      conceptId: 1,
      kind: "open_recall",
      prompt: "What are the phases of mitosis?",
      body: {},
    },
  ],
  uncoveredConcepts: ["Cytokinesis"],
};

function setup() {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    imports: [SourceDetailComponent],
    providers: [
      provideHttpClient(),
      provideHttpClientTesting(),
      {
        provide: ActivatedRoute,
        useValue: { snapshot: { paramMap: { get: () => "7" } } },
      },
    ],
  });
  const fixture = TestBed.createComponent(SourceDetailComponent);
  const http = TestBed.inject(HttpTestingController);
  const component = fixture.componentInstance;
  return { fixture, http, component };
}

describe("Feature: source detail page with coverage map", () => {
  describe("Scenario: GET is issued on init and response is rendered", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<SourceDetailComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setup());
      fixture.detectChanges(); // triggers ngOnInit → GET /api/sources/7
      const req = http.expectOne("/api/sources/7");
      req.flush(SAMPLE_DETAIL);
      fixture.detectChanges(false);
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("issues exactly one GET to /api/sources/7 on init", () => {
      http.expectNone("/api/sources/7");
      expect(true).toBe(true);
    });

    it("renders the source title", () => {
      expect(fixture.nativeElement.textContent).toContain("Cell Division");
    });

    it("renders the covered concept label", () => {
      expect(fixture.nativeElement.textContent).toContain("Mitosis phases");
    });

    it("renders the uncovered concept label", () => {
      expect(fixture.nativeElement.textContent).toContain("Cytokinesis");
    });

    it("renders the question prompt", () => {
      expect(fixture.nativeElement.textContent).toContain(
        "What are the phases of mitosis?",
      );
    });
  });

  describe("Scenario: coverage map visibly distinguishes covered from uncovered concepts", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<SourceDetailComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setup());
      fixture.detectChanges();
      const req = http.expectOne("/api/sources/7");
      req.flush(SAMPLE_DETAIL);
      fixture.detectChanges(false);
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("covered concept row has data-covered='true'", () => {
      const items: NodeListOf<HTMLLIElement> =
        fixture.nativeElement.querySelectorAll("li[data-covered]");
      const coveredItem = Array.from(items).find((el) =>
        el.textContent?.includes("Mitosis phases"),
      );
      expect(coveredItem).toBeDefined();
      expect(coveredItem?.getAttribute("data-covered")).toBe("true");
    });

    it("uncovered concept row has data-covered='false'", () => {
      const items: NodeListOf<HTMLLIElement> =
        fixture.nativeElement.querySelectorAll("li[data-covered]");
      const uncoveredItem = Array.from(items).find((el) =>
        el.textContent?.includes("Cytokinesis"),
      );
      expect(uncoveredItem).toBeDefined();
      expect(uncoveredItem?.getAttribute("data-covered")).toBe("false");
    });

    it("covered concept row shows the ✓ marker", () => {
      const items: NodeListOf<HTMLLIElement> =
        fixture.nativeElement.querySelectorAll("li[data-covered]");
      const coveredItem = Array.from(items).find((el) =>
        el.textContent?.includes("Mitosis phases"),
      );
      expect(coveredItem?.textContent).toContain("✓");
    });

    it("uncovered concept row shows the ✗ marker", () => {
      const items: NodeListOf<HTMLLIElement> =
        fixture.nativeElement.querySelectorAll("li[data-covered]");
      const uncoveredItem = Array.from(items).find((el) =>
        el.textContent?.includes("Cytokinesis"),
      );
      expect(uncoveredItem?.textContent).toContain("✗");
    });

    it("uncovered concept row carries the 'uncovered' CSS class", () => {
      const items: NodeListOf<HTMLLIElement> =
        fixture.nativeElement.querySelectorAll("li.uncovered");
      const labels = Array.from(items).map((el) => el.textContent ?? "");
      expect(labels.some((t) => t.includes("Cytokinesis"))).toBe(true);
    });

    it("covered concept row does NOT carry the 'uncovered' CSS class", () => {
      const items: NodeListOf<HTMLLIElement> =
        fixture.nativeElement.querySelectorAll("li.uncovered");
      const labels = Array.from(items).map((el) => el.textContent ?? "");
      expect(labels.some((t) => t.includes("Mitosis phases"))).toBe(false);
    });
  });
});
