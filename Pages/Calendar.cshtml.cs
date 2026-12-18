using System.Security.Claims;
using Calory.Data;
using Calory.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace Calory.Pages;
[Authorize]
public class CalendarModel(ApplicationDbContext db, IBusinessClock clock) : PageModel
{
    public DateOnly Month { get; set; }
    public Dictionary<DateOnly, (int Intake, int Burned)> Days { get; set; } = [];
    public async Task<IActionResult> OnGetAsync(int? year, int? month)
    {
        var today = clock.Today;
        if (year is < 1900 or > 2200 || month is < 1 or > 12) return BadRequest();
        Month = new DateOnly(year ?? today.Year, month ?? today.Month, 1);
        var end = Month.AddMonths(1);
        var uid = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var meals = await db.MealEntries.AsNoTracking().Where(x => x.UserId == uid && x.MealDate >= Month && x.MealDate < end).GroupBy(x => x.MealDate).Select(g => new { Date = g.Key, Value = g.Sum(x => x.TotalCalories) }).ToListAsync();
        var exercises = await db.ExerciseEntries.AsNoTracking().Where(x => x.UserId == uid && x.ExerciseDate >= Month && x.ExerciseDate < end).GroupBy(x => x.ExerciseDate).Select(g => new { Date = g.Key, Value = g.Sum(x => x.CaloriesBurned) }).ToListAsync();
        for (var date = Month; date < end; date = date.AddDays(1)) Days[date] = (meals.FirstOrDefault(x => x.Date == date)?.Value ?? 0, exercises.FirstOrDefault(x => x.Date == date)?.Value ?? 0);
        return Page();
    }
}
