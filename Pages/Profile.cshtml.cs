using System.Security.Claims;
using Calory.Data;
using Calory.Models;
using Calory.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
namespace Calory.Pages;
[Authorize]
public class ProfileModel(ApplicationDbContext db, IBmrCalculator calculator, IBusinessClock clock) : PageModel
{
    [BindProperty] public UserProfile Profile { get; set; } = new() { BirthDate = new DateOnly(1990, 1, 1), HeightCm = 170, WeightKg = 60 };
    public decimal? Bmr { get; set; }
    public decimal? DailyLivingCalories { get; set; }
    string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public async Task OnGetAsync()
    {
        Profile = await db.UserProfiles.SingleOrDefaultAsync(x => x.UserId == UserId) ?? Profile;
        if (Profile.Id > 0)
        {
            Bmr = calculator.Calculate(Profile, clock.Today);
            DailyLivingCalories = calculator.CalculateDailyLivingCalories(Profile, clock.Today);
        }
    }
    public async Task<IActionResult> OnPostAsync()
    {
        ModelState.Remove("Profile.UserId");
        if (!Enum.IsDefined(Profile.Sex)) ModelState.AddModelError("Profile.Sex", "性別の値が不正です。");
        if (Profile.ActivityLevel is null || !Enum.IsDefined(Profile.ActivityLevel.Value))
            ModelState.AddModelError("Profile.ActivityLevel", "生活レベルを選択してください。");
        if (Profile.BirthDate < clock.Today.AddYears(-120) || Profile.BirthDate > clock.Today)
            ModelState.AddModelError("Profile.BirthDate", "生年月日は過去120年以内で入力してください。");
        if (!ModelState.IsValid) return Page();
        var existing = await db.UserProfiles.SingleOrDefaultAsync(x => x.UserId == UserId); var now = DateTime.UtcNow;
        if (existing is null) { Profile.Id = 0; Profile.UserId = UserId; Profile.CreatedAtUtc = now; Profile.UpdatedAtUtc = now; db.Add(Profile); }
        else { existing.BirthDate = Profile.BirthDate; existing.Sex = Profile.Sex; existing.HeightCm = Profile.HeightCm; existing.WeightKg = Profile.WeightKg; existing.ActivityLevel = Profile.ActivityLevel; existing.UpdatedAtUtc = now; }
        await db.SaveChangesAsync(); TempData["Message"] = "プロフィールを保存しました。"; return RedirectToPage();
    }
}
