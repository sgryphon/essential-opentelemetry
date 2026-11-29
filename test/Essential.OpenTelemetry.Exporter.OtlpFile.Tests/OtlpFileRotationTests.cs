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
                            MaxMegabytes = 0.00005,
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
                            MaxMegabytes = 0.00005,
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
                            MaxMegabytes = 0.00005,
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
                        configure.Rotation = new OtlpFileRotationOptions { MaxMegabytes = 0.00005 };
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
                        configure.Rotation = new OtlpFileRotationOptions { MaxMegabytes = 0.00005 };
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
    [InlineData(-0.001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    [InlineData(double.MaxValue)]
    public void RotationWithInvalidMaxMegabytesThrowsTest(double maxMegabytes)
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
    public void RotationWithFractionalMaxMegabytesRotatesTest()
    {
        // Arrange - 0.0005 MB is ~524 bytes, so a few log records trigger rotation
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxMegabytes = 0.0005 },
            FileSystem = mockFileSystem,
            TimeProvider = timeProvider,
        };

        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddOpenTelemetry(otlp =>
            {
                otlp.AddProcessor(
                    new SimpleLogRecordExportProcessor(new OtlpFileLogRecordExporter(options))
                );
            });
        });

        var logger = loggerFactory.CreateLogger("FractionalSizeTest");

        // Act
        for (var i = 0; i < 6; i++)
        {
#pragma warning disable CA1848
            logger.LogInformation("Log message number {Index} with some extra payload text", i);
#pragma warning restore CA1848
            timeProvider.UtcNow = timeProvider.UtcNow.AddSeconds(1);
        }

        // Assert - at least one rotated backup was created alongside the active file
        var files = mockFileSystem.Directory.GetFiles("/logs");
        Assert.True(files.Length >= 2);
        Assert.True(mockFileSystem.FileExists("/logs/data.jsonl"));
    }

    [Fact]
    public void RotationWithTinyMaxMegabytesWritesOneRecordPerFileTest()
    {
        // Arrange - tiny positive value that truncates to 0 bytes; first line still writes
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxMegabytes = 1e-9 },
            FileSystem = mockFileSystem,
            TimeProvider = timeProvider,
        };

        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddOpenTelemetry(otlp =>
            {
                otlp.AddProcessor(
                    new SimpleLogRecordExportProcessor(new OtlpFileLogRecordExporter(options))
                );
            });
        });

        var logger = loggerFactory.CreateLogger("TinySizeTest");

        // Act
#pragma warning disable CA1848
        logger.LogInformation("First message");
        timeProvider.UtcNow = timeProvider.UtcNow.AddSeconds(1);
        logger.LogInformation("Second message");
#pragma warning restore CA1848

        // Assert - first message rotated out, second message in active file
        var rotatedPath = "/logs/data-2026-11-29T05-02-15.173-size.jsonl";
        Assert.True(mockFileSystem.FileExists(rotatedPath));
        Assert.Single(ReadLines(mockFileSystem, rotatedPath));
        Assert.Single(ReadLines(mockFileSystem, "/logs/data.jsonl"));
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
            o.Rotation = new OtlpFileRotationOptions { MaxMegabytes = 0.00005 };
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

    [Fact]
    public void RetentionMaxBackupsDeletesOldestBackupsTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var startTime = new DateTimeOffset(2026, 11, 29, 10, 0, 0, 0, TimeSpan.Zero);
        var timeProvider = new MockTimeProvider(startTime);

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/data.jsonl";
                        configure.Rotation = new OtlpFileRotationOptions
                        {
                            MaxMegabytes = 0.00005,
                            MaxBackups = 2,
                        };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act - 5 writes trigger 4 rotations (at t+1m, t+2m, t+3m, t+4m)
            for (var i = 0; i < 5; i++)
            {
                timeProvider.UtcNow = startTime.AddMinutes(i);
#pragma warning disable CA1848
                logger.LogInformation("Message {Index}", i);
#pragma warning restore CA1848
            }
        }

        // Assert - only active file + 2 newest rotated backups remain
        Assert.True(mockFileSystem.FileExists("/logs/data.jsonl"));
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-29T10-01-00.000-size.jsonl"));
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-29T10-02-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T10-03-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T10-04-00.000-size.jsonl"));
        Assert.Equal(3, mockFileSystem.Directory.GetFiles("/logs").Length);
    }

    [Fact]
    public void RetentionMaxDaysDeletesExpiredBackupsTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                ["/logs/data-2026-11-20T10-00-00.000-size.jsonl"] = new MockFileData("old1\n"),
                ["/logs/data-2026-11-25T10-00-00.000-size.jsonl"] = new MockFileData("old2\n"),
                ["/logs/data-2026-11-27T10-00-00.000-size.jsonl"] = new MockFileData("recent\n"),
            }
        );
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 10, 0, 0, 0, TimeSpan.Zero)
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
                            MaxMegabytes = 0.00005,
                            MaxDays = 3,
                            MaxBackups = 100,
                        };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act - two writes trigger one rotation at 2026-11-29T10:00:00 (cutoff = 2026-11-26T10:00:00)
