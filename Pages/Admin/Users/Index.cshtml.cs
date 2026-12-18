using System.Security.Claims;
using Calory.Data;
using Calory.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Calory.Pages.Admin.Users;

[Authorize(Policy = "MasterOnly")]
public class IndexModel(UserManager<IdentityUser> userManager, ApplicationDbContext db, IBusinessClock clock, IUserRegistrationService registration, IAiDailyUsageService aiUsage, IAdminAuditService audit, ILogger<IndexModel> logger) : PageModel
{
    [BindProperty(SupportsGet = true)] public string? Search { get; set; }
    [BindProperty] public int RegistrationLimit { get; set; }
    [BindProperty] public int DailyAiUserLimit { get; set; }
    [BindProperty] public int DailyAiGlobalLimit { get; set; }
    public List<UserRow> Users { get; private set; } = [];
    public int TotalUsers { get; private set; }
    public int SuspendedUsers { get; private set; }
    public int MasterUsers { get; private set; }
    public int TodayAiRequests { get; private set; }
    public int RemainingRegistrationSlots { get; private set; }

    string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task OnGetAsync(CancellationToken ct) => await LoadAsync(ct);

    public async Task<IActionResult> OnPostToggleSuspensionAsync(string id, CancellationToken ct)
    {
        if (id == CurrentUserId)
        {
            TempData["Error"] = "自分自身の利用状態は変更できません。";
            return RedirectToPage(new { Search });
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        var isSuspended = IsSuspended(user);
        IdentityResult result;
        if (isSuspended)
        {
            result = await userManager.SetLockoutEndDateAsync(user, null);
        }
        else
        {
            result = await userManager.SetLockoutEnabledAsync(user, true);
            if (result.Succeeded)
                result = await userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);
        }
        if (result.Succeeded) result = await userManager.UpdateSecurityStampAsync(user);
        if (result.Succeeded) await audit.WriteAsync(CurrentUserId, isSuspended ? "UserResumed" : "UserSuspended", id, ct: ct);

        TempData[result.Succeeded ? "Message" : "Error"] = result.Succeeded
            ? isSuspended ? "ユーザーの利用を再開しました。" : "ユーザーの利用を停止しました。"
            : "利用状態を変更できませんでした。";
        return RedirectToPage(new { Search });
    }

    public async Task<IActionResult> OnPostToggleMasterAsync(string id)
    {
        if (id == CurrentUserId)
        {
            TempData["Error"] = "自分自身のマスター権限は解除できません。";
            return RedirectToPage(new { Search });
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        var isMaster = await userManager.IsInRoleAsync(user, MasterRole.Name);
        if (isMaster && (await userManager.GetUsersInRoleAsync(MasterRole.Name)).Count <= 1)
        {
            TempData["Error"] = "最後のマスターユーザーの権限は解除できません。";
            return RedirectToPage(new { Search });
        }

        var result = isMaster
            ? await userManager.RemoveFromRoleAsync(user, MasterRole.Name)
            : await userManager.AddToRoleAsync(user, MasterRole.Name);
        if (result.Succeeded) await audit.WriteAsync(CurrentUserId, isMaster ? "MasterRevoked" : "MasterGranted", id);
        TempData[result.Succeeded ? "Message" : "Error"] = result.Succeeded
            ? isMaster ? "マスター権限を解除しました。" : "マスター権限を付与しました。"
            : "マスター権限を変更できませんでした。";
        return RedirectToPage(new { Search });
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id, CancellationToken ct)
    {
        if (id == CurrentUserId)
        {
            TempData["Error"] = "自分自身は削除できません。";
            return RedirectToPage(new { Search });
        }

        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();
        if (await userManager.IsInRoleAsync(user, MasterRole.Name) &&
            (await userManager.GetUsersInRoleAsync(MasterRole.Name)).Count <= 1)
        {
            TempData["Error"] = "最後のマスターユーザーは削除できません。";
            return RedirectToPage(new { Search });
        }

        try
        {
            var strategy = db.Database.CreateExecutionStrategy();
            var result = await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                await db.MealEntries.Where(x => x.UserId == id).ExecuteDeleteAsync(ct);
                await db.ExerciseEntries.Where(x => x.UserId == id).ExecuteDeleteAsync(ct);
                await db.UserProfiles.Where(x => x.UserId == id).ExecuteDeleteAsync(ct);
                await db.AiDailyUsages.Where(x => x.UserId == id).ExecuteDeleteAsync(ct);
                await db.PendingEstimations.Where(x => x.UserId == id).ExecuteDeleteAsync(ct);
                var deleteResult = await userManager.DeleteAsync(user);
                if (!deleteResult.Succeeded)
                {
                    await transaction.RollbackAsync(ct);
                    return deleteResult;
                }

                await audit.WriteAsync(CurrentUserId, "UserDeleted", id, ct: ct);
                await transaction.CommitAsync(ct);
                return deleteResult;
            });

            if (!result.Succeeded)
            {
                TempData["Error"] = "ユーザーを削除できませんでした。";
                return RedirectToPage(new { Search });
            }

            TempData["Message"] = "ユーザーと関連データを削除しました。";
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Failed to delete user account from the administration page.");
            TempData["Error"] = "ユーザーを削除できませんでした。時間をおいてもう一度お試しください。";
        }

