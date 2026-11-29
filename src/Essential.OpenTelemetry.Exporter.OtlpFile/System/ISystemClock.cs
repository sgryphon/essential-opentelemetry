namespace Essential.System;

/// <summary>
/// Abstraction for retrieving the current system time to support deterministic testing.
/// </summary>
internal interface ISystemClock
{
    /// <summary>
    /// Gets the current UTC date and time.
    /// </summary>
    DateTimeOffset UtcNow { get; }

    /// <summary>
    /// Gets the current local date and time.
    /// </summary>
    DateTimeOffset Now { get; }
}
