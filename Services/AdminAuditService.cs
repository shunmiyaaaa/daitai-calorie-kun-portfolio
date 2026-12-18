using Calory.Data;
using Calory.Models;

namespace Calory.Services;
public interface IAdminAuditService { Task WriteAsync(string actorId, string action, string? targetId = null, string? details = null, CancellationToken ct = default); }
public sealed class AdminAuditService(ApplicationDbContext db) : IAdminAuditService
{
    public async Task WriteAsync(string actorId, string action, string? targetId = null, string? details = null, CancellationToken ct = default)
    {
        db.AdminAuditLogs.Add(new AdminAuditLog { ActorUserId = actorId, TargetUserId = targetId, Action = action, Details = details, CreatedAtUtc = DateTime.UtcNow });
        await db.SaveChangesAsync(ct);
    }
}
