namespace ProdDoc.Tests.TestSupport;

/// <summary>Zegar do testów: czas ustawiasz ręcznie. Strefa = UTC, więc "czas lokalny" = podany czas.</summary>
public sealed class MutableTimeProvider : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 12, 18, 10, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
}