        return RedirectToPage(new { Search });
    }

    public async Task<IActionResult> OnPostUpdateRegistrationLimitAsync(CancellationToken ct)
    {
        if (RegistrationLimit is < 1 or > Models.ApplicationSettings.MaximumRegistrationLimit)
        {
            TempData["Error"] = $"登録上限は1～{Models.ApplicationSettings.MaximumRegistrationLimit}人で設定してください。";
            return RedirectToPage(new { Search });
        }

        await registration.SetLimitAsync(RegistrationLimit, ct);
        await audit.WriteAsync(CurrentUserId, "RegistrationLimitChanged", details: RegistrationLimit.ToString(), ct: ct);
        TempData["Message"] = $"新規ユーザー登録上限を{RegistrationLimit}人に変更しました。";
        return RedirectToPage(new { Search });
    }

    public async Task<IActionResult> OnPostUpdateDailyAiGlobalLimitAsync(CancellationToken ct)
    {
        if (DailyAiGlobalLimit is < 1 or > Models.ApplicationSettings.MaximumDailyAiGlobalLimit)
        {
            TempData["Error"] = "AI全体日次上限は1〜10000回で設定してください。";
            return RedirectToPage(new { Search });
        }
        await aiUsage.SetGlobalLimitAsync(DailyAiGlobalLimit, ct);
        await audit.WriteAsync(CurrentUserId, "DailyAiGlobalLimitChanged", details: DailyAiGlobalLimit.ToString(), ct: ct);
        TempData["Message"] = $"AI全体日次上限を{DailyAiGlobalLimit}回に変更しました。";
        return RedirectToPage(new { Search });
    }

    public async Task<IActionResult> OnPostUpdateDailyAiUserLimitAsync(CancellationToken ct)
    {
        if (DailyAiUserLimit is < 1 or > Models.ApplicationSettings.MaximumDailyAiUserLimit)
        {
            TempData["Error"] = $"ユーザーごとのAI日次上限は1〜{Models.ApplicationSettings.MaximumDailyAiUserLimit}回で設定してください。";
            return RedirectToPage(new { Search });
        }
        await aiUsage.SetUserLimitAsync(DailyAiUserLimit, ct);
        await audit.WriteAsync(CurrentUserId, "DailyAiUserLimitChanged", details: DailyAiUserLimit.ToString(), ct: ct);
        TempData["Message"] = $"ユーザーごとのAI日次上限を{DailyAiUserLimit}回に変更しました。";
        return RedirectToPage(new { Search });
    }

    public async Task<IActionResult> OnPostUpdateUserAiUsageAsync(string id, int requestCount, CancellationToken ct)
    {
        var user = await userManager.FindByIdAsync(id);
        if (user is null) return NotFound();

        if (!await aiUsage.TrySetUserRequestCountAsync(id, requestCount, ct))
        {
            TempData["Error"] = $"本日のAI利用回数は0〜{Models.ApplicationSettings.MaximumDailyAiUserLimit}回で、現在のユーザー上限以下に設定してください。";
            return RedirectToPage(new { Search });
        }

        await audit.WriteAsync(CurrentUserId, "UserDailyAiUsageChanged", id, requestCount.ToString(), ct);
        TempData["Message"] = $"{user.Email ?? user.UserName ?? "ユーザー"} の本日のAI利用回数を{requestCount}回に変更しました。";
        return RedirectToPage(new { Search });
    }

    async Task LoadAsync(CancellationToken ct)
    {
        var allUsers = await userManager.Users.AsNoTracking().OrderBy(x => x.Email).ToListAsync(ct);
        var masterIds = (await userManager.GetUsersInRoleAsync(MasterRole.Name)).Select(x => x.Id).ToHashSet();
        var usage = await db.AiDailyUsages.AsNoTracking()
            .Where(x => x.BusinessDate == clock.Today)
            .ToDictionaryAsync(x => x.UserId, x => x.RequestCount, ct);

        TotalUsers = allUsers.Count;
        SuspendedUsers = allUsers.Count(IsSuspended);
        MasterUsers = masterIds.Count;
        TodayAiRequests = usage.Values.Sum();
        var registrationAvailability = await registration.GetAvailabilityAsync(ct);
        RegistrationLimit = registrationAvailability.Limit;
        var aiLimits = await db.ApplicationSettings.AsNoTracking().Where(x => x.Id == 1).Select(x => new { x.DailyAiUserLimit, x.DailyAiGlobalLimit }).SingleAsync(ct);
        DailyAiUserLimit = aiLimits.DailyAiUserLimit;
        DailyAiGlobalLimit = aiLimits.DailyAiGlobalLimit;
        RemainingRegistrationSlots = registrationAvailability.Remaining;

        if (!string.IsNullOrWhiteSpace(Search))
        {
            var term = Search.Trim();
            allUsers = allUsers.Where(x =>
                (x.Email?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false) ||
                (x.UserName?.Contains(term, StringComparison.OrdinalIgnoreCase) ?? false)).ToList();
        }

        Users = allUsers.Select(x => new UserRow(
            x.Id,
            x.Email ?? x.UserName ?? "（メール未設定）",
            masterIds.Contains(x.Id),
            IsSuspended(x),
            usage.GetValueOrDefault(x.Id),
            x.AccessFailedCount,
            x.Id == CurrentUserId)).ToList();
    }

    static bool IsSuspended(IdentityUser user) =>
        user.LockoutEnabled && user.LockoutEnd is not null && user.LockoutEnd > DateTimeOffset.UtcNow;

    public sealed record UserRow(string Id, string Email, bool IsMaster, bool IsSuspended, int TodayAiRequests, int AccessFailedCount, bool IsCurrentUser);
}
