using System.Security.Claims;
using Calory.Data;
using Calory.Models;
using Calory.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Calory.Pages;
[Authorize]
public class DayModel(ApplicationDbContext db, IBmrCalculator calculator, IBusinessClock clock) : PageModel
{
    public DateOnly Date { get; set; }
    public List<MealEntry> Meals { get; set; } = [];
    public List<ExerciseEntry> Exercises { get; set; } = [];
    public decimal? Bmr { get; set; }
    public decimal? DailyLivingCalories { get; set; }
    string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task<IActionResult> OnGetAsync(DateOnly? date)
    {
        Date = date ?? clock.Today;
        if (Date < new DateOnly(1900, 1, 1) || Date > new DateOnly(2200, 12, 31)) return BadRequest();
        Meals = await db.MealEntries.AsNoTracking().Include(x => x.Items).Where(x => x.UserId == UserId && x.MealDate == Date).ToListAsync();
        Exercises = await db.ExerciseEntries.AsNoTracking().Where(x => x.UserId == UserId && x.ExerciseDate == Date).ToListAsync();
        var profile = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == UserId);
        if (profile is not null)
        {
            Bmr = calculator.Calculate(profile, Date);
            DailyLivingCalories = calculator.CalculateDailyLivingCalories(profile, Date);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostFavoriteMealAsync(int id, CancellationToken ct)
    {
        var entry = await db.MealEntries.Include(x => x.Items).SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId, ct);
        if (entry is null) return NotFound();
        entry.IsFavorite = true;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        TempData["Message"] = $"「{entry.DisplayText}」をお気に入りに保存しました。";
        return RedirectToPage(new { date = entry.MealDate.ToString("yyyy-MM-dd") });
    }

    public async Task<IActionResult> OnPostFavoriteExerciseAsync(int id, CancellationToken ct)
    {
        var entry = await db.ExerciseEntries.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId, ct);
        if (entry is null) return NotFound();
        entry.IsFavorite = true;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        TempData["Message"] = $"「{entry.ExerciseName}」をお気に入りに保存しました。";
        return RedirectToPage(new { date = entry.ExerciseDate.ToString("yyyy-MM-dd") });
    }
}
