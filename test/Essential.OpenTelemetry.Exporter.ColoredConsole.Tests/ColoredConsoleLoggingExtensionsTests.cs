using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;
using Xunit;

namespace Essential.OpenTelemetry.Exporter.ColoredConsole.Tests;

[Collection("ColoredConsoleTests")]
public class ColoredConsoleLoggingExtensionsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LoggingAndMetricsKeepSeparateTimestampFormatsTest(bool useLoggerOptions)
    {
        // Arrange
        using var meter = new Meter(nameof(LoggingAndMetricsKeepSeparateTimestampFormatsTest));
        var console = new MockConsole();
        var auditConsole = new MockConsole();
        var services = new ServiceCollection();
        services.Configure<ColoredConsoleOptions>(o =>
        {
            o.Console = console;
            o.TimestampFormat = "'DEFAULT '";
        });
        services.Configure<ColoredConsoleOptions>("audit", o => o.Console = auditConsole);
        if (useLoggerOptions)
        {
            services.AddLogging(logging =>
                logging.AddOpenTelemetry(o =>
                {
                    o.AddColoredConsoleExporter();
                    o.AddColoredConsoleExporter(options =>
                    {
                        options.Console = auditConsole;
                        options.TimestampFormat = "'AUDIT '";
                    });
                })
            );
        }
        else
        {
            services
                .AddOpenTelemetry()
                .WithLogging(b =>
                {
                    b.AddColoredConsoleExporter();
                    b.AddColoredConsoleExporter(
                        "audit",
                        options => options.TimestampFormat = "'AUDIT '"
                    );
                });
        }
        services
            .AddOpenTelemetry()
            .WithMetrics(b =>
                b.AddMeter(meter.Name)
                    .AddColoredConsoleExporter(o => o.TimestampFormat = "'METRIC '")
            );

        // Act
        using var provider = services.BuildServiceProvider();
        var metrics = provider.GetRequiredService<MeterProvider>();
        provider
            .GetRequiredService<ILogger<ColoredConsoleLoggingExtensionsTests>>()
            .TestLog("hello");
        meter.CreateCounter<int>("requests").Add(1);
        metrics.ForceFlush();

        // Assert
        Assert.StartsWith("DEFAULT INFO", console.GetOutput());
        Assert.Contains("METRIC ", console.GetOutput());
        Assert.StartsWith("AUDIT INFO", auditConsole.GetOutput());
    }
}
