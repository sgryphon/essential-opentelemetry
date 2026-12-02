using System.Diagnostics.Metrics;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Xunit;

namespace Essential.OpenTelemetry.Exporter.ColoredConsole.Tests;

[Collection("ColoredConsoleTests")]
public class ColoredConsoleMetricExtensionsTests()
{
    [Fact]
    public void SameNameReadersKeepTheirOwnIntervalAndTimeoutTest()
    {
        // Arrange
        var services = new ServiceCollection();

        services.Configure<PeriodicExportingMetricReaderOptions>(
            "shared",
            o =>
            {
                o.ExportIntervalMilliseconds = 60_000;
                o.ExportTimeoutMilliseconds = 2_000;
            }
        );
        PeriodicExportingMetricReaderOptions? fast = null;
        PeriodicExportingMetricReaderOptions? slow = null;
        services
            .AddOpenTelemetry()
            .WithMetrics(metrics =>
            {
                metrics.AddColoredConsoleExporter(
                    "shared",
                    null,
                    o =>
                    {
                        o.ExportIntervalMilliseconds = 5_000;
                        fast = o;
                    }
                );
                metrics.AddColoredConsoleExporter(
                    "shared",
                    null,
                    o =>
                    {
                        o.ExportTimeoutMilliseconds = 3_000;
                        slow = o;
                    }
                );
            });

        // Act
        using var sp = services.BuildServiceProvider();
        sp.GetRequiredService<MeterProvider>();

        // Assert: each reader inherits only the setting it didn't override.
        Assert.NotNull(fast);
        Assert.Equal(5_000, fast.ExportIntervalMilliseconds);
        Assert.Equal(2_000, fast.ExportTimeoutMilliseconds);
        Assert.NotNull(slow);
        Assert.Equal(60_000, slow.ExportIntervalMilliseconds);
        Assert.Equal(3_000, slow.ExportTimeoutMilliseconds);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(5000)]
    public void BasicMetricSettingsCheckViaReflectionTest(int? exportIntervalMilliseconds)
    {
        // Arrange
        var mockConsole = new MockConsole();

        using var meter = new Meter("TestMeter");

        var meterBuilder = Sdk.CreateMeterProviderBuilder()
            .ConfigureResource(r => r.AddService("myservice"))
            .AddMeter(meter.Name);
        if (exportIntervalMilliseconds.HasValue)
            meterBuilder.AddColoredConsoleExporter(exportIntervalMilliseconds.Value);
        else
            meterBuilder.AddColoredConsoleExporter();

        // Act
        using var meterProvider = meterBuilder.Build();

        // Assert - use reflection to get the internal Reader property
        var readerProperty = meterProvider
            .GetType()
            .GetProperty("Reader", BindingFlags.NonPublic | BindingFlags.Instance);
        var reader = readerProperty?.GetValue(meterProvider) as PeriodicExportingMetricReader;

        Assert.NotNull(reader);

        // Access the export interval via reflection (it's also not publicly exposed as a getter)
        var intervalField = typeof(PeriodicExportingMetricReader).GetField(
            "ExportIntervalMilliseconds",
            BindingFlags.NonPublic | BindingFlags.Instance
        );
        var interval = (int?)intervalField?.GetValue(reader);
        Assert.Equal(exportIntervalMilliseconds ?? 60_000, interval);
    }

    [Fact]
    public async Task ConfiguredMetricSettingsCheckViaReflectionTest()
    {
        // Arrange
        var mockConsole = new MockConsole();

        using var meter = new Meter("TestMeter");

        var meterBuilder = Sdk.CreateMeterProviderBuilder()
            .ConfigureResource(r => r.AddService("myservice"))
            .AddMeter(meter.Name)
            .AddColoredConsoleExporter(
                name: null,
                configureExporter: null,
                periodicReaderOptions =>
                {
                    periodicReaderOptions.ExportIntervalMilliseconds = 2000;
                    periodicReaderOptions.ExportTimeoutMilliseconds = 3000;
                }
            );

        // Act
        using var meterProvider = meterBuilder.Build();

        // Assert - use reflection to get the internal Reader property
        var readerProperty = meterProvider
            .GetType()
            .GetProperty("Reader", BindingFlags.NonPublic | BindingFlags.Instance);
        var reader = readerProperty?.GetValue(meterProvider) as PeriodicExportingMetricReader;

        Assert.NotNull(reader);

        // Access the export interval via reflection (it's also not publicly exposed as a getter)
        var intervalField = typeof(PeriodicExportingMetricReader).GetField(
            "ExportIntervalMilliseconds",
            BindingFlags.NonPublic | BindingFlags.Instance
        );
        var interval = (int?)intervalField?.GetValue(reader);
        Assert.Equal(2000, interval);

        var timeoutField = typeof(PeriodicExportingMetricReader).GetField(
            "ExportTimeoutMilliseconds",
            BindingFlags.NonPublic | BindingFlags.Instance
        );
        var timeout = (int?)timeoutField?.GetValue(reader);
        Assert.Equal(3000, timeout);
    }
}
