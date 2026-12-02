using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.IO.Abstractions.TestingHelpers;
using System.Text.Json;
using Essential.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using Xunit;

namespace Essential.OpenTelemetry.Exporter.OtlpFile.Tests;

[Collection("OtlpFileTests")]
public class OtlpFileOutputTests
{
    [Fact]
    public void NullPathWritesToStdoutTest()
    {
        // Arrange
        var mockConsole = new MockConsole();
        var mockFileSystem = new MockFileSystem();

        using var loggerFactory = LoggerFactory.Create(logging =>
            logging.AddOpenTelemetry(options =>
            {
                options.AddOtlpFileExporter(configure =>
                {
                    configure.Path = null;
                    configure.Console = mockConsole;
                    configure.FileSystem = mockFileSystem;
                });
            })
        );

        // Act
        var logger = loggerFactory.CreateLogger<OtlpFileOutputTests>();
#pragma warning disable CA1848
        logger.LogInformation("Hello stdout");
#pragma warning restore CA1848

        // Assert
        Assert.Single(mockConsole.Lines);
        Assert.Empty(mockFileSystem.AllFiles);
    }

    [Fact]
    public void SeparateFilesPerSignalInlineConfigureTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/telemetry");
        var activitySourceName =
            "OtlpFileOutputTests.SeparateFiles." + Guid.NewGuid().ToString("N");
        var meterName = "OtlpFileOutputTests.SeparateFiles." + Guid.NewGuid().ToString("N");
        using var activitySource = new ActivitySource(activitySourceName);
        using var meter = new Meter(meterName);
        var counter = meter.CreateCounter<long>("test.counter");

        var services = new ServiceCollection();
        services.AddLogging(logging => logging.ClearProviders());
        services
            .AddOpenTelemetry()
            .WithLogging(logging =>
                logging.AddOtlpFileExporter(o =>
                {
                    o.Path = "/telemetry/logs.jsonl";
                    o.FileSystem = mockFileSystem;
                })
            )
            .WithTracing(tracing =>
                tracing
                    .AddSource(activitySourceName)
                    .AddOtlpFileExporter(o =>
                    {
                        o.Path = "/telemetry/traces.jsonl";
                        o.FileSystem = mockFileSystem;
                    })
            )
            .WithMetrics(metrics =>
                metrics
                    .AddMeter(meterName)
                    .AddOtlpFileExporter(o =>
                    {
                        o.Path = "/telemetry/metrics.jsonl";
                        o.FileSystem = mockFileSystem;
                    })
            );

        using (var provider = services.BuildServiceProvider())
        {
            var logger = provider.GetRequiredService<ILogger<OtlpFileOutputTests>>();
            var tracerProvider = provider.GetRequiredService<TracerProvider>();
            var meterProvider = provider.GetRequiredService<MeterProvider>();

            // Act
            using (var activity = activitySource.StartActivity("TestSpan"))
            {
#pragma warning disable CA1848
                logger.LogInformation("Test log message");
#pragma warning restore CA1848
                counter.Add(42);
            }
        }

        // Assert
        Assert.True(mockFileSystem.FileExists("/telemetry/logs.jsonl"));
        Assert.True(mockFileSystem.FileExists("/telemetry/traces.jsonl"));
        Assert.True(mockFileSystem.FileExists("/telemetry/metrics.jsonl"));

        var logLines = ReadLines(mockFileSystem, "/telemetry/logs.jsonl");
        var traceLines = ReadLines(mockFileSystem, "/telemetry/traces.jsonl");
        var metricLines = ReadLines(mockFileSystem, "/telemetry/metrics.jsonl");

        Assert.Single(logLines);
        Assert.Single(traceLines);
        Assert.Single(metricLines);

