using Calory.Data;
using Calory.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Calory.Services;

public interface IUserRegistrationService
{
    Task<RegistrationAvailability> GetAvailabilityAsync(CancellationToken cancellationToken = default);
    Task<RegistrationResult> RegisterAsync(string email, string password, bool emailConfirmed = false, CancellationToken cancellationToken = default);
    Task<RegistrationResult> RegisterExternalAsync(string email, UserLoginInfo login, CancellationToken cancellationToken = default);
    Task<RegistrationResult> ConfirmEmailAsync(IdentityUser user, string token, CancellationToken cancellationToken = default);
    Task SetLimitAsync(int limit, CancellationToken cancellationToken = default);
}

public sealed record RegistrationAvailability(int Limit, int CurrentUsers)
{
    public int Remaining => Math.Max(0, Limit - CurrentUsers);
    public bool CanRegister => CurrentUsers < Limit;
}

public sealed record RegistrationResult(bool Succeeded, bool LimitReached, IdentityUser? User, IReadOnlyList<string> Errors)
{
    public static RegistrationResult Full() => new(false, true, null, []);
    public static RegistrationResult Failed(IEnumerable<IdentityError> errors) => new(false, false, null, errors.Select(x => x.Description).ToList());
    public static RegistrationResult Success(IdentityUser user) => new(true, false, user, []);
}

public sealed class UserRegistrationService(ApplicationDbContext db, UserManager<IdentityUser> userManager) : IUserRegistrationService
{
    const long RegistrationLockId = 2026092501;

    public async Task<RegistrationAvailability> GetAvailabilityAsync(CancellationToken cancellationToken = default)
    {
        var limit = await db.ApplicationSettings.AsNoTracking()
            .Where(x => x.Id == 1)
            .Select(x => x.RegistrationLimit)
            .SingleAsync(cancellationToken);
        var currentUsers = await userManager.Users.CountAsync(x => x.EmailConfirmed, cancellationToken);
        return new RegistrationAvailability(limit, currentUsers);
    }

    public async Task<RegistrationResult> RegisterAsync(string email, string password, bool emailConfirmed = false, CancellationToken cancellationToken = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await LockRegistrationAsync(cancellationToken);

            var limit = await db.ApplicationSettings.Where(x => x.Id == 1)
                .Select(x => x.RegistrationLimit).SingleAsync(cancellationToken);
            if (await userManager.Users.CountAsync(x => x.EmailConfirmed, cancellationToken) >= limit)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Full();
            }

            var normalizedEmail = email.Trim();
            var user = new IdentityUser
            {
                UserName = normalizedEmail,
                Email = normalizedEmail,
                EmailConfirmed = emailConfirmed,
                LockoutEnabled = true
            };
            var identityResult = await userManager.CreateAsync(user, password);
            if (!identityResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Failed(identityResult.Errors);
            }

            await transaction.CommitAsync(cancellationToken);
            return RegistrationResult.Success(user);
        });
    }

    public async Task<RegistrationResult> RegisterExternalAsync(string email, UserLoginInfo login, CancellationToken cancellationToken = default)
    {
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await LockRegistrationAsync(cancellationToken);

            var normalizedEmail = email.Trim();
            if (await userManager.FindByEmailAsync(normalizedEmail) is not null)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Failed([new IdentityError { Code = "DuplicateEmail", Description = "同じメールアドレスのアカウントが既にあります。" }]);
            }

            var limit = await db.ApplicationSettings.Where(x => x.Id == 1)
                .Select(x => x.RegistrationLimit).SingleAsync(cancellationToken);
            if (await userManager.Users.CountAsync(x => x.EmailConfirmed, cancellationToken) >= limit)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Full();
            }

            var user = new IdentityUser
            {
                UserName = normalizedEmail,
                Email = normalizedEmail,
                EmailConfirmed = true,
                LockoutEnabled = true
            };
            var createResult = await userManager.CreateAsync(user);
            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Failed(createResult.Errors);
            }

            var loginResult = await userManager.AddLoginAsync(user, login);
            if (!loginResult.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Failed(loginResult.Errors);
            }

            await transaction.CommitAsync(cancellationToken);
            return RegistrationResult.Success(user);
        });
    }

    public async Task<RegistrationResult> ConfirmEmailAsync(IdentityUser user, string token, CancellationToken cancellationToken = default)
    {
        if (user.EmailConfirmed) return RegistrationResult.Success(user);
        var strategy = db.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await LockRegistrationAsync(cancellationToken);
            var limit = await db.ApplicationSettings.Where(x => x.Id == 1).Select(x => x.RegistrationLimit).SingleAsync(cancellationToken);
            if (await userManager.Users.CountAsync(x => x.EmailConfirmed, cancellationToken) >= limit)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Full();
            }
            var result = await userManager.ConfirmEmailAsync(user, token);
            if (!result.Succeeded)
            {
                await transaction.RollbackAsync(cancellationToken);
                return RegistrationResult.Failed(result.Errors);
            }
            await transaction.CommitAsync(cancellationToken);
            return RegistrationResult.Success(user);
        });
    }

    public async Task SetLimitAsync(int limit, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > ApplicationSettings.MaximumRegistrationLimit)
            throw new ArgumentOutOfRangeException(nameof(limit));

        var strategy = db.Database.CreateExecutionStrategy();
        await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            await LockRegistrationAsync(cancellationToken);
            var settings = await db.ApplicationSettings.SingleAsync(x => x.Id == 1, cancellationToken);
            settings.RegistrationLimit = limit;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        });
    }

    Task LockRegistrationAsync(CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({RegistrationLockId});", cancellationToken);
}
