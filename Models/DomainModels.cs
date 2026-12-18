using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace Calory.Models;
public enum Sex { Male, Female, Other }
public enum MealType { Breakfast, Lunch, Dinner, Snack, Other }
public enum PhysicalActivityLevel { LevelI = 1, LevelII = 2, LevelIII = 3 }
public sealed class ApplicationSettings
{
    public const int DefaultRegistrationLimit = 20;
    public const int MaximumRegistrationLimit = 10000;
    public const int DefaultDailyAiUserLimit = 20;
    public const int MaximumDailyAiUserLimit = 20;
    public const int DefaultDailyAiGlobalLimit = 200;
    public const int MaximumDailyAiGlobalLimit = 10000;
    public int Id { get; set; }
    [Range(1, MaximumRegistrationLimit)] public int RegistrationLimit { get; set; } = DefaultRegistrationLimit;
    [Range(1, MaximumDailyAiUserLimit)] public int DailyAiUserLimit { get; set; } = DefaultDailyAiUserLimit;
    [Range(1, MaximumDailyAiGlobalLimit)] public int DailyAiGlobalLimit { get; set; } = DefaultDailyAiGlobalLimit;
}
public sealed class AiDailyUsage
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; } = "";
    public DateOnly BusinessDate { get; set; }
    [Range(0, ApplicationSettings.MaximumDailyAiUserLimit)] public int RequestCount { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
public sealed class AiGlobalDailyUsage
{
    public int Id { get; set; }
    public DateOnly BusinessDate { get; set; }
    [Range(0, ApplicationSettings.MaximumDailyAiGlobalLimit)] public int RequestCount { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}
public sealed class PendingEstimation
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; } = "";
    [Required, StringLength(100)] public string OriginalText { get; set; } = "";
    [Required] public string ResultJson { get; set; } = "";
    public DateTime UpdatedAtUtc { get; set; }
}
public sealed class AdminAuditLog
{
    public long Id { get; set; }
    [Required, StringLength(450)] public string ActorUserId { get; set; } = "";
    [StringLength(450)] public string? TargetUserId { get; set; }
    [Required, StringLength(100)] public string Action { get; set; } = "";
    [StringLength(500)] public string? Details { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}
public sealed class UserProfile
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; } = "";
    [DataType(DataType.Date)] public DateOnly BirthDate { get; set; }
    public Sex Sex { get; set; }
    [Range(80, 250)] public decimal HeightCm { get; set; }
    [Range(20, 400)] public decimal WeightKg { get; set; }
    public PhysicalActivityLevel? ActivityLevel { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public int AgeOn(DateOnly date) { var age = date.Year - BirthDate.Year; return BirthDate.AddYears(age) > date ? age - 1 : age; }
}
public sealed class MealEntry
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; } = "";
    public DateOnly MealDate { get; set; }
    public MealType MealType { get; set; }
    [Required, StringLength(2000)] public string OriginalText { get; set; } = "";
    [Range(0, 20000)] public int TotalCalories { get; set; }
    [Range(0, 2000)] public decimal TotalProtein { get; set; }
    [Range(0, 2000)] public decimal TotalFat { get; set; }
    [Range(0, 5000)] public decimal TotalCarbohydrates { get; set; }
    public bool IsFavorite { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public List<MealItem> Items { get; set; } = [];
    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public string DisplayText => OriginalText == "料理写真からの推定" && Items.Count > 0
        ? CreateLegacyPhotoDisplayText()
        : OriginalText;

    public void RecalculateTotals()
    {
        TotalCalories = Items.Sum(x => x.Calories);
        TotalProtein = Items.Sum(x => x.Protein);
        TotalFat = Items.Sum(x => x.Fat);
        TotalCarbohydrates = Items.Sum(x => x.Carbohydrates);
    }

    public MealEntry CopyTo(DateOnly date, DateTime createdAtUtc)
    {
        var copy = new MealEntry
        {
            UserId = UserId,
            MealDate = date,
            MealType = MealType,
            OriginalText = DisplayText,
            IsFavorite = false,
            CreatedAtUtc = createdAtUtc,
            UpdatedAtUtc = createdAtUtc,
            Items = Items.Select(x => new MealItem
            {
                FoodName = x.FoodName,
                Amount = x.Amount,
                Calories = x.Calories,
                Protein = x.Protein,
                Fat = x.Fat,
                Carbohydrates = x.Carbohydrates
            }).ToList()
        };
        copy.RecalculateTotals();
        return copy;
    }

    string CreateLegacyPhotoDisplayText()
    {
        var foods = string.Join("、", Items.OrderBy(x => x.Id).Select(x => string.IsNullOrWhiteSpace(x.Amount) ? x.FoodName : $"{x.FoodName} {x.Amount}"));
        var summary = $"{foods}（写真から推定）";
        var text = new StringInfo(summary);
        return text.LengthInTextElements <= 100 ? summary : text.SubstringByTextElements(0, 99) + "…";
    }
}
public sealed class MealItem
{
    public int Id { get; set; }
    public int MealEntryId { get; set; }
    [Required, StringLength(200)] public string FoodName { get; set; } = "";
    [Required, StringLength(100)] public string Amount { get; set; } = "";
    [Range(0, 10000)] public int Calories { get; set; }
    [Range(0, 1000)] public decimal Protein { get; set; }
    [Range(0, 1000)] public decimal Fat { get; set; }
    [Range(0, 2000)] public decimal Carbohydrates { get; set; }
}
public sealed class ExerciseEntry
{
    public int Id { get; set; }
    [Required] public string UserId { get; set; } = "";
    public DateOnly ExerciseDate { get; set; }
    [Required, StringLength(2000)] public string OriginalText { get; set; } = "";
    [Required, StringLength(200)] public string ExerciseName { get; set; } = "";
    [Range(0, 1440)] public int? DurationMinutes { get; set; }
    [Range(0, 1000)] public decimal? DistanceKm { get; set; }
    [Range(0, 1000)] public int? Sets { get; set; }
    [Range(0, 100000)] public int? Repetitions { get; set; }
    [Range(0, 1000)] public decimal? WeightKg { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    [Range(0, 10000)] public int CaloriesBurned { get; set; }
    public bool IsFavorite { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public ExerciseEntry CopyTo(DateOnly date, DateTime createdAtUtc) => new()
    {
        UserId = UserId,
        ExerciseDate = date,
        OriginalText = OriginalText,
        ExerciseName = ExerciseName,
        DurationMinutes = DurationMinutes,
        DistanceKm = DistanceKm,
        Sets = Sets,
        Repetitions = Repetitions,
        WeightKg = WeightKg,
        Notes = Notes,
        CaloriesBurned = CaloriesBurned,
        IsFavorite = false,
        CreatedAtUtc = createdAtUtc,
        UpdatedAtUtc = createdAtUtc
    };
}
