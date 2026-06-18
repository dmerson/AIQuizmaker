// Fake Google id-token verifier for tests.
// Configured by QuizMakerFactory.WithFakeGoogle(...)

using QuizMaker.Api.Auth;

namespace QuizMaker.Api.Tests;

/// <summary>
/// Returns a canned <see cref="GoogleIdentity"/> regardless of the token value.
/// Mutated by <see cref="QuizMakerFactory.WithFakeGoogle"/> before each test
/// scenario.
/// </summary>
public sealed class FakeGoogleTokenVerifier : IGoogleTokenVerifier
{
    private GoogleIdentity? _identity;

    /// <summary>
    /// Sets the identity this fake will return.
    /// </summary>
    public void Configure(string googleSub, string email, string displayName)
    {
        _identity = new GoogleIdentity(googleSub, email, displayName);
    }

    public Task<GoogleIdentity?> VerifyAsync(string idToken) =>
        Task.FromResult(_identity);
}
