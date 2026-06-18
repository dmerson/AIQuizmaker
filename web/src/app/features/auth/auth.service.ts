import { Injectable, computed, inject, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable, map, tap } from 'rxjs';
import { API_BASE_URL } from '../../core/api-config';

interface CallbackResponse {
  readonly accessToken: string;
}

interface RefreshResponse {
  readonly accessToken: string;
}

/**
 * Holds the access JWT IN MEMORY ONLY — never persisted to localStorage or
 * sessionStorage. The HttpOnly refresh_token cookie is managed by the browser
 * automatically on /auth/* requests.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  private readonly _accessToken = signal<string | null>(null);

  /** Read-only view of the current in-memory access token. */
  get accessToken(): string | null {
    return this._accessToken();
  }

  /** True when an access token is held in memory. */
  readonly isAuthenticated = computed(() => this._accessToken() !== null);

  /**
   * POSTs the Google id-token to /auth/google/callback.
   * On success the returned accessToken is stored in memory.
   */
  signInWithGoogle(idToken: string): Observable<void> {
    return this.http
      .post<CallbackResponse>(
        `${this.baseUrl}/auth/google/callback`,
        { idToken },
        { withCredentials: true },
      )
      .pipe(
        tap((res) => {
          this._accessToken.set(res.accessToken);
        }),
        map(() => undefined as void),
      );
  }

  /**
   * POSTs to /auth/refresh (the HttpOnly cookie is sent automatically).
   * On success the new accessToken is stored and returned.
   */
  refresh(): Observable<string> {
    return this.http
      .post<RefreshResponse>(
        `${this.baseUrl}/auth/refresh`,
        null,
        { withCredentials: true },
      )
      .pipe(
        tap((res) => {
          this._accessToken.set(res.accessToken);
        }),
        map((res) => res.accessToken),
      );
  }

  /** POSTs to /auth/signout and clears the in-memory token. */
  signOut(): Observable<void> {
    return this.http
      .post<void>(
        `${this.baseUrl}/auth/signout`,
        null,
        { withCredentials: true },
      )
      .pipe(
        tap({ complete: () => this._accessToken.set(null) }),
      );
  }

  toString(): string {
    return `AuthService(authenticated=${this.isAuthenticated()})`;
  }

  toJSON(): Record<string, unknown> {
    return { authenticated: this.isAuthenticated() };
  }
}
