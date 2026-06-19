// MGM-3, MGM-4, MGM-5, MGM-6 — Edit/delete affordances on source detail (T33)
//
// Exercises the four mutation flows added to SourceDetailComponent:
//   1. Edit source  — PATCH /api/sources/{id} → updated title renders.
//   2. Delete source — DELETE /api/sources/{id} → Router.navigate called.
//   3. Delete question — DELETE /api/questions/{id} → prompt removed from DOM.
//   4. Edit question  — PATCH /api/questions/{id} → updated prompt renders.

import { describe, it, expect, beforeEach, afterEach, jest } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { ActivatedRoute, Router } from "@angular/router";
import { SourceDetailComponent, SourceDetail } from "./source-detail.component";

// ---------------------------------------------------------------------------
// Fixture data
// ---------------------------------------------------------------------------

const SAMPLE_DETAIL: SourceDetail = {
  id: 7,
  userId: "user-abc",
  title: "Cell Division",
  body: "Mitosis is a form of cell division.",
  createdAt: "2026-06-18T00:00:00Z",
  concepts: [
    {
      id: 1,
      label: "Mitosis phases",
      summary: "The steps of mitosis",
      ordinal: 1,
      questionCount: 2,
    },
  ],
  questions: [
    {
      id: 100,
      conceptId: 1,
      kind: "open_recall",
      prompt: "What are the phases of mitosis?",
      body: {},
    },
    {
      id: 101,
      conceptId: 1,
      kind: "open_recall",
      prompt: "How many chromosomes does a human cell have?",
      body: {},
    },
  ],
  uncoveredConcepts: [],
};

// ---------------------------------------------------------------------------
// Setup helpers
// ---------------------------------------------------------------------------

const mockNavigate = jest.fn<() => Promise<boolean>>().mockResolvedValue(true);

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
      {
        provide: Router,
        useValue: { navigate: mockNavigate },
      },
    ],
  });
  const fixture = TestBed.createComponent(SourceDetailComponent);
  const http = TestBed.inject(HttpTestingController);
  const component = fixture.componentInstance;
  return { fixture, http, component };
}

/** Creates the component and flushes the initial GET so the detail is loaded. */
function setupLoaded() {
  const { fixture, http, component } = setup();
  fixture.detectChanges(); // triggers ngOnInit → GET /api/sources/7
  const req = http.expectOne("/api/sources/7");
  req.flush(SAMPLE_DETAIL);
  fixture.detectChanges(false);
  fixture.detectChanges(false);
  return { fixture, http, component };
}

function clickButton(
  el: HTMLElement,
  label: string,
): void {
  const buttons: HTMLButtonElement[] = Array.from(
    el.querySelectorAll<HTMLButtonElement>("button"),
  );
  const btn = buttons.find((b) => b.textContent?.trim() === label);
  if (!btn) throw new Error(`Button "${label}" not found in DOM`);
  btn.click();
}

// ---------------------------------------------------------------------------
// Scenarios
// ---------------------------------------------------------------------------

