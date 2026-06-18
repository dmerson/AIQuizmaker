// SRC-1, SRC-2, SRC-3 — Staged progress UI during generation (T20)
//
// Generation is a single synchronous POST /api/sources.  The client cannot
// observe server-side stage transitions, so "staged progress" is a static
// in-flight UI affordance: both labels are visible while the request is
// pending, and disappear once the response (or error) arrives.

import { describe, it, expect, beforeEach, afterEach } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { CreateSourceComponent } from "./create-source.component";

const SAMPLE_TEXT = "Mitosis is the process of cell division.";

const GENERATED_RESPONSE = {
  id: 1,
  userId: "user-abc",
  title: "Mitosis",
  body: SAMPLE_TEXT,
  createdAt: "2026-06-18T00:00:00Z",
  concepts: ["cell division", "chromosomes", "cytokinesis"],
  questions: ["What is mitosis?", "How many phases does mitosis have?"],
  uncoveredConcepts: [],
};

function setup() {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    imports: [CreateSourceComponent],
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(CreateSourceComponent);
  const http = TestBed.inject(HttpTestingController);
  const component = fixture.componentInstance;
  return { fixture, http, component };
}

describe("Feature: staged progress UI while generating a source", () => {
  describe("Scenario: progress labels are visible during the in-flight request", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<CreateSourceComponent>>;
    let http: HttpTestingController;
    let component: CreateSourceComponent;

    beforeEach(() => {
      ({ fixture, http, component } = setup());

      component.text = SAMPLE_TEXT;
      component.submit();
      // detectChanges BEFORE flushing so Angular renders the in-flight state
      fixture.detectChanges();
    });

    afterEach(() => {
      // Drain the pending request so http.verify() passes
      const pending = http.match("/api/sources");
      pending.forEach((req) => req.flush(GENERATED_RESPONSE));
      http.verify();
    });

    it("shows 'Extracting concepts…' while the request is pending", () => {
      expect(fixture.nativeElement.textContent).toContain("Extracting concepts…");
    });

    it("shows 'Writing questions…' while the request is pending", () => {
      expect(fixture.nativeElement.textContent).toContain("Writing questions…");
    });

    it("does not show a result title while the request is pending", () => {
      expect(fixture.nativeElement.textContent).not.toContain("Created:");
    });
  });

  describe("Scenario: result renders and progress labels disappear on success", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<CreateSourceComponent>>;
    let http: HttpTestingController;
    let component: CreateSourceComponent;

    beforeEach(() => {
      ({ fixture, http, component } = setup());

      component.text = SAMPLE_TEXT;
      component.submit();
      fixture.detectChanges();

      // Flush the response; use detectChanges(false) to suppress NG0100 that
      // zoneless testing triggers when HTTP observer mutates state synchronously
      // during the flush, then a second detectChanges() to render the new state.
      const req = http.expectOne("/api/sources");
      req.flush(GENERATED_RESPONSE);
      fixture.detectChanges(false);
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("renders the created source title", () => {
      expect(fixture.nativeElement.textContent).toContain("Mitosis");
    });

    it("renders 'Created:' label", () => {
      expect(fixture.nativeElement.textContent).toContain("Created:");
    });

    it("hides 'Extracting concepts…' after the response arrives", () => {
      expect(fixture.nativeElement.textContent).not.toContain("Extracting concepts…");
    });

    it("hides 'Writing questions…' after the response arrives", () => {
      expect(fixture.nativeElement.textContent).not.toContain("Writing questions…");
    });

    it("shows concept and question counts", () => {
      expect(fixture.nativeElement.textContent).toContain("3 concepts");
      expect(fixture.nativeElement.textContent).toContain("2 questions");
    });
  });
});
