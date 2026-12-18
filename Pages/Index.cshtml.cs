using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using Calory.Data;
using Calory.Models;
using Calory.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Calory.Pages;
[RequestSizeLimit(EstimationImageUpload.MaxRequestBytes)]
[RequestFormLimits(MultipartBodyLengthLimit = EstimationImageUpload.MaxRequestBytes)]
[Authorize]
public class IndexModel(ApplicationDbContext db, ICalorieEstimationService ai, IBmrCalculator bmr, IBusinessClock clock, IAiDailyUsageService aiUsage) : PageModel
{
    [BindProperty, StringLength(100, ErrorMessage = "補足は100文字以内で入力してください。")] public string? InputText { get; set; }
    [BindProperty] public IFormFile? MealImage { get; set; }
    public EstimationResult? Estimate { get; set; }
    public int Intake { get; set; }
    public int Burned { get; set; }
    public decimal TotalProtein { get; set; }
    public decimal TotalFat { get; set; }
    public decimal TotalCarbohydrates { get; set; }
    public decimal? Bmr { get; set; }
    public decimal? DailyLivingCalories { get; set; }
    public int RemainingAiUses { get; set; }
    public List<MealEntry> Meals { get; set; } = [];
    public List<ExerciseEntry> Exercises { get; set; } = [];
    public List<MealEntry> FavoriteMeals { get; set; } = [];
    public List<ExerciseEntry> FavoriteExercises { get; set; } = [];
    public string? DashboardMessage { get; private set; }
    string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    public async Task OnGetAsync() => await LoadTodayAsync();

    [EnableRateLimiting("ai")]
    public async Task<IActionResult> OnPostAnalyzeAsync(CancellationToken ct)
    {
        InputText = InputText?.Trim();
        if (string.IsNullOrWhiteSpace(InputText) && (MealImage is null || MealImage.Length == 0))
            ModelState.AddModelError("", "食事・運動の内容を入力するか、料理の写真を選択してください。");
        else if (!string.IsNullOrWhiteSpace(InputText) && InputText.Length < 2)
            ModelState.AddModelError(nameof(InputText), "補足は2文字以上100文字以内で入力してください。");
        if (!ModelState.IsValid) { await LoadTodayAsync(); return Page(); }

        EstimationImage? image = null;
        if (MealImage is not null && MealImage.Length > 0)
        {
            try
            {
                image = await EstimationImageUpload.ReadAsync(MealImage, ct);
            }
            catch (InvalidOperationException ex)
            {
                ModelState.AddModelError(nameof(MealImage), ex.Message);
                await LoadTodayAsync();
                return Page();
            }
        }

        var profile = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == UserId, ct);
        if (profile is null && InputText?.ContainsAny("歩", "走", "泳", "筋トレ", "スクワット", "運動") == true) ModelState.AddModelError("", "運動の概算精度を上げるため、先にプロフィールを設定してください。");
        if (!ModelState.IsValid) { await LoadTodayAsync(); return Page(); }

        var usage = await aiUsage.TryConsumeAsync(UserId, ct);
        RemainingAiUses = usage.Remaining;
        if (!usage.IsAllowed)
        {
            ModelState.AddModelError("", usage.LimitKind == AiUsageLimitKind.Global
                ? "本日のAI全体利用上限に達しました。午前5時になると再び利用できます。"
                : "本日のAI利用上限に達しました。午前5時になると再び利用できます。");
            await LoadTodayAsync();
            return Page();
        }
        try
        {
            var p = profile is null ? null : new ProfileForEstimation(profile.AgeOn(clock.Today), profile.Sex.ToString(), profile.HeightCm, profile.WeightKg);
            Estimate = await ai.EstimateAsync(InputText ?? "", image, p, ct);
            var resultJson = JsonSerializer.Serialize(Estimate);
            var originalText = string.IsNullOrWhiteSpace(InputText) ? Estimate.CreatePhotoSummary() : InputText;
            var pending = await db.PendingEstimations.SingleOrDefaultAsync(x => x.UserId == UserId, ct);
            if (pending is null)
            {
                db.PendingEstimations.Add(new PendingEstimation { UserId = UserId, OriginalText = originalText, ResultJson = resultJson, UpdatedAtUtc = DateTime.UtcNow });
            }
            else
            {
                pending.OriginalText = originalText;
                pending.ResultJson = resultJson;
                pending.UpdatedAtUtc = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(ct);
        }
        catch (InvalidOperationException ex) { ModelState.AddModelError("", ex.Message); }
        await LoadTodayAsync(); return Page();
    }

