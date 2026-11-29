namespace Essential.System;

/// <summary>
/// Default system clock implementation backed by <see cref="DateTimeOffset"/>.
/// </summary>
internal sealed class SystemClock : ISystemClock
{
    /// <summary>
    /// Gets the shared default <see cref="SystemClock"/> instance.
    /// </summary>
    public static SystemClock Instance { get; } = new();

    /// <inheritdoc/>
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;

    /// <inheritdoc/>
    public DateTimeOffset Now => DateTimeOffset.Now;
}
