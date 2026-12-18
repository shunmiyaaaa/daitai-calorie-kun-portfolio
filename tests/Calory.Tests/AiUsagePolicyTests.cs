using System.ComponentModel.DataAnnotations;
using Calory.Pages;
using Calory.Services;

namespace Calory.Tests;

public class AiUsagePolicyTests
{
    [Fact]
    public void DefaultDailyUserLimit_IsTwenty()
    {
        Assert.Equal(20, Calory.Models.ApplicationSettings.DefaultDailyAiUserLimit);
        Assert.Equal(20, Calory.Models.ApplicationSettings.MaximumDailyAiUserLimit);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(20, true)]
    [InlineData(0, false)]
    [InlineData(21, false)]
    public void DailyUserLimit_AllowsOneToTwenty(int limit, bool expected)
    {
        var settings = new Calory.Models.ApplicationSettings { DailyAiUserLimit = limit };
        var results = new List<ValidationResult>();

        var actual = Validator.TryValidateProperty(
            settings.DailyAiUserLimit,
            new ValidationContext(settings) { MemberName = nameof(settings.DailyAiUserLimit) },
            results);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("ご飯", true)]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901234567890", true)]
    [InlineData("a", false)]
    [InlineData("1234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901234567890", true)]
    [InlineData("12345678901234567890123456789012345678901234567890123456789012345678901234567890123456789012345678901", false)]
    public void InputText_AllowsTwoToOneHundredCharacters(string input, bool expected)
    {
        var actual = IndexModel.IsValidInputText(input);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void InputText_AllowsEmptyValueWhenPhotoIsUsed(string? input)
    {
        Assert.True(IndexModel.IsValidInputText(input));
    }
}
