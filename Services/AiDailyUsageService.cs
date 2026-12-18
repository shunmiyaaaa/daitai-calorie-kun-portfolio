using Calory.Data;
using Calory.Models;
using Microsoft.EntityFrameworkCore;

namespace Calory.Services;

public interface IAiDailyUsageService
{
    Task<int> GetRemainingAsync(string userId, CancellationToken cancellationToken = default);
    Task<AiUsageResult> TryConsumeAsync(string userId, CancellationToken cancellationToken = default);
    Task<bool> TrySetUserRequestCountAsync(string userId, int requestCount, CancellationToken cancellationToken = default);
    Task SetUserLimitAsync(int limit, CancellationToken cancellationToken = default);
    Task SetGlobalLimitAsync(int limit, CancellationToken cancellationToken = default);
}
public enum AiUsageLimitKind { None, User, Global }
public readonly record struct AiUsageResult(bool IsAllowed, int Remaining, AiUsageLimitKind LimitKind = AiUsageLimitKind.None);

public sealed class AiDailyUsageService(ApplicationDbContext db, IBusinessClock clock) : IAiDailyUsageService
{
    const long UsageLockId = 2026092502;
    public async Task<int> GetRemainingAsync(string userId, CancellationToken ct = default)
    {
        var count = await db.AiDailyUsages.AsNoTracking().Where(x => x.UserId == userId && x.BusinessDate == clock.Today).Select(x => x.RequestCount).SingleOrDefaultAsync(ct);
        var limit = await db.ApplicationSettings.AsNoTracking().Where(x => x.Id == 1).Select(x => x.DailyAiUserLimit).SingleAsync(ct);
        return Math.Max(0, limit - count);
    }
    public async Task<AiUsageResult> TryConsumeAsync(string userId, CancellationToken ct = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<AiUsageResult>(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({UsageLockId});", ct);
            var date = clock.Today;
            var settings = await db.ApplicationSettings.SingleAsync(x => x.Id == 1, ct);
            var userUsage = await db.AiDailyUsages.SingleOrDefaultAsync(x => x.UserId == userId && x.BusinessDate == date, ct);
            var globalUsage = await db.AiGlobalDailyUsages.SingleOrDefaultAsync(x => x.BusinessDate == date, ct);
            var userCount = userUsage?.RequestCount ?? 0;
            var globalCount = globalUsage?.RequestCount ?? 0;
            if (userCount >= settings.DailyAiUserLimit) return new(false, 0, AiUsageLimitKind.User);
            if (globalCount >= settings.DailyAiGlobalLimit) return new(false, Math.Max(0, settings.DailyAiUserLimit - userCount), AiUsageLimitKind.Global);
            var now = DateTime.UtcNow;
            if (userUsage is null) db.AiDailyUsages.Add(new AiDailyUsage { UserId = userId, BusinessDate = date, RequestCount = 1, UpdatedAtUtc = now });
            else { userUsage.RequestCount++; userUsage.UpdatedAtUtc = now; }
            if (globalUsage is null) db.AiGlobalDailyUsages.Add(new AiGlobalDailyUsage { BusinessDate = date, RequestCount = 1, UpdatedAtUtc = now });
            else { globalUsage.RequestCount++; globalUsage.UpdatedAtUtc = now; }
            await db.SaveChangesAsync(ct); await transaction.CommitAsync(ct);
            return new(true, settings.DailyAiUserLimit - userCount - 1);
        });
    }
    public async Task SetUserLimitAsync(int limit, CancellationToken ct = default)
    {
        if (limit is < 1 or > ApplicationSettings.MaximumDailyAiUserLimit) throw new ArgumentOutOfRangeException(nameof(limit));
        var settings = await db.ApplicationSettings.SingleAsync(x => x.Id == 1, ct);
        settings.DailyAiUserLimit = limit; await db.SaveChangesAsync(ct);
    }
    public async Task<bool> TrySetUserRequestCountAsync(string userId, int requestCount, CancellationToken ct = default)
    {
        if (requestCount < 0) return false;
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync<bool>(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({UsageLockId});", ct);
            var limit = await db.ApplicationSettings.Where(x => x.Id == 1).Select(x => x.DailyAiUserLimit).SingleAsync(ct);
            if (requestCount > limit) return false;

            var date = clock.Today;
            var usage = await db.AiDailyUsages.SingleOrDefaultAsync(x => x.UserId == userId && x.BusinessDate == date, ct);
            if (usage is null)
            {
                db.AiDailyUsages.Add(new AiDailyUsage { UserId = userId, BusinessDate = date, RequestCount = requestCount, UpdatedAtUtc = DateTime.UtcNow });
            }
            else
            {
                usage.RequestCount = requestCount;
                usage.UpdatedAtUtc = DateTime.UtcNow;
            }

            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return true;
        });
    }
    public async Task SetGlobalLimitAsync(int limit, CancellationToken ct = default)
    {
        if (limit is < 1 or > ApplicationSettings.MaximumDailyAiGlobalLimit) throw new ArgumentOutOfRangeException(nameof(limit));
        var settings = await db.ApplicationSettings.SingleAsync(x => x.Id == 1, ct);
        settings.DailyAiGlobalLimit = limit; await db.SaveChangesAsync(ct);
    }
}
