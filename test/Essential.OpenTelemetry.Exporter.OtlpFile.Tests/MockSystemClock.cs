using Essential.System;

namespace Essential.OpenTelemetry.Exporter.OtlpFile.Tests;

/// <summary>
/// Controllable clock implementation for deterministic rotation tests.
/// </summary>
internal sealed class MockSystemClock : ISystemClock
{
    public MockSystemClock(DateTimeOffset utcNow, DateTimeOffset? localNow = null)
    {
        this.UtcNow = utcNow;
        this.Now = localNow ?? utcNow;
    }

    public DateTimeOffset UtcNow { get; set; }

    public DateTimeOffset Now { get; set; }
}
