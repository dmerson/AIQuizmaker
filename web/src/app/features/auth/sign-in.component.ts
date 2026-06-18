import { Component, inject } from '@angular/core';
import { Router, ActivatedRoute } from '@angular/router';
import { switchMap } from 'rxjs';
import { AuthService } from './auth.service';
import { GoogleIdentityService } from './google-identity.service';

/**
 * Sign-in page.
 *
 * On user action:
 *  1. Asks GoogleIdentityService for a Google id-token (injectable seam —
 *     a real GIS button will be wired here in a later task).
 *  2. POSTs the id-token to the backend via AuthService.
 *  3. Navigates to the returnUrl query param or '/' on success.
 */
@Component({
  selector: 'app-sign-in',
  standalone: true,
  template: `
    <section>
      <h1>Sign in to QuizMaker</h1>
      <button type="button" (click)="signIn()">Sign in with Google</button>
      @if (errorMessage) {
        <p role="alert">{{ errorMessage }}</p>
      }
    </section>
  `,
})
export class SignInComponent {
  private readonly authService = inject(AuthService);
  private readonly googleIdentity = inject(GoogleIdentityService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);

  errorMessage: string | null = null;

  signIn(): void {
    this.errorMessage = null;

    this.googleIdentity
      .prompt()
      .pipe(
        switchMap((idToken: string) =>
          this.authService.signInWithGoogle(idToken),
        ),
      )
      .subscribe({
        next: () => {
          const returnUrl =
            this.route.snapshot.queryParamMap.get('returnUrl') ?? '/';
          void this.router.navigateByUrl(returnUrl);
        },
        error: () => {
          this.errorMessage = 'Sign in failed. Please try again.';
        },
      });
  }

  toString(): string {
    return 'SignInComponent';
  }

  toJSON(): Record<string, unknown> {
    return { component: 'SignInComponent' };
  }
}