#pragma warning disable CA1848
            logger.LogInformation("First message");
            logger.LogInformation("Second message");
#pragma warning restore CA1848
        }

        // Assert - files before Nov 26 deleted; Nov 27 and Nov 29 kept
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-20T10-00-00.000-size.jsonl"));
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-25T10-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-27T10-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T10-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data.jsonl"));
    }

    [Fact]
    public void RetentionMaxDaysNullRetainsOldBackupsTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                ["/logs/data-2025-01-01T00-00-00.000-size.jsonl"] = new MockFileData("ancient\n"),
            }
        );
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 10, 0, 0, 0, TimeSpan.Zero)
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
                            MaxMegabytes = 0.00005,
                            MaxDays = null,
                            MaxBackups = 10,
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
        Assert.True(mockFileSystem.FileExists("/logs/data-2025-01-01T00-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T10-00-00.000-size.jsonl"));
    }

    [Fact]
    public void RetentionMaxBackupsAndMaxDaysCombinedTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                ["/logs/data-2026-11-20T10-00-00.000-size.jsonl"] = new MockFileData("expired\n"),
                ["/logs/data-2026-11-27T10-00-00.000-size.jsonl"] = new MockFileData("recent1\n"),
                ["/logs/data-2026-11-28T10-00-00.000-size.jsonl"] = new MockFileData("recent2\n"),
            }
        );
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 10, 0, 0, 0, TimeSpan.Zero)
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
                            MaxMegabytes = 0.00005,
                            MaxDays = 5,
                            MaxBackups = 2,
                        };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act - creates Nov 29 backup; Nov 20 expires by MaxDays, Nov 27 pruned by MaxBackups=2
#pragma warning disable CA1848
            logger.LogInformation("First message");
            logger.LogInformation("Second message");