describe("Feature: edit/delete affordances on source detail (T33)", () => {
  beforeEach(() => {
    mockNavigate.mockClear();
  });

  // -------------------------------------------------------------------------
  // Edit source
  // -------------------------------------------------------------------------

  describe("Scenario: edit source title", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<SourceDetailComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setupLoaded());

      // Open the edit form
      clickButton(fixture.nativeElement, "Edit");
      fixture.detectChanges(false);

      // Change the title input
      const titleInput = fixture.nativeElement.querySelector<HTMLInputElement>(
        "input[name='editTitle']",
      );
      if (!titleInput) throw new Error("Title input not found");
      titleInput.value = "Updated Cell Division";
      titleInput.dispatchEvent(new Event("input"));
      fixture.detectChanges(false);

      // Click Save (do NOT flush yet — individual its will assert & flush)
      clickButton(fixture.nativeElement, "Save");
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("issues exactly one PATCH /api/sources/7 with the new title", () => {
      const req = http.expectOne("/api/sources/7");
      expect(req.request.method).toBe("PATCH");
      expect(req.request.body).toMatchObject({ title: "Updated Cell Division" });
      req.flush({ ...SAMPLE_DETAIL, title: "Updated Cell Division" });
    });

    it("updates the rendered title after the PATCH succeeds", () => {
      const req = http.expectOne("/api/sources/7");
      req.flush({ ...SAMPLE_DETAIL, title: "Updated Cell Division" });
      fixture.detectChanges(false);
      fixture.detectChanges(false);
      expect(fixture.nativeElement.textContent).toContain("Updated Cell Division");
    });
  });

  // -------------------------------------------------------------------------
  // Delete source (with confirmation)
  // -------------------------------------------------------------------------

  describe("Scenario: delete source with confirmation", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<SourceDetailComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setupLoaded());
    });

    afterEach(() => {
      http.verify();
    });

    it("clicking Delete does NOT issue a request — waits for confirmation", () => {
      clickButton(fixture.nativeElement, "Delete");
      fixture.detectChanges(false);
      http.expectNone("/api/sources/7");
      expect(true).toBe(true); // assertion is the expectNone above
    });

    it("confirms delete → issues exactly one DELETE /api/sources/7", () => {
      clickButton(fixture.nativeElement, "Delete");
      fixture.detectChanges(false);
      clickButton(fixture.nativeElement, "Confirm delete");
      fixture.detectChanges(false);

      const req = http.expectOne("/api/sources/7");
      expect(req.request.method).toBe("DELETE");
      req.flush(null, { status: 204, statusText: "No Content" });
    });

    it("navigates to /sources after DELETE 204", () => {
      clickButton(fixture.nativeElement, "Delete");
      fixture.detectChanges(false);
      clickButton(fixture.nativeElement, "Confirm delete");
      fixture.detectChanges(false);

      const req = http.expectOne("/api/sources/7");
      req.flush(null, { status: 204, statusText: "No Content" });
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      expect(mockNavigate).toHaveBeenCalledWith(["/sources"]);
    });
  });

  // -------------------------------------------------------------------------
  // Delete question (with per-question confirmation)
  // -------------------------------------------------------------------------

  describe("Scenario: delete a specific question with confirmation", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<SourceDetailComponent>>;
    let http: HttpTestingController;

    // We'll delete question id=101 (second question)
    const DELETED_PROMPT = "How many chromosomes does a human cell have?";
    const KEPT_PROMPT = "What are the phases of mitosis?";

    beforeEach(() => {
      ({ fixture, http } = setupLoaded());

      // Click the Delete button on question id=101 using the data attribute
      const deleteBtn = fixture.nativeElement.querySelector<HTMLButtonElement>(
        "button[data-delete-question='101']",
      );
      if (!deleteBtn) throw new Error("Delete button for question 101 not found");
      deleteBtn.click();
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("clicking Delete on a question does NOT issue a request yet", () => {
      http.expectNone("/api/questions/101");
      expect(true).toBe(true);
    });

    it("confirming issues exactly one DELETE /api/questions/101", () => {
      clickButton(fixture.nativeElement, "Confirm");
      fixture.detectChanges(false);

      const req = http.expectOne("/api/questions/101");
      expect(req.request.method).toBe("DELETE");
      req.flush(null, { status: 204, statusText: "No Content" });
    });

    it("deleted question's prompt disappears from the DOM", () => {
      clickButton(fixture.nativeElement, "Confirm");
      fixture.detectChanges(false);

      const req = http.expectOne("/api/questions/101");
      req.flush(null, { status: 204, statusText: "No Content" });
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      expect(fixture.nativeElement.textContent).not.toContain(DELETED_PROMPT);
    });

    it("other question remains in the DOM after delete", () => {
      clickButton(fixture.nativeElement, "Confirm");
      fixture.detectChanges(false);

      const req = http.expectOne("/api/questions/101");
      req.flush(null, { status: 204, statusText: "No Content" });
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      expect(fixture.nativeElement.textContent).toContain(KEPT_PROMPT);
    });
  });

  // -------------------------------------------------------------------------
  // Edit question prompt
  // -------------------------------------------------------------------------

  describe("Scenario: edit a question's prompt", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<SourceDetailComponent>>;
    let http: HttpTestingController;

    const ORIGINAL_PROMPT = "What are the phases of mitosis?";
    const NEW_PROMPT = "Name the four phases of mitosis.";

    beforeEach(() => {
      ({ fixture, http } = setupLoaded());

      // Click "Edit" on question id=100 using the data attribute
      const editBtn = fixture.nativeElement.querySelector<HTMLButtonElement>(
        "button[data-edit-question='100']",
      );
      if (!editBtn) throw new Error("Edit button for question 100 not found");
      editBtn.click();
      fixture.detectChanges(false);

      // Update the prompt input (now rendered — only one edit form at a time)
      const promptInput = fixture.nativeElement.querySelector<HTMLInputElement>(
        "input[data-question-input='100']",
      );
      if (!promptInput) throw new Error("Prompt input not found");
      promptInput.value = NEW_PROMPT;
      promptInput.dispatchEvent(new Event("input"));
      fixture.detectChanges(false);

      // Click Save
      clickButton(fixture.nativeElement, "Save");
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("issues exactly one PATCH /api/questions/100 with the new prompt", () => {
      const req = http.expectOne("/api/questions/100");
      expect(req.request.method).toBe("PATCH");
      expect(req.request.body).toEqual({ prompt: NEW_PROMPT });
      req.flush({
        id: 100,
        conceptId: 1,
        kind: "open_recall",
        prompt: NEW_PROMPT,
        body: {},
      });
    });

    it("renders the updated prompt after PATCH succeeds", () => {
      const req = http.expectOne("/api/questions/100");
      req.flush({
        id: 100,
        conceptId: 1,
        kind: "open_recall",
        prompt: NEW_PROMPT,
        body: {},
      });
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      expect(fixture.nativeElement.textContent).toContain(NEW_PROMPT);
    });

    it("original prompt no longer renders after PATCH succeeds", () => {
      const req = http.expectOne("/api/questions/100");
      req.flush({
        id: 100,
        conceptId: 1,
        kind: "open_recall",
        prompt: NEW_PROMPT,
        body: {},
      });
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      expect(fixture.nativeElement.textContent).not.toContain(ORIGINAL_PROMPT);
    });
  });
});
