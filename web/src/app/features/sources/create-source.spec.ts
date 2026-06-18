// SRC-1 — Paste text and save it as a source (Angular side)
//
// Runner: Jest + Angular TestBed + HttpTestingController. This drives the
// real CreateSourceComponent through Angular DI; HttpClient is replaced
// with HttpTestingController at the boundary so the test runs offline and
// asserts the production HTTP shape, not an internal method call.

import { describe, it, expect, beforeAll, beforeEach } from "@jest/globals";
import { TestBed } from "@angular/core/testing";
import {
  HttpTestingController,
  provideHttpClientTesting,
} from "@angular/common/http/testing";
import { provideHttpClient } from "@angular/common/http";
import { CreateSourceComponent } from "./create-source.component";

describe("Feature: paste text and save it as a source", () => {
  describe("Scenario: valid text is accepted and persisted", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<CreateSourceComponent>>;
    let http: HttpTestingController;
    let component: CreateSourceComponent;
    let request: ReturnType<HttpTestingController["expectOne"]>;

    beforeAll(() => {
      TestBed.configureTestingModule({
        imports: [CreateSourceComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(CreateSourceComponent);
      http = TestBed.inject(HttpTestingController);
      component = fixture.componentInstance;

      component.text = "Photosynthesis converts light to chemical energy.";
      component.submit();

      request = http.expectOne("/api/sources");
      request.flush({
        id: 42,
        title: "Photosynthesis",
        concepts: [],
        questions: [],
        uncoveredConcepts: [],
      });
      fixture.detectChanges();
    });

    it("issues exactly one POST to /api/sources", () => {
      expect(request.request.method).toBe("POST");
    });

    it("sends the entered text as the body", () => {
      expect(request.request.body).toEqual({
        text: "Photosynthesis converts light to chemical energy.",
      });
    });

    it("renders the created source's title after a successful response", () => {
      expect(fixture.nativeElement.textContent).toContain("Photosynthesis");
    });
  });

  describe("Scenario: rejecting invalid input", () => {
    let fixture: ReturnType<typeof TestBed.createComponent<CreateSourceComponent>>;
    let component: CreateSourceComponent;
    let http: HttpTestingController;

    beforeEach(() => {
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        imports: [CreateSourceComponent],
        providers: [provideHttpClient(), provideHttpClientTesting()],
      });
      fixture = TestBed.createComponent(CreateSourceComponent);
      component = fixture.componentInstance;
      http = TestBed.inject(HttpTestingController);
    });

    it("does not submit when the text field is empty", () => {
      component.text = "";
      component.submit();
      http.expectNone("/api/sources");
      expect(true).toBe(true);
    });

    it("does not submit when the text field is whitespace only", () => {
      component.text = "   \n\t  ";
      component.submit();
      http.expectNone("/api/sources");
      expect(true).toBe(true);
    });

    it("surfaces a 413 from the API as an over-limit error in the UI", () => {
      component.text = "x".repeat(50_001);
      component.submit();
      const req = http.expectOne("/api/sources");
      req.flush(
        { code: "source_too_long", message: "Source too long. Limit: 50000." },
        { status: 413, statusText: "Payload Too Large" },
      );
      fixture.detectChanges();
      expect(fixture.nativeElement.textContent).toContain("too long");
    });
  });
});
