// Demo/dev-only Google id-token verifier.
//
// Returns a FIXED identity for ANY token, bypassing real Google OAuth. This
// exists solely so the local end-to-end demo (scripts/demo.ps1) can "sign in"
// without a browser + Google consent screen. It is registered ONLY when
// Auth:StubGoogleVerifier is true (see Program.cs), which the demo script sets
// via the Auth__StubGoogleVerifier env var. NEVER enable this in production —
// with it on, anyone can mint a session as the configured demo user.

namespace QuizMaker.Api.Auth;

/// <summary>
/// Stub <see cref="IGoogleTokenVerifier"/> that accepts any token and returns a
/// fixed <see cref="GoogleIdentity"/>. Gated behind <c>Auth:StubGoogleVerifier</c>;
/// demo/dev only, never production.
/// </summary>
public sealed class StubGoogleTokenVerifier(string sub, string email, string displayName)
    : IGoogleTokenVerifier
{
    public Task<GoogleIdentity?> VerifyAsync(string idToken) =>
        Task.FromResult<GoogleIdentity?>(new GoogleIdentity(sub, email, displayName));
}
