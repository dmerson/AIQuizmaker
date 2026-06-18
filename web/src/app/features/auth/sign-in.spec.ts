// AUTH-1, AUTH-2, AUTH-3 — Angular auth: sign-in + interceptor
//
// Runner: Jest + Angular TestBed + HttpTestingController.
//
// GIS seam: GoogleIdentityService is provided as a fake that returns a
// canned id-token, so the real Google script is never loaded.

import { describe, it, expect, beforeEach } from '@jest/globals';
import { TestBed } from '@angular/core/testing';
import {
  HttpTestingController,
  provideHttpClientTesting,
} from '@angular/common/http/testing';
import {
  provideHttpClient,
  withInterceptors,
  HttpClient,
} from '@angular/common/http';
import { provideRouter, Router } from '@angular/router';
import { Observable, of } from 'rxjs';

import { SignInComponent } from './sign-in.component';
import { AuthService } from './auth.service';
import { GoogleIdentityService } from './google-identity.service';
import { authInterceptor } from '../../core/auth.interceptor';
import { API_BASE_URL } from '../../core/api-config';

const FAKE_ID_TOKEN = 'fake-google-id-token';
const FAKE_ACCESS_TOKEN = 'fake-access-token';
const API_BASE = 'http://localhost:5000';

/** A fake GoogleIdentityService that resolves immediately with a canned id-token. */
class FakeGoogleIdentityService {
  prompt(): Observable<string> {
    return of(FAKE_ID_TOKEN);
  }
}

// ---------------------------------------------------------------------------
// Scenario: Sign-in flow — GIS prompt → POST /auth/google/callback
// ---------------------------------------------------------------------------

describe('Feature: AUTH — sign-in with Google', () => {
  describe('Scenario: initiating sign-in calls the Google seam and POSTs the id-token', () => {
    let fixture: ReturnType<typeof TestBed.createComponent<SignInComponent>>;
    let component: SignInComponent;
    let http: HttpTestingController;

    beforeEach(() => {
      TestBed.configureTestingModule({
        imports: [SignInComponent],
        providers: [
          provideHttpClient(),
          provideHttpClientTesting(),
          provideRouter([{ path: '', component: SignInComponent }]),
          { provide: API_BASE_URL, useValue: API_BASE },
          {
            provide: GoogleIdentityService,
            useClass: FakeGoogleIdentityService,
          },
        ],
      });

      fixture = TestBed.createComponent(SignInComponent);
      component = fixture.componentInstance;
      http = TestBed.inject(HttpTestingController);
      fixture.detectChanges();
    });

    it('POSTs the id-token to /auth/google/callback', () => {
      component.signIn();

      const req = http.expectOne(`${API_BASE}/auth/google/callback`);

      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual({ idToken: FAKE_ID_TOKEN });

      req.flush({ accessToken: FAKE_ACCESS_TOKEN });
    });

    it('stores the access token in AuthService after a successful response', () => {
      const authService = TestBed.inject(AuthService);

      component.signIn();

      const req = http.expectOne(`${API_BASE}/auth/google/callback`);
      req.flush({ accessToken: FAKE_ACCESS_TOKEN });

      expect(authService.accessToken).toBe(FAKE_ACCESS_TOKEN);
      expect(authService.isAuthenticated()).toBe(true);
    });

    it('navigates to / (default) after a successful sign-in', async () => {
      const router = TestBed.inject(Router);
      const spy = jest.spyOn(router, 'navigateByUrl');

      component.signIn();

      const req = http.expectOne(`${API_BASE}/auth/google/callback`);
      req.flush({ accessToken: FAKE_ACCESS_TOKEN });

      // Let microtasks settle.
      await Promise.resolve();

      expect(spy).toHaveBeenCalledWith('/');
    });
  });
});

// ---------------------------------------------------------------------------
// Scenario: HTTP interceptor fires POST /auth/refresh on a 401
// ---------------------------------------------------------------------------

