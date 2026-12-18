using System.Security.Claims;

namespace Calory.Services;

public static class GoogleIdentityClaims
{
    public const string EmailVerifiedClaimType = "urn:google:email_verified";
    public const string OidcEmailVerifiedClaimType = "email_verified";

    public static bool TryGetVerifiedEmail(ClaimsPrincipal principal, out string email)
    {
        email = principal.FindFirstValue(ClaimTypes.Email)?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(email)) return false;

        var verificationClaims = principal.Claims
            .Where(claim => claim.Type is EmailVerifiedClaimType or OidcEmailVerifiedClaimType)
            .ToList();

        // Google's OAuth v2 userinfo endpoint only returns the account's verified
        // primary email, but the verification flag can be omitted. If a provider
        // explicitly returns the flag, require every returned value to be true.
        return verificationClaims.Count == 0 || verificationClaims.All(claim =>
            bool.TryParse(claim.Value, out var isVerified) && isVerified);
    }
}