#pragma warning restore CA1848
        }

        // Assert
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-20T10-00-00.000-size.jsonl"));
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-27T10-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-28T10-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T10-00-00.000-size.jsonl"));
    }

    [Fact]
    public void RetentionMaxBackupsZeroDisablesCountLimitTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var startTime = new DateTimeOffset(2026, 11, 29, 10, 0, 0, 0, TimeSpan.Zero);
        var timeProvider = new MockTimeProvider(startTime);

        using (
            var loggerFactory = LoggerFactory.Create(logging =>
                logging.AddOpenTelemetry(options =>
                {
                    options.AddOtlpFileExporter(configure =>
                    {
                        configure.Path = "/logs/data.jsonl";
                        configure.Rotation = new OtlpFileRotationOptions
                        {
                            MaxMegabytes = 0.00005,
                            MaxBackups = 0,
                        };
                        configure.FileSystem = mockFileSystem;
                        configure.TimeProvider = timeProvider;
                    });
                })
            )
        )
        {
            var logger = loggerFactory.CreateLogger<OtlpFileRotationTests>();

            // Act - 4 writes trigger 3 rotations
            for (var i = 0; i < 4; i++)
            {
                timeProvider.UtcNow = startTime.AddMinutes(i);
#pragma warning disable CA1848
                logger.LogInformation("Message {Index}", i);
#pragma warning restore CA1848
            }
        }

        // Assert - active file + all 3 rotated backups retained
        Assert.Equal(4, mockFileSystem.Directory.GetFiles("/logs").Length);
    }

    [Fact]
    public void RetentionIgnoresUnrelatedFilesInDirectoryTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem(
            new Dictionary<string, MockFileData>
            {
                ["/logs/other.jsonl"] = new MockFileData("other\n"),
                ["/logs/traces-2020-01-01T00-00-00.000-size.jsonl"] = new MockFileData("traces\n"),
                ["/logs/data-not-a-timestamp-size.jsonl"] = new MockFileData("custom\n"),
                ["/logs/data-2020-01-01T00-00-00.000-size.txt"] = new MockFileData("wrongext\n"),
                ["/logs/data-2020-01-01T00-00-00.000-size.jsonl"] = new MockFileData("expired\n"),
            }
        );
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 10, 0, 0, 0, TimeSpan.Zero)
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
                            MaxMegabytes = 0.00005,
                            MaxDays = 1,
                            MaxBackups = 1,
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

        // Assert - only the matching expired backup is deleted; all unrelated files stay
        Assert.False(mockFileSystem.FileExists("/logs/data-2020-01-01T00-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/other.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/traces-2020-01-01T00-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-not-a-timestamp-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2020-01-01T00-00-00.000-size.txt"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T10-00-00.000-size.jsonl"));
    }

    [Fact]
    public void RetentionNegativeMaxBackupsThrowsTest()
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxBackups = -1 },
            FileSystem = mockFileSystem,
        };

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new OtlpFileLogRecordExporter(options));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-0.001)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void RetentionInvalidMaxDaysThrowsTest(double maxDays)
    {
        // Arrange
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxDays = maxDays },
            FileSystem = mockFileSystem,
        };

        // Act & Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => new OtlpFileLogRecordExporter(options));
    }

    [Fact]
    public void RetentionFractionalMaxDaysDeletesExpiredBackupsTest()
    {
        // Arrange - MaxDays = 0.5 (12 hours); 18-hour-old backup expires, 6-hour-old backup stays
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        mockFileSystem.AddFile(
            "/logs/data-2026-11-28T16-00-00.000-size.jsonl",
            new MockFileData("18 hours old\n")
        );
        mockFileSystem.AddFile(
            "/logs/data-2026-11-29T04-00-00.000-size.jsonl",
            new MockFileData("6 hours old\n")
        );

        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 10, 0, 0, 0, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions
            {
                MaxMegabytes = 0.00005,
                MaxBackups = 0,
                MaxDays = 0.5,
            },
            FileSystem = mockFileSystem,
            TimeProvider = timeProvider,
        };

        using var loggerFactory = LoggerFactory.Create(builder =>
        {
            builder.AddOpenTelemetry(otlp =>
            {
                otlp.AddProcessor(
                    new SimpleLogRecordExportProcessor(new OtlpFileLogRecordExporter(options))
                );
            });
        });

        var logger = loggerFactory.CreateLogger("FractionalMaxDaysTest");

        // Act
#pragma warning disable CA1848
        logger.LogInformation("First message");
        logger.LogInformation("Second message triggers rotation");
#pragma warning restore CA1848

        // Assert
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-28T16-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T04-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-29T10-00-00.000-size.jsonl"));
    }

    private static List<string> ReadLines(MockFileSystem fileSystem, string path)
    {
        return fileSystem
            .File.ReadAllText(path)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .ToList();
    }
}
