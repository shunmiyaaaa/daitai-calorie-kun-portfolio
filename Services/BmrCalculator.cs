using Calory.Models;
namespace Calory.Services;
public interface IBmrCalculator
{
    decimal Calculate(UserProfile profile, DateOnly onDate);
    decimal? CalculateDailyLivingCalories(UserProfile profile, DateOnly onDate);
}
public sealed class BmrCalculator : IBmrCalculator
{
    public decimal Calculate(UserProfile p, DateOnly date)
    {
        var value = 10m * p.WeightKg + 6.25m * p.HeightCm - 5m * p.AgeOn(date);
        return Math.Round(value + (p.Sex == Sex.Male ? 5m : p.Sex == Sex.Female ? -161m : -78m));
    }

    public decimal? CalculateDailyLivingCalories(UserProfile p, DateOnly date)
    {
        if (p.ActivityLevel is null) return null;

        var factor = p.ActivityLevel.Value switch
        {
            PhysicalActivityLevel.LevelI => 1.50m,
            PhysicalActivityLevel.LevelII => 1.75m,
            PhysicalActivityLevel.LevelIII => 2.00m,
            _ => throw new ArgumentOutOfRangeException(nameof(p.ActivityLevel))
        };
        return Math.Round(Calculate(p, date) * factor, MidpointRounding.AwayFromZero);
    }
}
