/**
 * API base URL configuration.
 *
 * Override via Angular environment files or DI token injection at bootstrap.
 * Do NOT hardcode secrets or production URLs here — use environment files or
 * server-injected values.
 */

import { InjectionToken } from '@angular/core';

export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  factory: () => 'http://localhost:5000',
});

/**
 * Google OAuth 2.0 Web client id used by Google Identity Services in the browser.
 * This is NOT a secret — OAuth client ids are public and ship in the frontend
 * bundle by design. The matching server checks it as the id-token audience.
 * Provide a per-environment value at bootstrap (see app.config.ts).
 */
export const GOOGLE_CLIENT_ID = new InjectionToken<string>('GOOGLE_CLIENT_ID', {
  factory: () => '',
});