        Assert.True(
            JsonDocument.Parse(logLines[0]).RootElement.TryGetProperty("resourceLogs", out _)
        );
        Assert.True(
            JsonDocument.Parse(traceLines[0]).RootElement.TryGetProperty("resourceSpans", out _)
        );
        Assert.True(
            JsonDocument.Parse(metricLines[0]).RootElement.TryGetProperty("resourceMetrics", out _)
        );
    }

    [Fact]
    public void NamedOptionsPerSignalTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/named");
        var activitySourceName = "OtlpFileOutputTests.Named." + Guid.NewGuid().ToString("N");
        var meterName = "OtlpFileOutputTests.Named." + Guid.NewGuid().ToString("N");
        using var activitySource = new ActivitySource(activitySourceName);
        using var meter = new Meter(meterName);
        var counter = meter.CreateCounter<long>("named.counter");

        var services = new ServiceCollection();
        services.Configure<OtlpFileOptions>(
            "logs",
            o =>
            {
                o.Path = "/named/logs.jsonl";
                o.FileSystem = mockFileSystem;
            }
        );
        services.Configure<OtlpFileOptions>(
            "traces",
            o =>
            {
                o.Path = "/named/traces.jsonl";
                o.FileSystem = mockFileSystem;
            }
        );
        services.Configure<OtlpFileOptions>(
            "metrics",
            o =>
            {
                o.Path = "/named/metrics.jsonl";
                o.FileSystem = mockFileSystem;
            }
        );

        services.AddLogging(logging => logging.ClearProviders());
        services
            .AddOpenTelemetry()
            .WithLogging(logging => logging.AddOtlpFileExporter("logs"))
            .WithTracing(tracing =>
                tracing.AddSource(activitySourceName).AddOtlpFileExporter("traces")
            )
            .WithMetrics(metrics => metrics.AddMeter(meterName).AddOtlpFileExporter("metrics"));

        using (var provider = services.BuildServiceProvider())
        {
            var logger = provider.GetRequiredService<ILogger<OtlpFileOutputTests>>();
            var tracerProvider = provider.GetRequiredService<TracerProvider>();
            var meterProvider = provider.GetRequiredService<MeterProvider>();

            // Act
            using (var activity = activitySource.StartActivity("NamedSpan"))
            {
#pragma warning disable CA1848
                logger.LogInformation("Named log");
#pragma warning restore CA1848
                counter.Add(1);
            }
        }

        // Assert
        Assert.Single(ReadLines(mockFileSystem, "/named/logs.jsonl"));
        Assert.Single(ReadLines(mockFileSystem, "/named/traces.jsonl"));
        Assert.Single(ReadLines(mockFileSystem, "/named/metrics.jsonl"));
    }

    [Fact]
    public void SharedFileAcrossMultipleSignalsTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/shared");
        var activitySourceName = "OtlpFileOutputTests.Shared." + Guid.NewGuid().ToString("N");
        var meterName = "OtlpFileOutputTests.Shared." + Guid.NewGuid().ToString("N");
        using var activitySource = new ActivitySource(activitySourceName);
        using var meter = new Meter(meterName);
        var counter = meter.CreateCounter<long>("shared.counter");

        var services = new ServiceCollection();
        services.Configure<OtlpFileOptions>(o =>
        {
            o.Path = "/shared/telemetry.jsonl";
            o.FileSystem = mockFileSystem;
        });

        services.AddLogging(logging => logging.ClearProviders());
        services
            .AddOpenTelemetry()
            .WithLogging(logging => logging.AddOtlpFileExporter())
            .WithTracing(tracing => tracing.AddSource(activitySourceName).AddOtlpFileExporter())
            .WithMetrics(metrics => metrics.AddMeter(meterName).AddOtlpFileExporter());

        using (var provider = services.BuildServiceProvider())
        {
            var logger = provider.GetRequiredService<ILogger<OtlpFileOutputTests>>();
            var tracerProvider = provider.GetRequiredService<TracerProvider>();
            var meterProvider = provider.GetRequiredService<MeterProvider>();

            // Act
            using (var activity = activitySource.StartActivity("SharedSpan"))
            {
#pragma warning disable CA1848
                logger.LogInformation("Shared log");
#pragma warning restore CA1848
                counter.Add(7);
            }
        }

        // Assert - all 3 signals should be written as valid JSONL lines to the same file
        var lines = ReadLines(mockFileSystem, "/shared/telemetry.jsonl");
        Assert.Equal(3, lines.Count);

        var rootProperties = lines
            .Select(line => JsonDocument.Parse(line).RootElement.EnumerateObject().First().Name)
            .ToHashSet();

        Assert.Contains("resourceLogs", rootProperties);
        Assert.Contains("resourceSpans", rootProperties);
        Assert.Contains("resourceMetrics", rootProperties);
    }

    [Fact]
    public void AppendFalseTruncatesExistingFileTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                ["/data/logs.jsonl"] = new MockFileData("{\"existing\":true}\n"),
            }
        );

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/data/logs.jsonl";
                        configure.Append = false;
                        configure.FileSystem = mockFileSystem;
                    });
                })
            )
        )
        {
            // Act
            var logger = loggerFactory.CreateLogger<OtlpFileOutputTests>();
#pragma warning disable CA1848
            logger.LogInformation("Fresh line");
#pragma warning restore CA1848
        }

        // Assert
        var lines = ReadLines(mockFileSystem, "/data/logs.jsonl");
        Assert.Single(lines);
        Assert.True(JsonDocument.Parse(lines[0]).RootElement.TryGetProperty("resourceLogs", out _));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LoggingRegistrationsAppendToConfiguredPathTest(bool useLoggerOptions)
    {
        // Arrange
        var mockFileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                ["/data/logs.jsonl"] = new MockFileData("{\"existing\":true}\n"),
            }
        );

        var services = new ServiceCollection();
        services.Configure<OtlpFileOptions>(o =>
        {
            o.Path = "/data/logs.jsonl";
            o.FileSystem = mockFileSystem;
        });
        if (useLoggerOptions)
        {
            services.AddLogging(logging =>
                logging.AddOpenTelemetry(o =>
                    o.AddOtlpFileExporter(options => options.Append = true)
                )
            );
        }
        else
        {
            services
                .AddOpenTelemetry()
                .WithLogging(b => b.AddOtlpFileExporter(options => options.Append = true));
        }

        using (var provider = services.BuildServiceProvider())
        {
            // Act
            var logger = provider.GetRequiredService<ILogger<OtlpFileOutputTests>>();
#pragma warning disable CA1848
            logger.LogInformation("Appended line");
#pragma warning restore CA1848
        }

        // Assert
        var lines = ReadLines(mockFileSystem, "/data/logs.jsonl");
        Assert.Equal(2, lines.Count);
        Assert.Equal("{\"existing\":true}", lines[0]);
        Assert.True(JsonDocument.Parse(lines[1]).RootElement.TryGetProperty("resourceLogs", out _));
    }

    [Fact]
    public void LoggerOptionsUsesDefaultAndNamedPathsWithLocalOverridesTest()
    {
        // Arrange
        var files = new MockFileSystem();
        files.AddDirectory("/logs");
        using (
            var factory = LoggerFactory.Create(logging =>
            {
                logging.Services.ConfigureAll<OtlpFileOptions>(o => o.FileSystem = files);
                logging.Services.Configure<OtlpFileOptions>(o => o.Path = "/logs/default.jsonl");
                logging.Services.Configure<OtlpFileOptions>(
                    "audit",
                    o => o.Path = "/logs/audit.jsonl"
                );
                logging.AddOpenTelemetry(o =>
                {
                    o.AddOtlpFileExporter();
                    o.AddOtlpFileExporter(
                        "audit",
                        options => options.Path = "/logs/override.jsonl"
                    );
                    o.AddOtlpFileExporter("audit");
                });
            })
        )
        {
            // Act
#pragma warning disable CA1848
            factory.CreateLogger<OtlpFileOutputTests>().LogInformation("Audit entry");
#pragma warning restore CA1848
        }

        // Assert
        Assert.Single(ReadLines(files, "/logs/default.jsonl"));
        Assert.Single(ReadLines(files, "/logs/audit.jsonl"));
        Assert.Single(ReadLines(files, "/logs/override.jsonl"));
    }

    [Fact]
    public void CreateDirectoryFalseThrowsWhenDirectoryMissingTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        var options = new OtlpFileOptions
        {
            Path = "/missing/nested/logs.jsonl",
            CreateDirectory = false,
            FileSystem = mockFileSystem,
        };

        // Act & Assert
        Assert.Throws<DirectoryNotFoundException>(() => new OtlpFileLogRecordExporter(options));
    }

    [Fact]
    public void CreateDirectoryTrueCreatesParentDirectoryTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/missing/nested/logs.jsonl";
                        configure.CreateDirectory = true;
                        configure.FileSystem = mockFileSystem;
                    });
                })
            )
        )
        {
            // Act
            var logger = loggerFactory.CreateLogger<OtlpFileOutputTests>();
#pragma warning disable CA1848
            logger.LogInformation("Created directory log");
#pragma warning restore CA1848
        }

        // Assert
        Assert.True(mockFileSystem.Directory.Exists("/missing/nested"));
        Assert.Single(ReadLines(mockFileSystem, "/missing/nested/logs.jsonl"));
    }

    [Fact]
    public void DisposeReleasesRegistryReferenceAndAllowsReopenTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/reopen");

        // Act - first lifecycle writes line 1 and disposes
        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/reopen/logs.jsonl";
                        configure.Append = true;
                        configure.FileSystem = mockFileSystem;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileOutputTests>();
#pragma warning disable CA1848
            logger.LogInformation("First session");
#pragma warning restore CA1848
        }

        // Second lifecycle reopens and appends line 2
        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/reopen/logs.jsonl";
                        configure.Append = true;
                        configure.FileSystem = mockFileSystem;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileOutputTests>();
#pragma warning disable CA1848
            logger.LogInformation("Second session");
#pragma warning restore CA1848
        }

        // Assert
        var lines = ReadLines(mockFileSystem, "/reopen/logs.jsonl");
        Assert.Equal(2, lines.Count);
    }

    private static List<string> ReadLines(MockFileSystem fileSystem, string path)
    {
        return fileSystem
            .File.ReadAllText(path)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .ToList();
    }
}
