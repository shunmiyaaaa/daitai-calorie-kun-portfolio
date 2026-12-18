using System.Text.Json;
using Calory.Services;
namespace Calory.Tests;
public class OpenAiSchemaTests
{
    [Fact]
    public void ResponseSchema_IsCompleteValidJson()
    {
        var schema = CalorieEstimationService.CreateResponseSchema();
        using var parsed = JsonDocument.Parse(schema.GetRawText());
        var root = parsed.RootElement;
        Assert.Equal("object", root.GetProperty("type").GetString());
        Assert.False(root.GetProperty("additionalProperties").GetBoolean());
        Assert.Equal(3, root.GetProperty("required").GetArrayLength());
        var foods = root.GetProperty("properties").GetProperty("foods");
        var exercises = root.GetProperty("properties").GetProperty("exercises");
        Assert.Equal(20, foods.GetProperty("maxItems").GetInt32());
        Assert.Equal(20, exercises.GetProperty("maxItems").GetInt32());
        Assert.Equal(200, foods.GetProperty("items").GetProperty("properties").GetProperty("name").GetProperty("maxLength").GetInt32());
        Assert.Equal(10000, foods.GetProperty("items").GetProperty("properties").GetProperty("calories").GetProperty("maximum").GetDecimal());
    }

    [Fact]
    public void PhotoSummary_ContainsDetectedFoodsAndAmounts()
    {
        var result = new EstimationResult
        {
            Foods =
            [
                new FoodEstimate { Name = "白米", Amount = "180g" },
                new FoodEstimate { Name = "納豆", Amount = "1パック" }
            ]
        };

        Assert.Equal("白米 180g、納豆 1パック（写真から推定）", result.CreatePhotoSummary());
    }

    [Fact]
    public void RemoveAggregateFoodRows_RemovesTotalWithoutRemovingDetails()
    {
        var result = new EstimationResult
        {
            Foods =
            [
                new FoodEstimate { Name = "白米", Amount = "180g", Calories = 280, Protein = 4.5m, Fat = 0.5m, Carbohydrates = 64m },
                new FoodEstimate { Name = "納豆", Amount = "1パック", Calories = 90, Protein = 7.4m, Fat = 4.5m, Carbohydrates = 5.4m },
                new FoodEstimate { Name = "合計", Amount = "全体", Calories = 370, Protein = 11.9m, Fat = 5m, Carbohydrates = 69.4m }
            ]
        };

        Assert.Equal(1, result.RemoveAggregateFoodRows());
        Assert.Equal(2, result.Foods.Count);
        Assert.Equal(370, result.TotalCalories);
        Assert.Equal(11.9m, result.TotalProtein);
        Assert.DoesNotContain(result.Foods, x => x.Name == "合計");
    }

    [Fact]
    public void RemoveAggregateFoodRows_KeepsSingleAggregateOnlyResponse()
    {
        var result = new EstimationResult
        {
            Foods = [new FoodEstimate { Name = "料理全体", Amount = "1食", Calories = 500 }]
        };

        Assert.Equal(0, result.RemoveAggregateFoodRows());
        Assert.Single(result.Foods);
    }

    [Fact]
    public void RemoveAggregateFoodRows_KeepsSubtotalThatDoesNotDuplicateDetails()
    {
        var result = new EstimationResult
        {
            Foods =
            [
                new FoodEstimate { Name = "朝食小計", Amount = "1食", Calories = 500 },
                new FoodEstimate { Name = "りんご", Amount = "1個", Calories = 100 }
            ]
        };

        Assert.Equal(0, result.RemoveAggregateFoodRows());
        Assert.Equal(600, result.TotalCalories);
    }
}
