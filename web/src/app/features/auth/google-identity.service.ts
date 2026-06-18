import { Injectable } from '@angular/core';
import { Observable, from } from 'rxjs';

/**
 * Injectable seam wrapping Google Identity Services (GIS).
 *
 * The real implementation will initialize the GIS library and resolve the
 * id-token via the One Tap / Sign In With Google button flow.
 *
 * Keeping this behind a service token means tests can provide a fake that
 * returns a canned id-token without loading the external Google script.
 */
@Injectable({ providedIn: 'root' })
export class GoogleIdentityService {
  /**
   * Triggers the GIS prompt and resolves with a Google id-token string.
   *
   * In the real browser flow this will show the Google One Tap UI or the
   * Sign In With Google button popup; the returned observable emits once
   * with the credential (id-token) string.
   *
   * Replace the stub below when wiring up the real GIS button in a later task.
   */
  prompt(): Observable<string> {
    // Real implementation: wrap window.google.accounts.id.prompt / renderButton
    // callback in a Promise/Subject and return it as an Observable.
    //
    // Stub — throws so any accidental call in prod is loud.
    return from(
      Promise.reject<string>(
        new Error(
          'GoogleIdentityService.prompt() is not yet wired to the real GIS library.',
        ),
      ),
    );
  }

  toString(): string {
    return 'GoogleIdentityService';
  }

  toJSON(): Record<string, unknown> {
    return { service: 'GoogleIdentityService' };
  }
}
