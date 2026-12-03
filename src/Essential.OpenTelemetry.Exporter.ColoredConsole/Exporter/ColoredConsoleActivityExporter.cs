using System.Diagnostics;
using System.Globalization;
using Essential.System;
using OpenTelemetry;

namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Simple console exporter for OpenTelemetry traces (activity spans).
/// </summary>
/// <remarks>
/// Default format is:
/// "[EndTimestamp] 'SPAN' ['ERROR'] [SpanName] [TraceId][-SpanId]] [DurationMilliseconds]".
/// </remarks>
internal sealed class ColoredConsoleActivityExporter : ColoredConsoleExporter<Activity>
{
    private const ConsoleColor SpanForeground = ConsoleColor.DarkCyan;
    private const ConsoleColor SpanBackground = ConsoleColor.Black;
    private const string SpanText = "SPAN";

    private const ConsoleColor ErrorForeground = ConsoleColor.Black;
    private const ConsoleColor ErrorBackground = ConsoleColor.DarkRed;
    private const string ErrorText = "ERROR";

    private const ConsoleColor CorrelationIdForeground = ConsoleColor.DarkGray;

    public ColoredConsoleActivityExporter(ColoredConsoleOptions options)
        : base(options) { }

    /// <inheritdoc/>
    public override ExportResult Export(in Batch<Activity> batch)
    {
        var console = this.Options.Console;

        foreach (var activity in batch)
        {
            // Build the timestamp (if configured)
            var spanEnd = activity.StartTimeUtc + activity.Duration;
            var timestamp = string.Empty;
            if (!string.IsNullOrEmpty(this.Options.TimestampFormat))
            {
                var timestampToFormat = this.Options.UseUtcTimestamp
                    ? spanEnd.ToUniversalTime()
                    : spanEnd.ToLocalTime();

                timestamp = timestampToFormat.ToString(
                    this.Options.TimestampFormat!,
                    CultureInfo.InvariantCulture
                );
            }

            var isError = activity.Status == ActivityStatusCode.Error;

            var activityName = $" [{activity.DisplayName}]";

            string? correlationIds = null;
            if (activity.TraceId != default)
            {
                correlationIds = $" {activity.TraceId.ToHexString()}";

                if (activity.SpanId != default)
                {
                    correlationIds += $"-{activity.SpanId.ToHexString()}";
                }
            }

            var duration = $" {activity.Duration.TotalMilliseconds:N0}ms";

            lock (console.SyncRoot)
            {
                // Output the line, starting with timestamp (if specified)
                console.Write(timestamp);

                console.WriteColor(SpanText, SpanForeground, SpanBackground);

                if (isError)
                {
                    console.Write(" ");
                    console.WriteColor(ErrorText, ErrorForeground, ErrorBackground);
                }

                console.Write(activityName);

                if (correlationIds != null)
                {
                    console.WriteColor(correlationIds, CorrelationIdForeground);
                }

                console.WriteLine(duration);
            }
        }

        return ExportResult.Success;
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
    }
}
