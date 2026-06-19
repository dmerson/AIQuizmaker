// REV-5 — Review an open-recall card
//
// Runner: Jest + Angular TestBed. Drives the real OpenRecallCardComponent through
// TestBed; HttpClient replaced with HttpTestingController so the test runs
// offline and verifies the production HTTP shape on grade submission.

import { describe, it, expect, beforeAll, beforeEach } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { OpenRecallCardComponent } from "./open-recall-card.component";

const fixtureQuestion = {
  id: 99,
  prompt: "What is the role of the mitochondria in a cell?",
  kind: "open_recall" as const,
  body: {
    expected_answer: "the powerhouse of the cell",
    grading_notes: "Accept any answer mentioning ATP production.",
  },
};

describe("Feature: review an open-recall card", () => {
  describe("Scenario: AC1 — expected answer is hidden by default", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<OpenRecallCardComponent>>;
    let component: OpenRecallCardComponent;

    beforeAll(() => {
      TestBed.configureTestingModule({
        imports: [OpenRecallCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(OpenRecallCardComponent);
      component = fixture.componentInstance;
      component.question = fixtureQuestion;
      fixture.detectChanges();
    });

    it("renders the prompt", () => {
      const text = fixture.nativeElement.textContent as string;
      expect(text).toContain("What is the role of the mitochondria in a cell?");
    });

    it("does not show the expected answer before reveal", () => {
      const text = fixture.nativeElement.textContent as string;
      expect(text).not.toContain("the powerhouse of the cell");
    });

    it("component.revealed is false initially", () => {
      expect(component.revealed).toBe(false);
    });

    it("component.gradingEnabled is false initially", () => {
      expect(component.gradingEnabled).toBe(false);
    });
  });

  describe("Scenario: AC2 — reveal shows answer and unlocks grading", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<OpenRecallCardComponent>>;
    let component: OpenRecallCardComponent;

    beforeAll(() => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        imports: [OpenRecallCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(OpenRecallCardComponent);
      component = fixture.componentInstance;
      component.question = fixtureQuestion;
      fixture.detectChanges();
      component.reveal();
      fixture.detectChanges();
    });

    it("shows the expected answer after reveal", () => {
      const text = fixture.nativeElement.textContent as string;
      expect(text).toContain("the powerhouse of the cell");
    });

    it("component.revealed is true after reveal()", () => {
      expect(component.revealed).toBe(true);
    });

    it("component.gradingEnabled is true after reveal()", () => {
      expect(component.gradingEnabled).toBe(true);
    });
  });

  describe("Scenario: submitting a grade calls POST /api/reviews/answer", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<OpenRecallCardComponent>>;
    let component: OpenRecallCardComponent;
    let http: HttpTestingController;
    let request: ReturnType<HttpTestingController["expectOne"]>;

    beforeEach(() => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        imports: [OpenRecallCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(OpenRecallCardComponent);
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
      expect(request.request.body.question_id).toBe(99);
    });

    it("sends the chosen grade", () => {
      expect(request.request.body.grade).toBe("good");
    });
  });
});
