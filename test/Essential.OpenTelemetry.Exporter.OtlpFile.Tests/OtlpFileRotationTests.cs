using System.Diagnostics;
using System.IO.Abstractions.TestingHelpers;
using System.Text;
using System.Text.Json;
using Essential.OpenTelemetry;
using Microsoft.Extensions.Configuration;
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
    public void RealFileRotationWithSharedWriterTest()
    {
        // Arrange: two outputs address the same file, using different casing on Windows.
        var directory = Directory.CreateTempSubdirectory();
        try
        {
            var path = Path.Combine(directory.FullName, "app.jsonl");
            var alias = Path.Combine(
                directory.FullName,
                ".",
                OperatingSystem.IsWindows() ? "APP.JSONL" : "app.jsonl"
            );
            var first = Encoding.UTF8.GetBytes("{\"id\":1}\n");
            var second = Encoding.UTF8.GetBytes("{\"id\":2}\n");
            using (
                var output = new FileOtlpOutput(
                    new OtlpFileOptions
                    {
                        Path = path,
                        Rotation = new OtlpFileRotationOptions
                        {
                            MaxMegabytes = first.Length / (1024d * 1024d),
                        },
                    }
                )
            )
            using (var shared = new FileOtlpOutput(new OtlpFileOptions { Path = alias }))
            {
                output.Write(first, 0, first.Length);
                // A tailing collector keeps its read handle across the rename.
                using var reader = File.Open(
                    path,
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete
                );

                // Act: use the other output to trigger rotation with the first output's settings.
                shared.Write(second, 0, second.Length);

                // Assert
                using var text = new StreamReader(reader);
                Assert.Equal("{\"id\":1}\n", text.ReadToEnd());
            }
            var backup = Assert.Single(directory.GetFiles("app-*-size.jsonl"));
            Assert.Equal(first, File.ReadAllBytes(backup.FullName));
            Assert.Equal(second, File.ReadAllBytes(path));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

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

    [Fact]
    public void RestartWithExistingActiveFileUnderLimitAppendsAndTracksSizeTest()
    {
        // Arrange - Existing active file has 100 bytes; limit is 1000 bytes (~0.000954 MB)
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var previousLine = "{\"previous\":true}\n";
        mockFileSystem.AddFile("/logs/data.jsonl", new MockFileData(previousLine));

        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 12, 0, 0, 0, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxMegabytes = 1000.0 / (1024.0 * 1024.0) },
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

        var logger = loggerFactory.CreateLogger("RestartUnderLimitTest");

        // Act - First log fits under 1000 bytes and should append without truncating previousLine
#pragma warning disable CA1848
        logger.LogInformation("First message after restart");
#pragma warning restore CA1848

        var linesBeforeRotation = ReadLines(mockFileSystem, "/logs/data.jsonl");
        Assert.Equal(2, linesBeforeRotation.Count);
        Assert.Equal("{\"previous\":true}", linesBeforeRotation[0]);
        Assert.Contains("First message after restart", linesBeforeRotation[1]);

        // Subsequent logs exceed 1000 bytes and rotate the combined file
#pragma warning disable CA1848
        logger.LogInformation(new string('X', 800));
#pragma warning restore CA1848

        // Assert
        var expectedBackup = "/logs/data-2026-11-29T12-00-00.000-size.jsonl";
        Assert.True(mockFileSystem.FileExists(expectedBackup));
        var backupLines = ReadLines(mockFileSystem, expectedBackup);
        Assert.Equal(2, backupLines.Count);
        Assert.Equal("{\"previous\":true}", backupLines[0]);
        Assert.Contains("First message after restart", backupLines[1]);

        var activeLines = ReadLines(mockFileSystem, "/logs/data.jsonl");
        Assert.Single(activeLines);
        Assert.Contains(new string('X', 800), activeLines[0]);
    }

    [Fact]
    public void RestartWithExistingActiveFileOverLimitRotatesOnFirstWriteTest()
    {
        // Arrange - Existing active file is already larger than MaxMegabytes (50 bytes)
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var previousContent = "{\"previous\":\"" + new string('P', 100) + "\"}\n";
        mockFileSystem.AddFile("/logs/data.jsonl", new MockFileData(previousContent));

        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 13, 0, 0, 0, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxMegabytes = 50.0 / (1024.0 * 1024.0) },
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

        var logger = loggerFactory.CreateLogger("RestartOverLimitTest");

        // Act
#pragma warning disable CA1848
        logger.LogInformation("First message after restart");
#pragma warning restore CA1848

        // Assert - Pre-existing content was rotated to backup, not truncated
        var expectedBackup = "/logs/data-2026-11-29T13-00-00.000-size.jsonl";
        Assert.True(mockFileSystem.FileExists(expectedBackup));
        Assert.Equal(previousContent, mockFileSystem.File.ReadAllText(expectedBackup));

        var activeLines = ReadLines(mockFileSystem, "/logs/data.jsonl");
        Assert.Single(activeLines);
        Assert.Contains("First message after restart", activeLines[0]);
    }

    [Fact]
    public void RestartPrunesExpiredBackupsOnStartupTest()
    {
        // Arrange - Pre-existing backups from a previous run; no writes occur after startup
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        mockFileSystem.AddFile(
            "/logs/data-2026-11-20T00-00-00.000-size.jsonl",
            new MockFileData("expired backup\n")
        );
        mockFileSystem.AddFile(
            "/logs/data-2026-11-28T00-00-00.000-size.jsonl",
            new MockFileData("recent backup\n")
        );

        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 0, 0, 0, 0, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxDays = 7, MaxBackups = 10 },
            FileSystem = mockFileSystem,
            TimeProvider = timeProvider,
        };

        // Act - Constructing the exporter opens the writer and prunes expired backups immediately
        using var exporter = new OtlpFileLogRecordExporter(options);

        // Assert
        Assert.False(mockFileSystem.FileExists("/logs/data-2026-11-20T00-00-00.000-size.jsonl"));
        Assert.True(mockFileSystem.FileExists("/logs/data-2026-11-28T00-00-00.000-size.jsonl"));
    }

    [Fact]
    public void SingleRecordLargerThanMaxMegabytesGetsOwnFileTest()
    {
        // Arrange - Limit is 100 bytes, single record is > 1000 bytes
        var mockFileSystem = new MockFileSystem();
        mockFileSystem.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 14, 0, 0, 0, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/data.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxMegabytes = 100.0 / (1024.0 * 1024.0) },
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

        var logger = loggerFactory.CreateLogger("OversizedRecordTest");
        var largeBody = new string('L', 1000);

        // Act
