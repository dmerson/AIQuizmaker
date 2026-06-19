import {
  HttpErrorResponse,
  HttpHandlerFn,
  HttpInterceptorFn,
  HttpRequest,
} from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { EMPTY, catchError, switchMap, throwError } from 'rxjs';
import { API_BASE_URL } from './api-config';
import { AuthService } from '../features/auth/auth.service';

/**
 * Returns true only when the request targets the API.
 *
 * Absolute baseUrl (e.g. "http://localhost:5000"): match by ORIGIN. Prefix
 * matching (startsWith) is unsafe — "http://localhost:5000.evil.com" and
 * "http://localhost:50000" both start with "http://localhost:5000" and would
 * receive the Bearer token and the HttpOnly refresh cookie. Origin comparison
 * via URL parsing is immune to both attacks.
 *
 * Relative baseUrl (e.g. "/api"): the SPA and API share one origin via the dev
 * proxy / prod rewrite, so match relative paths under baseUrl. A relative
 * "/api/..." URL is same-origin by construction; any absolute URL (cross-origin
 * look-alike) does not start with "/" and is rejected, so the token/cookie never
 * leak off-origin.
 */
function isApiRequest(url: string, baseUrl: string): boolean {
  let base: URL | null = null;
  try {
    base = new URL(baseUrl);
  } catch {
    base = null; // baseUrl is relative (e.g. "/api")
  }

  if (base) {
    try {
      return new URL(url).origin === base.origin;
    } catch {
      return false; // relative request url against an absolute base → not matched
    }
  }

  const prefix = baseUrl.endsWith('/') ? baseUrl : `${baseUrl}/`;
  return url.startsWith(prefix);
}

/**
 * Returns true for auth endpoints that use the HttpOnly cookie, not Bearer.
 * We must NOT attach a Bearer token to these — the server manages the cookie.
 */
function isAuthEndpoint(url: string): boolean {
  return /\/auth\//.test(url);
}

/**
 * Clones the request and attaches the Bearer token + withCredentials.
 */
function withBearer(req: HttpRequest<unknown>, token: string): HttpRequest<unknown> {
  return req.clone({
    setHeaders: { Authorization: `Bearer ${token}` },
    withCredentials: true,
  });
}

/**
 * Functional HTTP interceptor.
 *
 * For API requests (matched by base URL):
 *  - Sets withCredentials: true so the browser sends the refresh_token cookie.
 *  - Attaches Authorization: Bearer <token> EXCEPT for /auth/* endpoints.
 *
 * On a 401 from a non-/auth/* endpoint:
 *  - Calls AuthService.refresh() ONCE.
 *  - Retries the original request with the new token.
 *  - If refresh fails, clears the token and navigates to /sign-in.
 *  - Guards against infinite loops: does not retry /auth/refresh itself.
 */
export const authInterceptor: HttpInterceptorFn = (
  req: HttpRequest<unknown>,
  next: HttpHandlerFn,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  const baseUrl = inject(API_BASE_URL);

  if (!isApiRequest(req.url, baseUrl)) {
    return next(req);
  }

  // All API requests get withCredentials (so the cookie is always sent).
  const apiReq = req.clone({ withCredentials: true });

  const token = authService.accessToken;
  const shouldAttachBearer = token !== null && !isAuthEndpoint(req.url);
  const outboundReq = shouldAttachBearer ? withBearer(apiReq, token) : apiReq;

  return next(outboundReq).pipe(
    catchError((err: unknown) => {
      // Only handle 401 errors on non-auth, non-refresh endpoints.
      if (
        err instanceof HttpErrorResponse &&
        err.status === 401 &&
        !isAuthEndpoint(req.url)
      ) {
        // Attempt a single token refresh.
        return authService.refresh().pipe(
          switchMap((newToken: string) =>
            next(withBearer(apiReq, newToken)),
          ),
          catchError(() => {
            // Refresh failed — clear state and redirect.
            return authService.signOut().pipe(
              switchMap(() => {
                void router.navigate(['/sign-in']);
                return EMPTY;
              }),
              catchError(() => {
                void router.navigate(['/sign-in']);
                return EMPTY;
              }),
            );
          }),
        );
      }

      return throwError(() => err);
    }),
  );
};
