using Essential.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Essential.OpenTelemetry;

/// <summary>
/// Extension methods for registering the OTLP file exporter with OpenTelemetry logging.
/// </summary>
public static class OtlpFileLoggingExtensions
{
    /// <summary>
    /// Adds OTLP File exporter with LoggerProviderBuilder.
    /// </summary>
    /// <param name="loggerProviderBuilder"><see cref="LoggerProviderBuilder"/>.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddOtlpFileExporter(
        this LoggerProviderBuilder loggerProviderBuilder
    ) => AddOtlpFileExporter(loggerProviderBuilder, name: null, configure: null);

    /// <summary>
    /// Adds OTLP File exporter with LoggerProviderBuilder.
    /// </summary>
    /// <param name="loggerProviderBuilder"><see cref="LoggerProviderBuilder"/>.</param>
    /// <param name="configure">Callback action for configuring <see cref="OtlpFileOptions"/>.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddOtlpFileExporter(
        this LoggerProviderBuilder loggerProviderBuilder,
        Action<OtlpFileOptions>? configure
    ) => AddOtlpFileExporter(loggerProviderBuilder, name: null, configure);

    /// <summary>
    /// Adds OTLP File exporter with LoggerProviderBuilder.
    /// </summary>
    /// <param name="loggerProviderBuilder"><see cref="LoggerProviderBuilder"/>.</param>
    /// <param name="name">Optional name which is used when retrieving options.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddOtlpFileExporter(
        this LoggerProviderBuilder loggerProviderBuilder,
        string? name
    ) => AddOtlpFileExporter(loggerProviderBuilder, name, configure: null);

    /// <summary>
    /// Adds OTLP File exporter with LoggerProviderBuilder.
    /// </summary>
    /// <param name="loggerProviderBuilder"><see cref="LoggerProviderBuilder"/>.</param>
    /// <param name="name">Optional name which is used when retrieving options.</param>
    /// <param name="configure">Optional callback action for configuring <see cref="OtlpFileOptions"/>.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddOtlpFileExporter(
        this LoggerProviderBuilder loggerProviderBuilder,
        string? name,
        Action<OtlpFileOptions>? configure
    )
    {
        if (loggerProviderBuilder == null)
            throw new ArgumentNullException(nameof(loggerProviderBuilder));

        return loggerProviderBuilder.AddProcessor(sp => CreateProcessor(sp, name, configure));
    }

    /// <summary>Adds the OTLP file exporter using the default options.</summary>
    /// <param name="loggerOptions">The logging options.</param>
    /// <returns>The supplied logging options for chaining.</returns>
    public static OpenTelemetryLoggerOptions AddOtlpFileExporter(
        this OpenTelemetryLoggerOptions loggerOptions
    ) => AddOtlpFileExporter(loggerOptions, name: null, configure: null);

    /// <summary>
    /// Adds OTLP File exporter with OpenTelemetryLoggerOptions.
    /// </summary>
    /// <param name="loggerOptions"><see cref="OpenTelemetryLoggerOptions"/>.</param>
    /// <param name="configure">Optional callback to override the application's default <see cref="OtlpFileOptions"/> for this exporter.</param>
    /// <returns>The supplied instance of <see cref="OpenTelemetryLoggerOptions"/> to chain the calls.</returns>
    public static OpenTelemetryLoggerOptions AddOtlpFileExporter(
        this OpenTelemetryLoggerOptions loggerOptions,
        Action<OtlpFileOptions>? configure
    ) => AddOtlpFileExporter(loggerOptions, name: null, configure);

    /// <summary>Adds the OTLP file exporter using the selected options.</summary>
    /// <param name="loggerOptions">The logging options.</param>
    /// <param name="name">The options name, or null to use the default options.</param>
    /// <returns>The supplied logging options for chaining.</returns>
    public static OpenTelemetryLoggerOptions AddOtlpFileExporter(
        this OpenTelemetryLoggerOptions loggerOptions,
        string? name
    ) => AddOtlpFileExporter(loggerOptions, name, configure: null);

    /// <summary>Adds the OTLP file exporter using the selected options and local overrides.</summary>
    /// <param name="loggerOptions">The logging options.</param>
    /// <param name="name">The options name, or null to use the default options.</param>
    /// <param name="configure">Optional callback to override the selected options for this exporter.</param>
    /// <returns>The supplied logging options for chaining.</returns>
    public static OpenTelemetryLoggerOptions AddOtlpFileExporter(
        this OpenTelemetryLoggerOptions loggerOptions,
        string? name,
        Action<OtlpFileOptions>? configure
    )
    {
        if (loggerOptions == null)
            throw new ArgumentNullException(nameof(loggerOptions));

        return loggerOptions.AddProcessor(sp => CreateProcessor(sp, name, configure));
    }

    private static SimpleLogRecordExportProcessor CreateProcessor(
        IServiceProvider? services,
        string? name,
        Action<OtlpFileOptions>? configure
    )
    {
        var options =
            services
                ?.GetService<IOptionsMonitor<OtlpFileOptions>>()
                ?.Get(name ?? Options.DefaultName)
                .Clone()
            ?? new OtlpFileOptions();
        configure?.Invoke(options);
        return new SimpleLogRecordExportProcessor(new OtlpFileLogRecordExporter(options));
    }
}
