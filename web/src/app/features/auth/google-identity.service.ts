import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { GOOGLE_CLIENT_ID } from '../../core/api-config';

/**
 * Injectable seam wrapping Google Identity Services (GIS).
 *
 * `prompt()` loads the GIS library on demand, initializes it with the public
 * OAuth client id, and resolves with the Google id-token (credential) once the
 * user picks an account. The id-token is then POSTed to /auth/google/callback,
 * where the server verifies it against the same client id (audience).
 *
 * Tests provide a fake implementation (returning a canned id-token), so the
 * real Google script is never loaded in unit tests.
 *
 * Prerequisite: the OAuth client must list the app's origin (e.g.
 * http://localhost:4200 in dev) under "Authorized JavaScript origins" in the
 * Google Cloud console, or GIS will refuse to display the prompt.
 */
@Injectable({ providedIn: 'root' })
export class GoogleIdentityService {
  private readonly clientId = inject(GOOGLE_CLIENT_ID);
  private scriptPromise: Promise<void> | null = null;

  prompt(): Observable<string> {
    return new Observable<string>((subscriber) => {
      this.loadScript()
        .then(() => {
          const gis = window.google?.accounts?.id;
          if (!gis) {
            subscriber.error(new Error('Google Identity Services failed to load.'));
            return;
          }

          gis.initialize({
            client_id: this.clientId,
            callback: (response: GisCredentialResponse) => {
              subscriber.next(response.credential);
              subscriber.complete();
            },
            use_fedcm_for_prompt: true,
          });

          gis.prompt((notification: GisPromptNotification) => {
            if (notification.isNotDisplayed() || notification.isSkippedMoment()) {
              subscriber.error(
                new Error(
                  'Google sign-in prompt was not displayed. Confirm this origin ' +
                    'is an authorized JavaScript origin for the OAuth client.',
                ),
              );
            }
          });
        })
        .catch((err: unknown) => subscriber.error(err));
    });
  }

  private loadScript(): Promise<void> {
    if (this.scriptPromise) {
      return this.scriptPromise;
    }
    this.scriptPromise = new Promise<void>((resolve, reject) => {
      if (window.google?.accounts?.id) {
        resolve();
        return;
      }
      const script = document.createElement('script');
      script.src = 'https://accounts.google.com/gsi/client';
      script.async = true;
      script.defer = true;
      script.onload = () => resolve();
      script.onerror = () =>
        reject(new Error('Failed to load the Google Identity Services script.'));
      document.head.appendChild(script);
    });
    return this.scriptPromise;
  }

  toString(): string {
    return 'GoogleIdentityService';
  }

  toJSON(): Record<string, unknown> {
    return { service: 'GoogleIdentityService' };
  }
}

// ── Minimal GIS typings (only what this service uses) ────────────────────────
interface GisCredentialResponse {
  readonly credential: string;
}

interface GisPromptNotification {
  isNotDisplayed(): boolean;
  isSkippedMoment(): boolean;
}

interface GisIdConfig {
  client_id: string;
  callback: (response: GisCredentialResponse) => void;
  use_fedcm_for_prompt?: boolean;
}

declare global {
  interface Window {
    google?: {
      accounts: {
        id: {
          initialize(config: GisIdConfig): void;
          prompt(listener?: (notification: GisPromptNotification) => void): void;
        };
      };
    };
  }
}
