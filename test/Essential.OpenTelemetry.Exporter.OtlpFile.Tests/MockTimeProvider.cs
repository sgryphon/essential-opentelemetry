namespace Essential.OpenTelemetry.Exporter.OtlpFile.Tests;

/// <summary>
/// Controllable <see cref="TimeProvider"/> implementation for deterministic rotation tests.
/// </summary>
internal sealed class MockTimeProvider : TimeProvider
{
    private readonly TimeZoneInfo localTimeZone;

    public MockTimeProvider(DateTimeOffset utcNow, TimeZoneInfo? localTimeZone = null)
    {
        this.UtcNow = utcNow;
        this.localTimeZone = localTimeZone ?? TimeZoneInfo.Utc;
    }

    public DateTimeOffset UtcNow { get; set; }

    public override TimeZoneInfo LocalTimeZone => this.localTimeZone;

    public override DateTimeOffset GetUtcNow() => this.UtcNow;
}
