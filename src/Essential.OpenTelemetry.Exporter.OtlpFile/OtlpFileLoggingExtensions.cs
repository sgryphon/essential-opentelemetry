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
    /// <summary>Adds the OTLP file exporter using default options.</summary>
    /// <param name="loggerProviderBuilder">The logger provider builder.</param>
    /// <returns>The supplied builder.</returns>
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
    /// <param name="configure">Optional callback action for configuring <see cref="OtlpFileOptions"/>.</param>
    /// <returns>The supplied instance of <see cref="LoggerProviderBuilder"/> to chain the calls.</returns>
    public static LoggerProviderBuilder AddOtlpFileExporter(
        this LoggerProviderBuilder loggerProviderBuilder,
        string? name,
        Action<OtlpFileOptions>? configure = null
    )
    {
        if (loggerProviderBuilder == null)
            throw new ArgumentNullException(nameof(loggerProviderBuilder));

        return loggerProviderBuilder.AddProcessor(sp => CreateProcessor(sp, name, configure));
    }

    internal static SimpleLogRecordExportProcessor CreateProcessor(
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
