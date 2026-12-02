using Essential.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Essential.OpenTelemetry;

public static class ColoredConsoleLoggingExtensions
{
    /// <summary>
    /// Adds Console exporter with LoggerProviderBuilder.
    /// </summary>
    /// <param name="loggerProviderBuilder"><see cref="LoggerProviderBuilder"/>.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddColoredConsoleExporter(
        this LoggerProviderBuilder loggerProviderBuilder
    ) => AddColoredConsoleExporter(loggerProviderBuilder, name: null, configure: null);

    /// <summary>
    /// Adds Console exporter with LoggerProviderBuilder.
    /// </summary>
    /// <param name="loggerProviderBuilder"><see cref="LoggerProviderBuilder"/>.</param>
    /// <param name="configure">Callback action for configuring <see cref="ColoredConsoleOptions"/>.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddColoredConsoleExporter(
        this LoggerProviderBuilder loggerProviderBuilder,
        Action<ColoredConsoleOptions> configure
    ) => AddColoredConsoleExporter(loggerProviderBuilder, name: null, configure);

    /// <summary>Adds the colored console exporter using the selected options.</summary>
    /// <param name="loggerProviderBuilder">The logger provider builder.</param>
    /// <param name="name">The options name, or null for default options.</param>
    /// <returns>The supplied logger provider builder.</returns>
    public static LoggerProviderBuilder AddColoredConsoleExporter(
        this LoggerProviderBuilder loggerProviderBuilder,
        string? name
    ) => AddColoredConsoleExporter(loggerProviderBuilder, name, configure: null);

    /// <summary>
    /// Adds Console exporter with LoggerProviderBuilder.
    /// </summary>
    /// <param name="loggerProviderBuilder"><see cref="LoggerProviderBuilder"/>.</param>
    /// <param name="name">Optional name which is used when retrieving options.</param>
    /// <param name="configure">Optional callback action for configuring <see cref="ColoredConsoleOptions"/>.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddColoredConsoleExporter(
        this LoggerProviderBuilder loggerProviderBuilder,
        string? name,
        Action<ColoredConsoleOptions>? configure
    )
    {
        if (loggerProviderBuilder == null)
            throw new ArgumentNullException(nameof(loggerProviderBuilder));

        return loggerProviderBuilder.AddProcessor(sp => CreateProcessor(sp, name, configure));
    }

    /// <summary>Adds the colored console exporter using the default options.</summary>
    /// <param name="loggerOptions">The logging options.</param>
    /// <returns>The supplied logging options.</returns>
    public static OpenTelemetryLoggerOptions AddColoredConsoleExporter(
        this OpenTelemetryLoggerOptions loggerOptions
    ) => AddColoredConsoleExporter(loggerOptions, name: null, configure: null);

    /// <summary>
    /// Adds Console exporter with OpenTelemetryLoggerOptions.
    /// </summary>
    /// <param name="loggerOptions"><see cref="OpenTelemetryLoggerOptions"/>.</param>
    /// <param name="configure">Callback action for configuring <see cref="ColoredConsoleOptions"/>.</param>
    /// <returns>The supplied instance of <see cref="OpenTelemetryLoggerOptions"/> to chain the calls.</returns>
    public static OpenTelemetryLoggerOptions AddColoredConsoleExporter(
        this OpenTelemetryLoggerOptions loggerOptions,
        Action<ColoredConsoleOptions>? configure
    ) => AddColoredConsoleExporter(loggerOptions, name: null, configure);

    /// <summary>Adds the colored console exporter using the selected options.</summary>
    /// <param name="loggerOptions">The logging options.</param>
    /// <param name="name">The options name, or null for default options.</param>
    /// <returns>The supplied logging options.</returns>
    public static OpenTelemetryLoggerOptions AddColoredConsoleExporter(
        this OpenTelemetryLoggerOptions loggerOptions,
        string? name
    ) => AddColoredConsoleExporter(loggerOptions, name, configure: null);

    /// <summary>Adds the colored console exporter using the selected options and local overrides.</summary>
    /// <param name="loggerOptions">The logging options.</param>
    /// <param name="name">The options name, or null for default options.</param>
    /// <param name="configure">Optional callback to override settings for this exporter only.</param>
    /// <returns>The supplied logging options.</returns>
    public static OpenTelemetryLoggerOptions AddColoredConsoleExporter(
        this OpenTelemetryLoggerOptions loggerOptions,
        string? name,
        Action<ColoredConsoleOptions>? configure
    )
    {
        if (loggerOptions == null)
            throw new ArgumentNullException(nameof(loggerOptions));

        return loggerOptions.AddProcessor(sp => CreateProcessor(sp, name, configure));
    }

    private static SimpleLogRecordExportProcessor CreateProcessor(
        IServiceProvider? services,
        string? name,
        Action<ColoredConsoleOptions>? configure
    )
    {
        var options =
            services
                ?.GetService<IOptionsMonitor<ColoredConsoleOptions>>()
                ?.Get(name ?? Options.DefaultName)
                .Clone()
            ?? new ColoredConsoleOptions();
        configure?.Invoke(options);
        return new SimpleLogRecordExportProcessor(new ColoredConsoleLogRecordExporter(options));
    }
}
