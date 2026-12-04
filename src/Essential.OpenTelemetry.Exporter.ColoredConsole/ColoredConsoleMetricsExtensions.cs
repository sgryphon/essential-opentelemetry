using System.Diagnostics.CodeAnalysis;
using Essential.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry.Metrics;

namespace Essential.OpenTelemetry;

public static class ColoredConsoleMetricsExtensions
{
    private const int DefaultExportIntervalMilliseconds = 60_000;
    private const int DefaultExportTimeoutMilliseconds = 30_000;

    /// <summary>Adds the colored console exporter using default options.</summary>
    /// <param name="builder">The meter provider builder.</param>
    /// <returns>The supplied builder.</returns>
    public static MeterProviderBuilder AddColoredConsoleExporter(
        this MeterProviderBuilder builder
    ) => AddColoredConsoleExporter(builder, name: null, configure: null);

    /// <summary>
    /// Adds ColoredConsole exporter to the MeterProvider.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="configure">Callback action for configuring <see cref="ColoredConsoleOptions"/>.</param>
    /// <param name="exportIntervalMilliseconds">The export interval for this reader in milliseconds, or null to use the configured interval.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    [SuppressMessage(
        "ApiDesign",
        "RS0026",
        Justification = "The configure-first and name-first overloads both retain their defaults."
    )]
    public static MeterProviderBuilder AddColoredConsoleExporter(
        this MeterProviderBuilder builder,
        Action<ColoredConsoleOptions>? configure,
        int? exportIntervalMilliseconds = null
    ) =>
        AddColoredConsoleExporter(
            builder,
            name: null,
            configure,
            exportIntervalMilliseconds.HasValue
                ? reader => reader.ExportIntervalMilliseconds = exportIntervalMilliseconds
                : null
        );

    /// <summary>Adds the colored console exporter with the specified interval.</summary>
    /// <param name="builder">The meter provider builder.</param>
    /// <param name="exportIntervalMilliseconds">The export interval for this reader in milliseconds.</param>
    /// <returns>The supplied meter provider builder.</returns>
    public static MeterProviderBuilder AddColoredConsoleExporter(
        this MeterProviderBuilder builder,
        int exportIntervalMilliseconds
    ) => AddColoredConsoleExporter(builder, configure: null, exportIntervalMilliseconds);

    /// <summary>
    /// Adds ColoredConsole exporter to the MeterProvider.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="name">The name used for both exporter and reader options, or null for the default options.</param>
    /// <param name="configure">Optional callback to override settings for this exporter.</param>
    /// <param name="configurePeriodicReader">Optional callback to override the interval and timeout for this reader.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    [SuppressMessage(
        "ApiDesign",
        "RS0026",
        Justification = "The configure-first and name-first overloads both retain their defaults."
    )]
    public static MeterProviderBuilder AddColoredConsoleExporter(
        this MeterProviderBuilder builder,
        string? name,
        Action<ColoredConsoleOptions>? configure = null,
        Action<PeriodicExportingMetricReaderOptions>? configurePeriodicReader = null
    )
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        name ??= Options.DefaultName;

        return builder.AddReader(sp =>
        {
            var exporterOptions = sp.GetRequiredService<IOptionsMonitor<ColoredConsoleOptions>>()
                .Get(name)
                .Clone();
            configure?.Invoke(exporterOptions);

            var periodicReaderOptions = sp.GetRequiredService<
                IOptionsMonitor<PeriodicExportingMetricReaderOptions>
            >()
                .Get(name);

            if (configurePeriodicReader != null)
            {
                periodicReaderOptions = new PeriodicExportingMetricReaderOptions
                {
                    ExportIntervalMilliseconds = periodicReaderOptions.ExportIntervalMilliseconds,
                    ExportTimeoutMilliseconds = periodicReaderOptions.ExportTimeoutMilliseconds,
                };
                configurePeriodicReader(periodicReaderOptions);
            }

            var exporter = new ColoredConsoleMetricExporter(exporterOptions);
            return new PeriodicExportingMetricReader(
                exporter,
                periodicReaderOptions.ExportIntervalMilliseconds
                    ?? DefaultExportIntervalMilliseconds,
                periodicReaderOptions.ExportTimeoutMilliseconds ?? DefaultExportTimeoutMilliseconds
            );
        });
    }
}
