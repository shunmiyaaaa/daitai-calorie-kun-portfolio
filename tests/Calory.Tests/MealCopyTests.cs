using Calory.Models;

namespace Calory.Tests;

public class MealCopyTests
{
    [Fact]
    public void CopyTo_CreatesIndependentMealAndItems()
    {
        var source = new MealEntry
        {
            Id = 10,
            UserId = "user-1",
            MealDate = new DateOnly(2026, 9, 29),
            MealType = MealType.Breakfast,
            OriginalText = "ご飯と納豆",
            IsFavorite = true,
            Items =
            [
                new MealItem { Id = 20, MealEntryId = 10, FoodName = "ご飯", Amount = "180g", Calories = 281, Protein = 4.5m, Fat = 0.5m, Carbohydrates = 64m },
                new MealItem { Id = 21, MealEntryId = 10, FoodName = "納豆", Amount = "1パック", Calories = 90, Protein = 7.4m, Fat = 4.5m, Carbohydrates = 5.4m }
            ]
        };
        var copiedAt = new DateTime(2026, 9, 29, 3, 0, 0, DateTimeKind.Utc);

        var copy = source.CopyTo(new DateOnly(2026, 9, 30), copiedAt);

        Assert.Equal(0, copy.Id);
        Assert.Equal("user-1", copy.UserId);
        Assert.Equal(new DateOnly(2026, 9, 30), copy.MealDate);
        Assert.Equal(MealType.Breakfast, copy.MealType);
        Assert.Equal("ご飯と納豆", copy.OriginalText);
        Assert.False(copy.IsFavorite);
        Assert.Equal(371, copy.TotalCalories);
        Assert.Equal(2, copy.Items.Count);
        Assert.All(copy.Items, item => { Assert.Equal(0, item.Id); Assert.Equal(0, item.MealEntryId); });
        Assert.NotSame(source.Items[0], copy.Items[0]);
        Assert.Equal(copiedAt, copy.CreatedAtUtc);
        Assert.Equal(copiedAt, copy.UpdatedAtUtc);
    }

    [Fact]
    public void ExerciseCopyTo_CreatesNormalEntryForTargetDate()
    {
        var source = new ExerciseEntry
        {
            Id = 30,
            UserId = "user-1",
            ExerciseDate = new DateOnly(2026, 10, 1),
            OriginalText = "30分歩いた",
            ExerciseName = "ウォーキング",
            DurationMinutes = 30,
            DistanceKm = 2.5m,
            CaloriesBurned = 120,
            IsFavorite = true
        };
        var copiedAt = new DateTime(2026, 10, 2, 1, 0, 0, DateTimeKind.Utc);

        var copy = source.CopyTo(new DateOnly(2026, 10, 2), copiedAt);

        Assert.Equal(0, copy.Id);
        Assert.Equal("user-1", copy.UserId);
        Assert.Equal(new DateOnly(2026, 10, 2), copy.ExerciseDate);
        Assert.Equal("ウォーキング", copy.ExerciseName);
        Assert.Equal(30, copy.DurationMinutes);
        Assert.Equal(2.5m, copy.DistanceKm);
        Assert.Equal(120, copy.CaloriesBurned);
        Assert.False(copy.IsFavorite);
        Assert.Equal(copiedAt, copy.CreatedAtUtc);
        Assert.Equal(copiedAt, copy.UpdatedAtUtc);
    }

    [Fact]
    public void DisplayText_ExpandsLegacyPhotoPlaceholderFromItems()
    {
        var meal = new MealEntry
        {
            OriginalText = "料理写真からの推定",
            Items =
            [
                new MealItem { Id = 2, FoodName = "納豆", Amount = "1パック" },
                new MealItem { Id = 1, FoodName = "白米", Amount = "180g" }
            ]
        };

        Assert.Equal("白米 180g、納豆 1パック（写真から推定）", meal.DisplayText);
    }
}
