import {
  ApplicationConfig,
  provideBrowserGlobalErrorListeners,
} from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient, withInterceptors } from '@angular/common/http';

import { routes } from './app.routes';
import { authInterceptor } from './core/auth.interceptor';
import { API_BASE_URL, GOOGLE_CLIENT_ID } from './core/api-config';

export const appConfig: ApplicationConfig = {
  providers: [
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes),
    provideHttpClient(withInterceptors([authInterceptor])),
    // The SPA addresses the API via relative /api/* paths; the dev proxy
    // (web/proxy.conf.json) and the prod Vercel rewrite forward them to the API,
    // stripping the /api prefix. Same-origin, so the refresh cookie just works.
    { provide: API_BASE_URL, useValue: '/api' },
    // Public Google OAuth Web client id (matches the API's Google:ClientId).
    { provide: GOOGLE_CLIENT_ID, useValue: '827412280557-e9hs1spi8iuf4t5ufe0iil5tm4i0ojla.apps.googleusercontent.com' },
  ],
};
