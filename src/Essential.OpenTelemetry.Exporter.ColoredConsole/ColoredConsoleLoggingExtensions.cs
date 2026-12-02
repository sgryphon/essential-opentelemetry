using Essential.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Logs;

namespace Essential.OpenTelemetry;

/// <summary>Registers the colored console exporter with a logging provider builder.</summary>
public static class ColoredConsoleLoggingExtensions
{
    /// <summary>Adds the colored console exporter using default options.</summary>
    /// <param name="loggerProviderBuilder">The logger provider builder.</param>
    /// <returns>The supplied builder.</returns>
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
        Action<ColoredConsoleOptions>? configure
    ) => AddColoredConsoleExporter(loggerProviderBuilder, name: null, configure);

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
        Action<ColoredConsoleOptions>? configure = null
    )
    {
        if (loggerProviderBuilder == null)
            throw new ArgumentNullException(nameof(loggerProviderBuilder));

        return loggerProviderBuilder.AddProcessor(sp => CreateProcessor(sp, name, configure));
    }

    internal static SimpleLogRecordExportProcessor CreateProcessor(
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
