using Essential.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Metrics;

namespace Essential.OpenTelemetry;

/// <summary>
/// Extension methods for registering the OTLP file exporter with OpenTelemetry metrics.
/// </summary>
public static class OtlpFileMetricsExtensions
{
    private const int DefaultExportIntervalMilliseconds = 60_000;
    private const int DefaultExportTimeoutMilliseconds = 30_000;

    /// <summary>
    /// Adds OTLP File exporter to the MeterProvider.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    public static MeterProviderBuilder AddOtlpFileExporter(this MeterProviderBuilder builder) =>
        AddOtlpFileExporter(builder, name: null, configure: null);

    /// <summary>
    /// Adds OTLP File exporter to the MeterProvider.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="configure">Callback action for configuring <see cref="OtlpFileOptions"/>.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    public static MeterProviderBuilder AddOtlpFileExporter(
        this MeterProviderBuilder builder,
        Action<OtlpFileOptions>? configure
    ) => AddOtlpFileExporter(builder, name: null, configure);

    /// <summary>
    /// Adds OTLP File exporter to the MeterProvider.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="name">Optional name which is used when retrieving options.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    public static MeterProviderBuilder AddOtlpFileExporter(
        this MeterProviderBuilder builder,
        string? name
    ) => AddOtlpFileExporter(builder, name, configureExporter: null, configurePeriodicReader: null);

    /// <summary>
    /// Adds OTLP File exporter to the MeterProvider.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="name">Optional name which is used when retrieving options.</param>
    /// <param name="configure">Optional callback action for configuring <see cref="OtlpFileOptions"/>.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    public static MeterProviderBuilder AddOtlpFileExporter(
        this MeterProviderBuilder builder,
        string? name,
        Action<OtlpFileOptions>? configure
    ) => AddOtlpFileExporter(builder, name, configure, configurePeriodicReader: null);

    /// <summary>
    /// Adds OTLP File exporter to the MeterProvider with configurable export interval.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="exportIntervalMilliseconds">The export interval for this reader in milliseconds.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> builder to chain the calls.</returns>
    public static MeterProviderBuilder AddOtlpFileExporter(
        this MeterProviderBuilder builder,
        int exportIntervalMilliseconds
    ) => AddOtlpFileExporter(builder, configure: null, exportIntervalMilliseconds);

    /// <summary>
    /// Adds OTLP File exporter to the MeterProvider with configurable export interval.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="configure">Callback action for configuring <see cref="OtlpFileOptions"/>.</param>
    /// <param name="exportIntervalMilliseconds">The export interval in milliseconds.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    public static MeterProviderBuilder AddOtlpFileExporter(
        this MeterProviderBuilder builder,
        Action<OtlpFileOptions>? configure,
        int exportIntervalMilliseconds
    ) =>
        AddOtlpFileExporter(
            builder,
            name: null,
            configure,
            periodicReaderOptions =>
                periodicReaderOptions.ExportIntervalMilliseconds = exportIntervalMilliseconds
        );

    /// <summary>
    /// Adds OTLP File exporter to the MeterProvider.
    /// </summary>
    /// <param name="builder"><see cref="MeterProviderBuilder"/> builder to use.</param>
    /// <param name="name">Optional name which is used when retrieving options.</param>
    /// <param name="configureExporter">Optional callback action for configuring <see cref="OtlpFileOptions"/>.</param>
    /// <param name="configurePeriodicReader">Optional callback to override the selected interval and timeout for this reader only.</param>
    /// <returns>The instance of <see cref="MeterProviderBuilder"/> to chain the calls.</returns>
    public static MeterProviderBuilder AddOtlpFileExporter(
        this MeterProviderBuilder builder,
        string? name,
        Action<OtlpFileOptions>? configureExporter,
        Action<PeriodicExportingMetricReaderOptions>? configurePeriodicReader
    )
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        name ??= Options.DefaultName;

        return builder.AddReader(sp =>
        {
            var exporterOptions = sp.GetRequiredService<IOptionsMonitor<OtlpFileOptions>>()
                .Get(name)
                .Clone();
            configureExporter?.Invoke(exporterOptions);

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

            var exporter = new OtlpFileMetricExporter(exporterOptions);
            return new PeriodicExportingMetricReader(
                exporter,
                periodicReaderOptions.ExportIntervalMilliseconds
                    ?? DefaultExportIntervalMilliseconds,
                periodicReaderOptions.ExportTimeoutMilliseconds ?? DefaultExportTimeoutMilliseconds
            );
        });
    }
}
