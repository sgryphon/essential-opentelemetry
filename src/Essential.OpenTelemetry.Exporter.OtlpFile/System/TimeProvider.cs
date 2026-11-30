#if !NET8_0_OR_GREATER
namespace System;

/// <summary>
/// Minimal backport of <c>System.TimeProvider</c> for frameworks prior to .NET 8.
/// </summary>
internal abstract class TimeProvider
{
    /// <summary>
    /// Gets a <see cref="TimeProvider"/> that provides a clock based on <see cref="DateTimeOffset.UtcNow"/>
    /// and <see cref="TimeZoneInfo.Local"/>.
    /// </summary>
    public static TimeProvider System { get; } = new SystemTimeProvider();

    /// <summary>
    /// Gets a <see cref="TimeZoneInfo"/> object that represents the local time zone according to this <see cref="TimeProvider"/>'s notion of time.
    /// </summary>
    public virtual TimeZoneInfo LocalTimeZone => TimeZoneInfo.Local;

    /// <summary>
    /// Gets a <see cref="DateTimeOffset"/> value whose date and time are set to the current Coordinated Universal Time (UTC) date and time.
    /// </summary>
    public virtual DateTimeOffset GetUtcNow() => DateTimeOffset.UtcNow;

    /// <summary>
    /// Gets a <see cref="DateTimeOffset"/> value that is set to the current date and time according to this <see cref="TimeProvider"/>'s notion of time based on <see cref="GetUtcNow"/>,
    /// with the offset set to the <see cref="LocalTimeZone"/>'s offset from Coordinated Universal Time (UTC).
    /// </summary>
    public DateTimeOffset GetLocalNow()
    {
        var utcNow = GetUtcNow();
        var zone = this.LocalTimeZone;
        var offset = zone.GetUtcOffset(utcNow);
        return utcNow.ToOffset(offset);
    }

    private sealed class SystemTimeProvider : TimeProvider { }
}
#endif
