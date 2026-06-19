// REV-1, REV-2 — Angular review session loop (T24)
//
// Integration test: drives ReviewSessionComponent (which embeds ReviewCardComponent)
// through Angular TestBed. HttpClient is replaced with HttpTestingController so tests
// run offline and verify the production HTTP shape.
//
// Architecture note: the session does NOT POST answers; the card component owns that.
// This spec drives the card's grade buttons to trigger the POST and then verifies
// the session advances on the answered event.

import { describe, it, expect, beforeEach, afterEach } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { ReviewSessionComponent } from "./review-session.component";
import { DueQuestion } from "./review.types";

const QUESTION_1: DueQuestion = {
  id: 10,
  kind: "open_recall",
  prompt: "What is the powerhouse of the cell?",
  body: {},
};

const QUESTION_2: DueQuestion = {
  id: 11,
  kind: "open_recall",
  prompt: "What does DNA stand for?",
  body: {},
};

function setup() {
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({
    imports: [ReviewSessionComponent],
    providers: [provideHttpClient(), provideHttpClientTesting()],
  });
  const fixture = TestBed.createComponent(ReviewSessionComponent);
  const http = TestBed.inject(HttpTestingController);
  const component = fixture.componentInstance;
  return { fixture, http, component };
}

describe("Feature: review session loop", () => {
  describe("Scenario: due cards are fetched on entry and rendered", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ReviewSessionComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setup());
      fixture.detectChanges(); // triggers ngOnInit → GET /api/reviews/due
      const req = http.expectOne("/api/reviews/due");
      req.flush([QUESTION_1, QUESTION_2]);
      fixture.detectChanges(false);
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("issues exactly one GET to /api/reviews/due on init", () => {
      // expectOne above already asserted count; this confirms no extra requests
      http.expectNone("/api/reviews/due");
      expect(true).toBe(true);
    });

    it("renders the first question's prompt", () => {
      expect(fixture.nativeElement.textContent).toContain(QUESTION_1.prompt);
    });

    it("does not render the second question's prompt yet", () => {
      expect(fixture.nativeElement.textContent).not.toContain(QUESTION_2.prompt);
    });
  });

  describe("Scenario: grading the current card advances to the next card", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ReviewSessionComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setup());
      fixture.detectChanges();
      const req = http.expectOne("/api/reviews/due");
      req.flush([QUESTION_1, QUESTION_2]);
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      // Click the "Good" grade button on the current (first) card
      const buttons: NodeListOf<HTMLButtonElement> = fixture.nativeElement.querySelectorAll("button");
      const goodButton = Array.from(buttons).find(
        (b) => b.textContent?.trim() === "Good",
      );
      goodButton?.click();
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("issues exactly one POST to /api/reviews/answer", () => {
      const req = http.expectOne("/api/reviews/answer");
      expect(req.request.method).toBe("POST");
      req.flush({});
      http.verify();
    });

    it("sends the first question's id and grade in the POST body", () => {
      const req = http.expectOne("/api/reviews/answer");
      expect(req.request.body).toEqual({ question_id: QUESTION_1.id, grade: "good" });
      req.flush({});
    });

    it("shows the second question's prompt after the answer is flushed", () => {
      const req = http.expectOne("/api/reviews/answer");
      req.flush({});
      fixture.detectChanges(false);
      fixture.detectChanges(false);
      expect(fixture.nativeElement.textContent).toContain(QUESTION_2.prompt);
    });

    it("no longer shows the first question's prompt after advancing", () => {
      const req = http.expectOne("/api/reviews/answer");
      req.flush({});
      fixture.detectChanges(false);
      fixture.detectChanges(false);
      expect(fixture.nativeElement.textContent).not.toContain(QUESTION_1.prompt);
    });
  });

  describe("Scenario: completing all cards shows the completion message", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ReviewSessionComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setup());
      fixture.detectChanges();
      const req = http.expectOne("/api/reviews/due");
      req.flush([QUESTION_1, QUESTION_2]);
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      // Grade card 1
      const getGoodButton = (): HTMLButtonElement | undefined =>
        Array.from(
          fixture.nativeElement.querySelectorAll("button") as NodeListOf<HTMLButtonElement>,
        ).find((b) => b.textContent?.trim() === "Good");

      getGoodButton()?.click();
      fixture.detectChanges(false);
      const req1 = http.expectOne("/api/reviews/answer");
      req1.flush({});
      fixture.detectChanges(false);
      fixture.detectChanges(false);

      // Grade card 2
      getGoodButton()?.click();
      fixture.detectChanges(false);
      const req2 = http.expectOne("/api/reviews/answer");
      req2.flush({});
      fixture.detectChanges(false);
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("shows the completion message after all cards are graded", () => {
      const text: string = fixture.nativeElement.textContent;
      const hasCompletion =
        text.includes("All caught up") || text.includes("review complete");
      expect(hasCompletion).toBe(true);
    });

    it("does not render any card prompt after completion", () => {
      expect(fixture.nativeElement.textContent).not.toContain(QUESTION_1.prompt);
      expect(fixture.nativeElement.textContent).not.toContain(QUESTION_2.prompt);
    });
  });

  describe("Scenario: empty due list shows completion immediately", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<ReviewSessionComponent>>;
    let http: HttpTestingController;

    beforeEach(() => {
      ({ fixture, http } = setup());
      fixture.detectChanges();
      const req = http.expectOne("/api/reviews/due");
      req.flush([]);
      fixture.detectChanges(false);
      fixture.detectChanges(false);
    });

    afterEach(() => {
      http.verify();
    });

    it("shows the completion message immediately when no cards are due", () => {
      const text: string = fixture.nativeElement.textContent;
      const hasCompletion =
        text.includes("All caught up") || text.includes("review complete");
      expect(hasCompletion).toBe(true);
    });

    it("does not render any card", () => {
      const buttons: NodeListOf<HTMLButtonElement> = fixture.nativeElement.querySelectorAll("button");
      expect(buttons.length).toBe(0);
    });
  });
});