    public async Task<IActionResult> OnPostSaveAsync(CancellationToken ct)
    {
        var pending = await db.PendingEstimations.SingleOrDefaultAsync(x => x.UserId == UserId, ct);
        if (pending is null) return RedirectToPage();
        var result = JsonSerializer.Deserialize<EstimationResult>(pending.ResultJson)!;
        result.RemoveAggregateFoodRows();
        var original = pending.OriginalText; var now = DateTime.UtcNow; var date = clock.Today;
        if (result.Foods.Count > 0) db.MealEntries.Add(new MealEntry { UserId = UserId, MealDate = date, MealType = MealType.Other, OriginalText = original, TotalCalories = result.TotalCalories, TotalProtein = result.TotalProtein, TotalFat = result.TotalFat, TotalCarbohydrates = result.TotalCarbohydrates, CreatedAtUtc = now, UpdatedAtUtc = now, Items = result.Foods.Select(x => new MealItem { FoodName = x.Name, Amount = x.Amount, Calories = x.Calories, Protein = x.Protein, Fat = x.Fat, Carbohydrates = x.Carbohydrates }).ToList() });
        foreach (var x in result.Exercises) db.ExerciseEntries.Add(new ExerciseEntry { UserId = UserId, ExerciseDate = date, OriginalText = original, ExerciseName = x.Name, DurationMinutes = x.DurationMinutes, DistanceKm = x.DistanceKm, Sets = x.Sets, Repetitions = x.Repetitions, WeightKg = x.WeightKg, Notes = x.Notes, CaloriesBurned = x.CaloriesBurned, CreatedAtUtc = now, UpdatedAtUtc = now });
        db.PendingEstimations.Remove(pending);
        await db.SaveChangesAsync(ct); TempData["Message"] = "記録しました。"; return RedirectToPage();
    }

    public async Task<IActionResult> OnPostCopyMealAsync(int id, CancellationToken ct)
    {
        var date = clock.Today;
        var source = await db.MealEntries.AsNoTracking().Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId && x.MealDate == date, ct);
        if (source is null) return NotFound();

