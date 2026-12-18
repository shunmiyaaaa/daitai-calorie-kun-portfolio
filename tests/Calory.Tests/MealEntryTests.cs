using Calory.Models;
namespace Calory.Tests;
public class MealEntryTests
{
    [Fact]
    public void RecalculateTotals_UsesCurrentFoodItems()
    {
        var meal = new MealEntry
        {
            TotalCalories = 9999,
            Items =
            [
                new MealItem { Calories = 280, Protein = 4.5m, Fat = 0.5m, Carbohydrates = 66m },
                new MealItem { Calories = 90, Protein = 7.4m, Fat = 4.5m, Carbohydrates = 5.4m }
            ]
        };
        meal.RecalculateTotals();
        Assert.Equal(370, meal.TotalCalories);
        Assert.Equal(11.9m, meal.TotalProtein);
        Assert.Equal(5m, meal.TotalFat);
        Assert.Equal(71.4m, meal.TotalCarbohydrates);
    }

    [Fact]
    public void RecalculateTotals_ReflectsRemovedFoodItem()
    {
        var meal = new MealEntry { Items = [new MealItem { Calories = 280, Protein = 4.5m }, new MealItem { Calories = 90 }] };
        meal.Items.RemoveAt(1);
        meal.RecalculateTotals();
        Assert.Equal(280, meal.TotalCalories);
        Assert.Equal(4.5m, meal.TotalProtein);
    }
}
