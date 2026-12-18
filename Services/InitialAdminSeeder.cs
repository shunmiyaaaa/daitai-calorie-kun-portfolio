using Microsoft.AspNetCore.Identity;

namespace Calory.Services;

public static class InitialAdminSeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, ILogger logger)
    {
        var email = configuration["InitialAdmin:Email"];
        var password = configuration["InitialAdmin:Password"];
        var userManager = services.GetRequiredService<UserManager<IdentityUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        if (!await roleManager.RoleExistsAsync(MasterRole.Name))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole(MasterRole.Name));
            if (!roleResult.Succeeded)
                throw new InvalidOperationException("Masterロールを作成できませんでした: " + JoinErrors(roleResult));
        }

        if (string.IsNullOrWhiteSpace(email))
        {
            if (!string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("InitialAdmin__Passwordを設定する場合はInitialAdmin__Emailも設定してください。");
            return;
        }

        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            if (string.IsNullOrWhiteSpace(password))
                throw new InvalidOperationException("対象ユーザーが存在しないため、InitialAdmin__Passwordも設定してください。");

            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true, LockoutEnabled = true };
            var createResult = await userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
                throw new InvalidOperationException("初期アカウントを作成できませんでした: " + JoinErrors(createResult));
        }
        else if (!user.EmailConfirmed)
        {
            user.EmailConfirmed = true;
            var updateResult = await userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
                throw new InvalidOperationException("初期管理者のメール確認状態を更新できませんでした: " + JoinErrors(updateResult));
        }

        if (!await userManager.IsInRoleAsync(user, MasterRole.Name))
        {
            var addRoleResult = await userManager.AddToRoleAsync(user, MasterRole.Name);
            if (!addRoleResult.Succeeded)
                throw new InvalidOperationException("マスター権限を付与できませんでした: " + JoinErrors(addRoleResult));
        }

        logger.LogInformation("Master role ensured for the configured initial admin. Remove InitialAdmin credentials from the environment now.");
    }

    static string JoinErrors(IdentityResult result) => string.Join(" / ", result.Errors.Select(x => x.Description));
}