        db.MealEntries.Add(source.CopyTo(date, DateTime.UtcNow));
        await db.SaveChangesAsync(ct);
        TempData["Message"] = $"「{source.DisplayText}」をコピーしました。";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostFavoriteMealAsync(int id, CancellationToken ct)
    {
        var entry = await db.MealEntries.Include(x => x.Items).SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId, ct);
        if (entry is null) return NotFound();
        entry.IsFavorite = true;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync($"「{entry.DisplayText}」をお気に入りに保存しました。", ct);
    }

    public async Task<IActionResult> OnPostFavoriteExerciseAsync(int id, CancellationToken ct)
    {
        var entry = await db.ExerciseEntries.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId, ct);
        if (entry is null) return NotFound();
        entry.IsFavorite = true;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync($"「{entry.ExerciseName}」をお気に入りに保存しました。", ct);
    }

    public async Task<IActionResult> OnPostUseFavoriteMealAsync(int id, CancellationToken ct)
    {
        var source = await db.MealEntries.AsNoTracking().Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId && x.IsFavorite, ct);
        if (source is null) return NotFound();
        db.MealEntries.Add(source.CopyTo(clock.Today, DateTime.UtcNow));
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync($"お気に入りの「{source.DisplayText}」を今日の食事に追加しました。", ct);
    }

    public async Task<IActionResult> OnPostUseFavoriteExerciseAsync(int id, CancellationToken ct)
    {
        var source = await db.ExerciseEntries.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId && x.IsFavorite, ct);
        if (source is null) return NotFound();
        db.ExerciseEntries.Add(source.CopyTo(clock.Today, DateTime.UtcNow));
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync($"お気に入りの「{source.ExerciseName}」を今日の運動に追加しました。", ct);
    }

    public async Task<IActionResult> OnPostRemoveFavoriteMealAsync(int id, CancellationToken ct)
    {
        var entry = await db.MealEntries.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId && x.IsFavorite, ct);
        if (entry is null) return NotFound();
        entry.IsFavorite = false;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync("食事をお気に入りから解除しました。", ct);
    }

    public async Task<IActionResult> OnPostRemoveFavoriteExerciseAsync(int id, CancellationToken ct)
    {
        var entry = await db.ExerciseEntries.SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId && x.IsFavorite, ct);
        if (entry is null) return NotFound();
        entry.IsFavorite = false;
        entry.UpdatedAtUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync("運動をお気に入りから解除しました。", ct);
    }

    public async Task<IActionResult> OnPostDeleteMealAsync(int id, CancellationToken ct)
    {
        var date = clock.Today;
        var entry = await db.MealEntries.Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId && x.MealDate == date, ct);
        if (entry is null) return NotFound();

        var displayText = entry.DisplayText;
        db.MealEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync($"「{displayText}」を削除しました。", ct);
    }

    public async Task<IActionResult> OnPostDeleteExerciseAsync(int id, CancellationToken ct)
    {
        var date = clock.Today;
        var entry = await db.ExerciseEntries
            .SingleOrDefaultAsync(x => x.Id == id && x.UserId == UserId && x.ExerciseDate == date, ct);
        if (entry is null) return NotFound();

        var displayName = entry.ExerciseName;
        db.ExerciseEntries.Remove(entry);
        await db.SaveChangesAsync(ct);
        return await DashboardResultAsync($"「{displayName}」を削除しました。", ct);
    }

    public static bool IsValidInputText(string? input) =>
        string.IsNullOrWhiteSpace(input) || input.Trim().Length is >= 2 and <= 100;

    async Task<IActionResult> DashboardResultAsync(string message, CancellationToken ct)
    {
        if (!string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
        {
            TempData["Message"] = message;
            return RedirectToPage();
        }

        DashboardMessage = message;
        await LoadTodayAsync(ct);
        return Partial("_TodayDashboard", this);
    }

    async Task LoadTodayAsync(CancellationToken ct = default)
    {
        var date = clock.Today;
        Meals = await db.MealEntries.AsNoTracking().Include(x => x.Items).Where(x => x.UserId == UserId && x.MealDate == date).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
        Exercises = await db.ExerciseEntries.AsNoTracking().Where(x => x.UserId == UserId && x.ExerciseDate == date).OrderBy(x => x.CreatedAtUtc).ToListAsync(ct);
        FavoriteMeals = await db.MealEntries.AsNoTracking().Include(x => x.Items).Where(x => x.UserId == UserId && x.IsFavorite).OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
        FavoriteExercises = await db.ExerciseEntries.AsNoTracking().Where(x => x.UserId == UserId && x.IsFavorite).OrderByDescending(x => x.UpdatedAtUtc).ToListAsync(ct);
        Intake = Meals.Sum(x => x.TotalCalories);
        TotalProtein = Meals.Sum(x => x.TotalProtein);
        TotalFat = Meals.Sum(x => x.TotalFat);
        TotalCarbohydrates = Meals.Sum(x => x.TotalCarbohydrates);
        Burned = Exercises.Sum(x => x.CaloriesBurned);
        var profile = await db.UserProfiles.AsNoTracking().SingleOrDefaultAsync(x => x.UserId == UserId, ct);
        if (profile is not null)
        {
            Bmr = bmr.Calculate(profile, date);
            DailyLivingCalories = bmr.CalculateDailyLivingCalories(profile, date);
        }
        RemainingAiUses = await aiUsage.GetRemainingAsync(UserId, ct);
    }
}
file static class TextExtensions { public static bool ContainsAny(this string s, params string[] values) => values.Any(s.Contains); }
