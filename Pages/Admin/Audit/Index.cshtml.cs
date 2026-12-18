using Calory.Data;
using Calory.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Calory.Pages.Admin.Audit;
[Authorize(Policy = "MasterOnly")]
public class IndexModel(ApplicationDbContext db) : PageModel
{
    public List<AdminAuditLog> Logs { get; private set; } = [];
    public async Task OnGetAsync(CancellationToken ct) => Logs = await db.AdminAuditLogs.AsNoTracking().OrderByDescending(x => x.CreatedAtUtc).Take(200).ToListAsync(ct);
}
