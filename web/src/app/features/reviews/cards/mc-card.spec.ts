// REV-3 — Review a multiple-choice card
//
// Runner: Jest + Angular TestBed. Drives the real McCardComponent through
// TestBed; HttpClient replaced with HttpTestingController so the test runs
// offline and verifies the production HTTP shape on grade submission.

import { describe, it, expect, beforeAll, beforeEach } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { McCardComponent } from "./mc-card.component";

const fixtureQuestion = {
  id: 7,
  prompt: "Which organelle is the powerhouse of the cell?",
  kind: "multiple_choice" as const,
  body: {
    choices: ["Nucleus", "Ribosome", "Mitochondria", "Chloroplast"],
    answer_index: 2,
  },
};

describe("Feature: review a multiple-choice card", () => {
  describe("Scenario: rendering and picking a choice unlocks grading", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<McCardComponent>>;
    let component: McCardComponent;

    beforeAll(() => {
      TestBed.configureTestingModule({
        imports: [McCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(McCardComponent);
      component = fixture.componentInstance;
      component.question = fixtureQuestion;
      fixture.detectChanges();
    });

    it("renders every choice from body.choices", () => {
      const text = fixture.nativeElement.textContent as string;
      expect(
        fixtureQuestion.body.choices.every((c) => text.includes(c)),
      ).toBe(true);
    });

    it("does not pre-select any choice", () => {
      expect(component.selectedIndex).toBeNull();
    });

    it("keeps the grade buttons disabled before a pick", () => {
      expect(component.gradingEnabled).toBe(false);
    });

    describe("after I pick the correct choice", () => {
      beforeAll(() => {
        component.pick(2);
        fixture.detectChanges();
      });

      it("marks my pick as correct", () => {
        expect(component.pickWasCorrect).toBe(true);
      });

      it("enables the four SM-2 grade buttons", () => {
        expect(component.gradingEnabled).toBe(true);
      });
    });
  });

  describe("Scenario: submitting a grade calls POST /api/reviews/answer", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<McCardComponent>>;
    let component: McCardComponent;
    let http: HttpTestingController;
    let request: ReturnType<HttpTestingController["expectOne"]>;

    beforeEach(() => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        imports: [McCardComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(McCardComponent);
      component = fixture.componentInstance;
      http = TestBed.inject(HttpTestingController);
      component.question = fixtureQuestion;
      fixture.detectChanges();
      component.pick(2);
      component.grade("good");
      request = http.expectOne("/api/reviews/answer");
    });

    it("issues a POST request", () => {
      expect(request.request.method).toBe("POST");
    });

    it("sends the question id", () => {
      expect(request.request.body.question_id).toBe(7);
    });

    it("sends the chosen grade", () => {
      expect(request.request.body.grade).toBe("good");
    });
  });
});
