using System.Diagnostics;
using System.IO.Abstractions.TestingHelpers;
using System.Text.Json;
using Essential.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Trace;
using Xunit;

namespace Essential.OpenTelemetry.Exporter.OtlpFile.Tests;

[Collection("OtlpFileTests")]
public class OtlpFileRotationTests
{
    [Fact]
    public void RotationNullDoesNotRotateTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/app.jsonl";
                        configure.Rotation = null;
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act
#pragma warning disable CA1848
            logger.LogInformation("First message");
            logger.LogInformation("Second message");
            logger.LogInformation("Third message");
#pragma warning restore CA1848
        }

        // Assert
        var files = mockFileSystem.Directory.GetFiles("/logs");
        Assert.Single(files);
        Assert.Equal(3, ReadLines(mockFileSystem, "/logs/app.jsonl").Count);
    }

    [Fact]
    public void RotationDisabledDoesNotRotateAndAllowsAppendTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                ["/logs/app.jsonl"] = new MockFileData("{\"existing\":true}\n"),
            }
        );
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/app.jsonl";
                        configure.Append = true;
                        configure.Rotation = new OtlpFileRotationOptions
                        {
                            Enabled = false,
                            MaxBytesOverride = 50,
                        };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act
#pragma warning disable CA1848
            logger.LogInformation("First message");
            logger.LogInformation("Second message");
#pragma warning restore CA1848
        }

        // Assert
        var files = mockFileSystem.Directory.GetFiles("/logs");
        Assert.Single(files);
        Assert.Equal(3, ReadLines(mockFileSystem, "/logs/app.jsonl").Count);
    }

    [Fact]
    public void RotationTriggeredAtMaxBytesWithUtcTimestampTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero),
            TimeZoneInfo.CreateCustomTimeZone("UTC+10", TimeSpan.FromHours(10), "UTC+10", "UTC+10")
        );

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/data.jsonl";
                        configure.Rotation = new OtlpFileRotationOptions
                        {
                            LocalTime = false,
                            MaxBytesOverride = 50,
                        };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act - each serialized OTLP log line is > 50 bytes, so second write rotates the first
#pragma warning disable CA1848
            logger.LogInformation("First message");
            logger.LogInformation("Second message");
#pragma warning restore CA1848
        }

        // Assert
        var expectedRotatedPath = "/logs/data-2026-11-29T05-02-14.173-size.jsonl";
        Assert.True(mockFileSystem.FileExists(expectedRotatedPath));
        Assert.True(mockFileSystem.FileExists("/logs/data.jsonl"));

        var rotatedLines = ReadLines(mockFileSystem, expectedRotatedPath);
        var activeLines = ReadLines(mockFileSystem, "/logs/data.jsonl");

        Assert.Single(rotatedLines);
        Assert.Single(activeLines);
        Assert.Contains("First message", rotatedLines[0]);
        Assert.Contains("Second message", activeLines[0]);
    }

    [Fact]
    public void RotationLocalTimeUsesLocalClockTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            utcNow: new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero),
            localTimeZone: TimeZoneInfo.CreateCustomTimeZone(
                "UTC+10",
                TimeSpan.FromHours(10),
                "UTC+10",
                "UTC+10"
            )
        );

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/data.jsonl";
                        configure.Rotation = new OtlpFileRotationOptions
                        {
                            LocalTime = true,
                            MaxBytesOverride = 50,
                        };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act
#pragma warning disable CA1848
            logger.LogInformation("First message");
            logger.LogInformation("Second message");
#pragma warning restore CA1848
        }

        // Assert
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T15-02-14.173-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data.jsonl"));
    }

    [Fact]
    public void RotationExtensionlessFilePathTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/telemetry";
                        configure.Rotation = new OtlpFileRotationOptions { MaxBytesOverride = 50 };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act
#pragma warning disable CA1848
            logger.LogInformation("First message");
            logger.LogInformation("Second message");
#pragma warning restore CA1848
        }

        // Assert
        Assert.True(mockFileSystem.FileExists("/logs/telemetry-2026-11-29T05-02-14.173-size"));
        Assert.True(mockFileSystem.FileExists("/logs/telemetry"));
    }

    [Fact]
    public void RotationSameMillisecondDisambiguatesFilenameTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/data.jsonl";
                        configure.Rotation = new OtlpFileRotationOptions { MaxBytesOverride = 50 };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act - three writes at the exact same timestamp trigger two rotations
#pragma warning disable CA1848
            logger.LogInformation("Message 1");
            logger.LogInformation("Message 2");
            logger.LogInformation("Message 3");
#pragma warning restore CA1848
        }

        // Assert
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T05-02-14.173-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T05-02-14.173-size-1.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data.jsonl"));
    }

    [Fact]
    public void RotationWithAppendThrowsArgumentExceptionTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Append = true,
            Rotation = new OtlpFileRotationOptions { Enabled = true },
            FileSystem = mockFileSystem,
        };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => new OtlpFileLogRecordExporter(options));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void RotationWithNonPositiveMaxMegabytesThrowsTest(int maxMegabytes)
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxMegabytes = maxMegabytes },
            FileSystem = mockFileSystem,
        };

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new OtlpFileLogRecordExporter(options));
    }

    [Fact]
    public void SharedFileRotationAcrossMultipleExportersTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/shared");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var activitySourceName = "OtlpFileRotationTests.Shared." + Guid.NewGuid().ToString("N");
        using var activitySource = new ActivitySource(activitySourceName);

        var services = new ServiceCollection();
        services.Configure<OtlpFileOptions>(o =>
        {
            o.Path = "/shared/telemetry.jsonl";
            o.Rotation = new OtlpFileRotationOptions { MaxBytesOverride = 50 };
            o.FileSystem = mockFileSystem;
            o.TimeProvider = timeProvider;
        });

        services.AddLogging(logging => logging.ClearProviders());
        services
            .AddOpenTelemetry()
            .WithLogging(logging => logging.AddOtlpFileExporter())
            .WithTracing(tracing => tracing.AddSource(activitySourceName).AddOtlpFileExporter());

        using (var provider = services.BuildServiceProvider())
        {
            var logger = provider.GetRequiredService<ILogger<OtlpFileRotationTests>>();
            _ = provider.GetRequiredService<TracerProvider>();

            // Act - log writes first, then span ends and triggers rotation on the shared writer
            using (var activity = activitySource.StartActivity("SharedSpan"))
            {
#pragma warning disable CA1848
                logger.LogInformation("Shared log before span end");
#pragma warning restore CA1848
                timeProvider.UtcNow = timeProvider.UtcNow.AddSeconds(1);
            }
        }

        // Assert - rotated file has the log, active file has the span
        var rotatedPath = "/shared/telemetry-2026-11-29T05-02-15.173-size.jsonl";
        Assert.True(mockFileSystem.FileExists(rotatedPath));
        Assert.True(mockFileSystem.FileExists("/shared/telemetry.jsonl"));

        var rotatedLines = ReadLines(mockFileSystem, rotatedPath);
        var activeLines = ReadLines(mockFileSystem, "/shared/telemetry.jsonl");

        Assert.Single(rotatedLines);
        Assert.Single(activeLines);
        Assert.True(
            JsonDocument.Parse(rotatedLines[0]).RootElement.TryGetProperty("resourceLogs", out _)
        );
        Assert.True(
            JsonDocument.Parse(activeLines[0]).RootElement.TryGetProperty("resourceSpans", out _)
        );
    }

    private static List<string> ReadLines(MockFileSystem fileSystem, string path)
    {
        return fileSystem
            .File.ReadAllText(path)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .ToList();
    }
}
