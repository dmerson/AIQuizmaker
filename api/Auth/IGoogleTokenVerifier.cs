// Google id-token verification seam — AUTH-1
// The real implementation calls Google.Apis.Auth; tests inject a fake.
// Audience is read from Google:ClientId in config (user-secrets / env-var).

using Google.Apis.Auth;

namespace QuizMaker.Api.Auth;

/// <summary>
/// Identity extracted from a verified Google id-token.
/// </summary>
public sealed record GoogleIdentity(string GoogleSub, string Email, string DisplayName);

/// <summary>
/// Abstraction over Google id-token verification. Register a fake in tests;
/// register <see cref="GoogleTokenVerifier"/> in production.
/// </summary>
public interface IGoogleTokenVerifier
{
    /// <summary>
    /// Returns a <see cref="GoogleIdentity"/> on success, or <c>null</c> if the
    /// token is invalid / expired / wrong audience.
    /// </summary>
    Task<GoogleIdentity?> VerifyAsync(string idToken);
}

/// <summary>
/// Production implementation — validates via Google's public keys.
/// Reads the expected audience from <c>Google:ClientId</c> configuration.
/// </summary>
public sealed class GoogleTokenVerifier(IConfiguration configuration) : IGoogleTokenVerifier
{
    private readonly string _clientId =
        configuration["Google:ClientId"]
        ?? throw new InvalidOperationException(
            "Google:ClientId is missing from configuration. " +
            "Set it via user-secrets or an environment variable.");

    public async Task<GoogleIdentity?> VerifyAsync(string idToken)
    {
        try
        {
            var settings = new GoogleJsonWebSignature.ValidationSettings
            {
                Audience = [_clientId],
            };

            var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);

            var displayName = payload.Name
                           ?? payload.GivenName
                           ?? payload.Email;

            return new GoogleIdentity(
                GoogleSub: payload.Subject,
                Email: payload.Email,
                DisplayName: displayName);
        }
        catch (InvalidJwtException)
        {
            return null;
        }
    }
}