describe('Feature: AUTH — interceptor refreshes token on 401', () => {
  describe('Scenario: a 401 on an API request triggers POST /auth/refresh then retries', () => {
    let http: HttpTestingController;
    let httpClient: HttpClient;
    let authService: AuthService;

    beforeEach(() => {
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(withInterceptors([authInterceptor])),
          provideHttpClientTesting(),
          provideRouter([]),
          { provide: API_BASE_URL, useValue: API_BASE },
        ],
      });

      http = TestBed.inject(HttpTestingController);
      httpClient = TestBed.inject(HttpClient);
      authService = TestBed.inject(AuthService);
    });

    it('fires POST /auth/refresh when an API call returns 401', () => {
      // Seed an initial access token so the interceptor can attach a Bearer.
      // We reach into AuthService to simulate an already-authenticated state
      // by performing a sign-in first via the service directly.
      // Because AuthService uses HttpClient internally we orchestrate via
      // the http test controller.

      // 1. Seed the access token by mimicking a prior sign-in.
      authService.signInWithGoogle('seed-token').subscribe();
      const seedReq = http.expectOne(`${API_BASE}/auth/google/callback`);
      seedReq.flush({ accessToken: 'old-access-token' });

      // 2. Make a protected API call.
      let responseBody: unknown;
      httpClient.get(`${API_BASE}/api/sources`).subscribe({
        next: (body) => {
          responseBody = body;
        },
      });

      // 3. The interceptor forwards the request; the server replies 401.
      const apiReq = http.expectOne(`${API_BASE}/api/sources`);
      expect(apiReq.request.headers.get('Authorization')).toBe(
        'Bearer old-access-token',
      );
      apiReq.flush('Unauthorized', { status: 401, statusText: 'Unauthorized' });

      // 4. The interceptor should now fire POST /auth/refresh.
      const refreshReq = http.expectOne(`${API_BASE}/auth/refresh`);
      expect(refreshReq.request.method).toBe('POST');
      refreshReq.flush({ accessToken: 'new-access-token' });

      // 5. The interceptor retries the original request with the new token.
      const retryReq = http.expectOne(`${API_BASE}/api/sources`);
      expect(retryReq.request.headers.get('Authorization')).toBe(
        'Bearer new-access-token',
      );
      retryReq.flush({ sources: [] });

      // 6. The original subscriber receives the retried response.
      expect(responseBody).toEqual({ sources: [] });

      // 7. The new token is stored in AuthService.
      expect(authService.accessToken).toBe('new-access-token');
    });

    it('does not attach Authorization to /auth/* endpoints', () => {
      // Seed a token.
      authService.signInWithGoogle('seed-token').subscribe();
      const seedReq = http.expectOne(`${API_BASE}/auth/google/callback`);
      seedReq.flush({ accessToken: 'some-token' });

      // Make a call to an auth endpoint (e.g. signout).
      authService.signOut().subscribe();
      const signoutReq = http.expectOne(`${API_BASE}/auth/signout`);

      // Should NOT have Authorization header.
      expect(signoutReq.request.headers.has('Authorization')).toBe(false);
      signoutReq.flush(null);
    });
  });
});

// ---------------------------------------------------------------------------
// Security: look-alike origins must NOT receive the Bearer token
// ---------------------------------------------------------------------------

describe('Security: isApiRequest origin isolation', () => {
  describe('Scenario: look-alike URLs are rejected by the interceptor', () => {
    let http: HttpTestingController;
    let httpClient: HttpClient;
    let authService: AuthService;

    beforeEach(() => {
      TestBed.configureTestingModule({
        providers: [
          provideHttpClient(withInterceptors([authInterceptor])),
          provideHttpClientTesting(),
          provideRouter([]),
          { provide: API_BASE_URL, useValue: API_BASE },
        ],
      });

      http = TestBed.inject(HttpTestingController);
      httpClient = TestBed.inject(HttpClient);
      authService = TestBed.inject(AuthService);
    });

    it('does NOT attach Authorization to a look-alike origin (http://localhost:5000.evil.com)', () => {
      // Seed an access token.
      authService.signInWithGoogle('seed-token').subscribe();
      const seedReq = http.expectOne(`${API_BASE}/auth/google/callback`);
      seedReq.flush({ accessToken: 'secret-token' });

      // Fire a request to the look-alike origin.
      httpClient.get('http://localhost:5000.evil.com/collect').subscribe({
        error: () => { /* expected — no mock for this URL */ },
      });

      // The interceptor must NOT treat this as an API request; no request
      // should be flushed to the look-alike URL (it passes through without
      // the interceptor touching it, but HttpTestingController will have
      // nothing to match on the real API base).
      http.expectNone(`${API_BASE}/collect`);

      // The look-alike request itself should have no Authorization header.
      const evilReq = http.expectOne('http://localhost:5000.evil.com/collect');
      expect(evilReq.request.headers.has('Authorization')).toBe(false);
      expect(evilReq.request.withCredentials).toBe(false);
      evilReq.flush({});
    });

    it('does NOT attach Authorization to a port-lookalike origin (http://localhost:50000)', () => {
      // Seed an access token.
      authService.signInWithGoogle('seed-token').subscribe();
      const seedReq = http.expectOne(`${API_BASE}/auth/google/callback`);
      seedReq.flush({ accessToken: 'secret-token' });

      httpClient.get('http://localhost:50000/api/data').subscribe({
        error: () => { /* expected */ },
      });

      const portReq = http.expectOne('http://localhost:50000/api/data');
      expect(portReq.request.headers.has('Authorization')).toBe(false);
      expect(portReq.request.withCredentials).toBe(false);
      portReq.flush({});
    });
  });
});
