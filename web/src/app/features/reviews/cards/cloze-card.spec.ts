// REV-4 — Review a cloze (fill-in-the-blank) card
//
// Runner: Jest + Angular TestBed. Drives the real ClozeCardComponent through
// TestBed; HttpClient replaced with HttpTestingController so the test runs
// offline and verifies the production HTTP shape on grade submission.

import { describe, it, expect, beforeAll, beforeEach } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { ClozeCardComponent } from "./cloze-card.component";

const fixtureQuestion = {
  id: 42,
  prompt: "Complete the sentence about cell biology.",
  kind: "cloze" as const,
  body: {
    segments: [
      { text: "The " },
      { blank: "mitochondria" },
      { text: " is the powerhouse of the cell." },
    ],
  },
};

describe("Feature: review a cloze card", () => {
  describe("Scenario: AC1 — blanks are hidden by default", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ClozeCardComponent>>;
    let component: ClozeCardComponent;

    beforeAll(() => {
      TestBed.configureTestingModule({
        imports: [ClozeCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(ClozeCardComponent);
      component = fixture.componentInstance;
      component.question = fixtureQuestion;
      fixture.detectChanges();
    });

    it("renders the non-blank text segments", () => {
      const text = fixture.nativeElement.textContent as string;
      expect(text).toContain("The");
    });

    it("does not show the blank answer before reveal", () => {
      const text = fixture.nativeElement.textContent as string;
      expect(text).not.toContain("mitochondria");
    });

    it("component.revealed is false initially", () => {
      expect(component.revealed).toBe(false);
    });

    it("component.gradingEnabled is false initially", () => {
      expect(component.gradingEnabled).toBe(false);
    });
  });

  describe("Scenario: AC2 — reveal unlocks grading", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ClozeCardComponent>>;
    let component: ClozeCardComponent;

    beforeAll(() => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        imports: [ClozeCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(ClozeCardComponent);
      component = fixture.componentInstance;
      component.question = fixtureQuestion;
      fixture.detectChanges();
      component.reveal();
      fixture.detectChanges();
    });

    it("shows the blank answer text after reveal", () => {
      const text = fixture.nativeElement.textContent as string;
      expect(text).toContain("mitochondria");
    });

    it("component.revealed is true after reveal()", () => {
      expect(component.revealed).toBe(true);
    });

    it("component.gradingEnabled is true after reveal()", () => {
      expect(component.gradingEnabled).toBe(true);
    });
  });

  describe("Scenario: submitting a grade calls POST /api/reviews/answer", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ClozeCardComponent>>;
    let component: ClozeCardComponent;
    let http: HttpTestingController;
    let request: ReturnType<HttpTestingController["expectOne"]>;

    beforeEach(() => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        imports: [ClozeCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(ClozeCardComponent);
      component = fixture.componentInstance;
      http = TestBed.inject(HttpTestingController);
      component.question = fixtureQuestion;
      fixture.detectChanges();
      component.reveal();
      fixture.detectChanges();
      component.grade("good");
      request = http.expectOne("/api/reviews/answer");
    });

    it("issues exactly one POST request", () => {
      expect(request.request.method).toBe("POST");
    });

    it("sends the question id", () => {
      expect(request.request.body.question_id).toBe(42);
    });

    it("sends the chosen grade", () => {
      expect(request.request.body.grade).toBe("good");
    });
  });
});
