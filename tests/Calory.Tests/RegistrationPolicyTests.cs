using Calory.Models;
using Calory.Services;

namespace Calory.Tests;

public class RegistrationPolicyTests
{
    [Fact]
    public void DefaultRegistrationLimit_IsTwenty()
    {
        Assert.Equal(20, ApplicationSettings.DefaultRegistrationLimit);
    }

    [Fact]
    public void DefaultGlobalAiLimit_IsTwoHundred()
    {
        Assert.Equal(200, ApplicationSettings.DefaultDailyAiGlobalLimit);
    }

    [Theory]
    [InlineData(20, 3, 17, true)]
    [InlineData(20, 20, 0, false)]
    [InlineData(20, 25, 0, false)]
    public void Availability_CalculatesRemainingSlots(int limit, int current, int remaining, bool canRegister)
    {
        var availability = new RegistrationAvailability(limit, current);

        Assert.Equal(remaining, availability.Remaining);
        Assert.Equal(canRegister, availability.CanRegister);
    }
}
