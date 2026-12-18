namespace Calory.Services;

public interface IBusinessClock
{
    DateOnly Today { get; }
}

/// <summary>Asia/Tokyo固定、午前5時を日付境界とするアプリ内時計。</summary>
public sealed class BusinessClock(TimeProvider timeProvider) : IBusinessClock
{
    static readonly TimeZoneInfo AsiaTokyo = TimeZoneInfo.CreateCustomTimeZone(
        "Asia/Tokyo", TimeSpan.FromHours(9), "Asia/Tokyo", "Asia/Tokyo");

    public DateOnly Today => GetBusinessDate(timeProvider.GetUtcNow());

    public static DateOnly GetBusinessDate(DateTimeOffset utcNow)
    {
        var japanTime = TimeZoneInfo.ConvertTime(utcNow, AsiaTokyo);
        return DateOnly.FromDateTime(japanTime.AddHours(-5).DateTime);
    }
}
