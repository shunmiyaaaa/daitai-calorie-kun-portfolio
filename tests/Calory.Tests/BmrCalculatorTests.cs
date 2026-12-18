using Calory.Models;
using Calory.Services;
namespace Calory.Tests;
public class BmrCalculatorTests
{
    [Fact]
    public void CalculatesMaleMifflinStJeor()
    {
        var p = new UserProfile { BirthDate = new DateOnly(1990, 9, 24), Sex = Sex.Male, HeightCm = 173, WeightKg = 82 };
        Assert.Equal(1726m, new BmrCalculator().Calculate(p, new DateOnly(2026, 9, 24)));
    }
    [Fact]
    public void BirthdayControlsAge()
    {
        var p = new UserProfile { BirthDate = new DateOnly(2000, 12, 1), Sex = Sex.Female, HeightCm = 160, WeightKg = 50 };
        Assert.Equal(24, p.AgeOn(new DateOnly(2025, 11, 30)));
        Assert.Equal(25, p.AgeOn(new DateOnly(2025, 12, 1)));
    }

    [Theory]
    [InlineData(PhysicalActivityLevel.LevelI, 2589)]
    [InlineData(PhysicalActivityLevel.LevelII, 3021)]
    [InlineData(PhysicalActivityLevel.LevelIII, 3452)]
    public void CalculatesDailyLivingCaloriesFromActivityLevel(PhysicalActivityLevel level, int expected)
    {
        var p = new UserProfile
        {
            BirthDate = new DateOnly(1990, 9, 24),
            Sex = Sex.Male,
            HeightCm = 173,
            WeightKg = 82,
            ActivityLevel = level
        };

        Assert.Equal(expected, new BmrCalculator().CalculateDailyLivingCalories(p, new DateOnly(2026, 9, 24)));
    }

    [Fact]
    public void DailyLivingCaloriesAreUnknownUntilActivityLevelIsSelected()
    {
        var p = new UserProfile { BirthDate = new DateOnly(1990, 9, 24), Sex = Sex.Male, HeightCm = 173, WeightKg = 82 };
        Assert.Null(new BmrCalculator().CalculateDailyLivingCalories(p, new DateOnly(2026, 9, 24)));
    }
}
