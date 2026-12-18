using Calory.Services;
namespace Calory.Tests;
public class BusinessClockTests
{
    [Theory]
    [InlineData("2026-09-23T19:59:59Z", "2026-09-23")]
    [InlineData("2026-09-23T20:00:00Z", "2026-09-24")]
    [InlineData("2026-09-24T19:59:59Z", "2026-09-24")]
    [InlineData("2026-09-24T20:00:00Z", "2026-09-25")]
    public void BusinessDateChangesAtFiveAmJapanTime(string utcText, string expected)
    {
        var utc = DateTimeOffset.Parse(utcText);
        Assert.Equal(DateOnly.Parse(expected), BusinessClock.GetBusinessDate(utc));
    }
}
