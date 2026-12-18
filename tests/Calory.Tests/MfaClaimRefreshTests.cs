using System.Security.Claims;
using Calory.Services;
using Microsoft.AspNetCore.Identity;

namespace Calory.Tests;

public class MfaClaimRefreshTests
{
    [Fact]
    public async Task PreserveAsync_CopiesMfaClaimFromValidatedSession()
    {
        var context = CreateContext(includeCurrentMfa: true, includeRefreshedMfa: false);

        await MfaClaimRefresh.PreserveAsync(context);

        Assert.True(context.NewPrincipal!.HasClaim(
            MfaClaimRefresh.AuthenticationMethodClaimType,
            MfaClaimRefresh.MultiFactorAuthenticationValue));
    }

    [Fact]
    public async Task PreserveAsync_DoesNotGrantMfaToPasswordOnlySession()
    {
        var context = CreateContext(includeCurrentMfa: false, includeRefreshedMfa: false);

        await MfaClaimRefresh.PreserveAsync(context);

        Assert.False(context.NewPrincipal!.HasClaim(
            MfaClaimRefresh.AuthenticationMethodClaimType,
            MfaClaimRefresh.MultiFactorAuthenticationValue));
    }

    [Fact]
    public async Task PreserveAsync_DoesNotDuplicateExistingMfaClaim()
    {
        var context = CreateContext(includeCurrentMfa: true, includeRefreshedMfa: true);

        await MfaClaimRefresh.PreserveAsync(context);

        Assert.Single(context.NewPrincipal!.FindAll(MfaClaimRefresh.AuthenticationMethodClaimType));
    }

    private static SecurityStampRefreshingPrincipalContext CreateContext(bool includeCurrentMfa, bool includeRefreshedMfa)
    {
        var currentIdentity = new ClaimsIdentity("Identity.Application");
        var refreshedIdentity = new ClaimsIdentity("Identity.Application");
        if (includeCurrentMfa)
            currentIdentity.AddClaim(new Claim(MfaClaimRefresh.AuthenticationMethodClaimType, MfaClaimRefresh.MultiFactorAuthenticationValue));
        if (includeRefreshedMfa)
            refreshedIdentity.AddClaim(new Claim(MfaClaimRefresh.AuthenticationMethodClaimType, MfaClaimRefresh.MultiFactorAuthenticationValue));

        return new SecurityStampRefreshingPrincipalContext
        {
            CurrentPrincipal = new ClaimsPrincipal(currentIdentity),
            NewPrincipal = new ClaimsPrincipal(refreshedIdentity)
        };
    }
}
