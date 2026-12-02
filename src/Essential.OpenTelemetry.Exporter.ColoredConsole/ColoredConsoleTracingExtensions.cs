using System.Diagnostics;
using Essential.OpenTelemetry.Exporter;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Essential.OpenTelemetry;

public static class ColoredConsoleTracingExtensions
{
    /// <summary>
    /// Adds Console exporter to the TracerProvider.
    /// </summary>
    /// <param name="builder"><see cref="TracerProviderBuilder"/> builder to use.</param>
    /// <returns>The instance of <see cref="TracerProviderBuilder"/> to chain the calls.</returns>
    public static TracerProviderBuilder AddColoredConsoleExporter(
        this TracerProviderBuilder builder
    ) => AddColoredConsoleExporter(builder, name: null, configure: null);

    /// <summary>
    /// Adds Console exporter to the TracerProvider.
    /// </summary>
    /// <param name="builder"><see cref="TracerProviderBuilder"/> builder to use.</param>
    /// <param name="configure">Callback action for configuring <see cref="ColoredConsoleOptions"/>.</param>
    /// <returns>The instance of <see cref="TracerProviderBuilder"/> to chain the calls.</returns>
    public static TracerProviderBuilder AddColoredConsoleExporter(
        this TracerProviderBuilder builder,
        Action<ColoredConsoleOptions> configure
    ) => AddColoredConsoleExporter(builder, name: null, configure);

    /// <summary>Adds the colored console exporter using the selected options.</summary>
    /// <param name="builder">The tracer provider builder.</param>
    /// <param name="name">The options name, or null for default options.</param>
    /// <returns>The supplied tracer provider builder.</returns>
    public static TracerProviderBuilder AddColoredConsoleExporter(
        this TracerProviderBuilder builder,
        string? name
    ) => AddColoredConsoleExporter(builder, name, configure: null);

    /// <summary>
    /// Adds Console exporter to the TracerProvider.
    /// </summary>
    /// <param name="builder"><see cref="TracerProviderBuilder"/> builder to use.</param>
    /// <param name="name">Optional name which is used when retrieving options.</param>
    /// <param name="configure">Optional callback action for configuring <see cref="ColoredConsoleOptions"/>.</param>
    /// <returns>The instance of <see cref="TracerProviderBuilder"/> to chain the calls.</returns>
    public static TracerProviderBuilder AddColoredConsoleExporter(
        this TracerProviderBuilder builder,
        string? name,
        Action<ColoredConsoleOptions>? configure
    )
    {
        if (builder == null)
            throw new ArgumentNullException(nameof(builder));

        name ??= Options.DefaultName;

        return builder.AddProcessor(sp =>
        {
            var options = sp.GetRequiredService<IOptionsMonitor<ColoredConsoleOptions>>()
                .Get(name)
                .Clone();
            configure?.Invoke(options);

            return new SimpleActivityExportProcessor(new ColoredConsoleActivityExporter(options));
        });
    }
}