#pragma warning disable CA1848
        logger.LogInformation(largeBody);
        logger.LogInformation("Next record");
#pragma warning restore CA1848

        // Assert - Oversized record got its own file, then rotated when the next record arrived
        var expectedBackup = "/logs/data-2026-11-29T14-00-00.000-size.jsonl";
        Assert.True(mockFileSystem.FileExists(expectedBackup));
        var backupLines = ReadLines(mockFileSystem, expectedBackup);
        Assert.Single(backupLines);
        Assert.Contains(largeBody, backupLines[0]);

        var activeLines = ReadLines(mockFileSystem, "/logs/data.jsonl");
        Assert.Single(activeLines);
        Assert.Contains("Next record", activeLines[0]);
    }

    [Fact]
    public void ConfigurationBindingRotationOptionsTest()
    {
        // Arrange
        const string json = """
            {
              "EmptyRotation": {
                "Path": "output/empty.jsonl",
                "Rotation": {}
              },
              "EnabledOnly": {
                "Path": "output/defaults.jsonl",
                "Rotation": {
                  "Enabled": true
                }
              },
              "FullRotation": {
                "Path": "output/full.jsonl",
                "Rotation": {
                  "MaxMegabytes": 10.5,
                  "MaxDays": 7.5,
                  "MaxBackups": 5,
                  "LocalTime": true
                }
              }
            }
            """;

        using var stream = new MemoryStream(Encoding.UTF8.GetBytes(json));
        var configuration = new ConfigurationBuilder().AddJsonStream(stream).Build();

        // Act
        var emptyOptions = new OtlpFileOptions();
        configuration.GetSection("EmptyRotation").Bind(emptyOptions);

        var enabledOnlyOptions = new OtlpFileOptions();
        configuration.GetSection("EnabledOnly").Bind(enabledOnlyOptions);

        var fullOptions = new OtlpFileOptions();
        configuration.GetSection("FullRotation").Bind(fullOptions);

        // Assert - Empty "Rotation": {} binds to null in Microsoft.Extensions.Configuration
        Assert.Null(emptyOptions.Rotation);

        // "Rotation": { "Enabled": true } enables rotation with defaults
        Assert.NotNull(enabledOnlyOptions.Rotation);
        Assert.True(enabledOnlyOptions.Rotation!.Enabled);
        Assert.Equal(100, enabledOnlyOptions.Rotation.MaxMegabytes);
        Assert.Equal(100, enabledOnlyOptions.Rotation.MaxBackups);
        Assert.Null(enabledOnlyOptions.Rotation.MaxDays);
        Assert.False(enabledOnlyOptions.Rotation.LocalTime);

        // Explicit settings bind with Enabled defaulting to true
        Assert.NotNull(fullOptions.Rotation);
        Assert.True(fullOptions.Rotation!.Enabled);
        Assert.Equal(10.5, fullOptions.Rotation.MaxMegabytes);
        Assert.Equal(7.5, fullOptions.Rotation.MaxDays);
        Assert.Equal(5, fullOptions.Rotation.MaxBackups);
        Assert.True(fullOptions.Rotation.LocalTime);
    }

    private static List<string> ReadLines(MockFileSystem fileSystem, string path)
    {
        return fileSystem
            .File.ReadAllText(path)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .ToList();
    }
}
