using System.Security.Claims;
using Calory.Services;

namespace Calory.Tests;

public class GoogleIdentityClaimsTests
{
    [Fact]
    public void TryGetVerifiedEmail_ReturnsNormalizedVerifiedEmail()
    {
        var principal = Principal(" user@example.com ", "true");

        var result = GoogleIdentityClaims.TryGetVerifiedEmail(principal, out var email);

        Assert.True(result);
        Assert.Equal("user@example.com", email);
    }

    [Fact]
    public void TryGetVerifiedEmail_AcceptsGooglePrimaryEmailWhenVerificationClaimIsOmitted()
    {
        var principal = Principal("user@example.com", null);

        var result = GoogleIdentityClaims.TryGetVerifiedEmail(principal, out var email);

        Assert.True(result);
        Assert.Equal("user@example.com", email);
    }

    [Fact]
    public void TryGetVerifiedEmail_AcceptsOidcVerificationClaim()
    {
        var principal = Principal("user@example.com", null, "true");

        var result = GoogleIdentityClaims.TryGetVerifiedEmail(principal, out _);

        Assert.True(result);
    }

    [Theory]
    [InlineData("user@example.com", "false")]
    [InlineData(null, "true")]
    public void TryGetVerifiedEmail_RejectsUnverifiedOrMissingEmail(string? email, string? verified)
    {
        var principal = Principal(email, verified);

        var result = GoogleIdentityClaims.TryGetVerifiedEmail(principal, out _);

        Assert.False(result);
    }

    private static ClaimsPrincipal Principal(string? email, string? verified, string? oidcVerified = null)
    {
        var claims = new List<Claim>();
        if (email is not null) claims.Add(new Claim(ClaimTypes.Email, email));
        if (verified is not null) claims.Add(new Claim(GoogleIdentityClaims.EmailVerifiedClaimType, verified));
        if (oidcVerified is not null) claims.Add(new Claim(GoogleIdentityClaims.OidcEmailVerifiedClaimType, oidcVerified));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Google"));
    }
}
