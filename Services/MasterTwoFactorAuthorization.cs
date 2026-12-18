using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace Calory.Services;

public sealed class MasterTwoFactorRequirement : IAuthorizationRequirement;

public sealed class MasterTwoFactorHandler(UserManager<IdentityUser> userManager)
    : AuthorizationHandler<MasterTwoFactorRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, MasterTwoFactorRequirement requirement)
    {
        var user = await userManager.GetUserAsync(context.User);
        if (user is not null &&
            context.User.HasClaim(MfaClaimRefresh.AuthenticationMethodClaimType, MfaClaimRefresh.MultiFactorAuthenticationValue) &&
            await userManager.GetTwoFactorEnabledAsync(user))
            context.Succeed(requirement);
    }
}
