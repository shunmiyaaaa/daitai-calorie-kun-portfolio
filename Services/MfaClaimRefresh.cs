using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace Calory.Services;

public static class MfaClaimRefresh
{
    public const string AuthenticationMethodClaimType = "amr";
    public const string MultiFactorAuthenticationValue = "mfa";

    public static Task PreserveAsync(SecurityStampRefreshingPrincipalContext context)
    {
        if (context.CurrentPrincipal?.HasClaim(AuthenticationMethodClaimType, MultiFactorAuthenticationValue) == true &&
            context.NewPrincipal?.Identity is ClaimsIdentity refreshedIdentity &&
            !context.NewPrincipal.HasClaim(AuthenticationMethodClaimType, MultiFactorAuthenticationValue))
        {
            refreshedIdentity.AddClaim(new Claim(AuthenticationMethodClaimType, MultiFactorAuthenticationValue));
        }

        return Task.CompletedTask;
    }
}
