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
