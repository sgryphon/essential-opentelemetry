using OpenTelemetry.Logs;

namespace Essential.OpenTelemetry;

/// <summary>Supports OTLP file exporter registration through <c>ILoggingBuilder.AddOpenTelemetry</c>.</summary>
/// <remarks>Prefer <see cref="LoggerProviderBuilder"/> for exporter registration. This options-based extension may be marked obsolete in a future release.</remarks>
public static class OtlpFileLoggerOptionsExtensions
{
    /// <summary>Adds the OTLP file exporter using the default options.</summary>
    /// <param name="loggerOptions">The logging options.</param>
    /// <param name="configure">Optional callback to override settings for this exporter.</param>
    /// <returns>The supplied logging options.</returns>
    // TODO: [Obsolete("Use LoggerProviderBuilder.AddOtlpFileExporter instead.")]
    public static OpenTelemetryLoggerOptions AddOtlpFileExporter(
        this OpenTelemetryLoggerOptions loggerOptions,
        Action<OtlpFileOptions>? configure = null
    )
    {
        if (loggerOptions == null)
            throw new ArgumentNullException(nameof(loggerOptions));

        return loggerOptions.AddProcessor(sp =>
            OtlpFileLoggingExtensions.CreateProcessor(sp, name: null, configure)
        );
    }
}
