using System.Diagnostics;
using System.IO.Abstractions;
using System.IO.Abstractions.TestingHelpers;
using System.Text;
using OpenTelemetry;
using Xunit;

namespace Essential.OpenTelemetry.Exporter.OtlpFile.Tests;

[Collection("OtlpFileTests")]
public class SharedFileWriterTests
{
    // 100 bytes expressed in megabytes (100 / 1,048,576)
    private const double MaxMegabytesFor100Bytes = 100.0 / (1024.0 * 1024.0);

    [Fact]
    public void RegistryPathCasingTest()
    {
        // Arrange
        var fs = new MockFileSystem();
        var first = SharedFileWriterRegistry.Acquire(
            new OtlpFileOptions { FileSystem = fs, Path = "app.jsonl" }
        );
        SharedFileWriter? second = null;
        try
        {
            // Act
            second = SharedFileWriterRegistry.Acquire(
                new OtlpFileOptions { FileSystem = fs, Path = "APP.JSONL" }
            );

            // Assert
            if (OperatingSystem.IsWindows())
            {
                Assert.Same(first, second);
            }
            else
            {
                Assert.NotSame(first, second);
            }
        }
        finally
        {
            if (second != null)
            {
                SharedFileWriterRegistry.Release(second);
            }
            SharedFileWriterRegistry.Release(first);
        }
    }

    [Fact]
    public void RotateMoveFailureRecoversOnSubsequentOverLimitWriteTest()
    {
        // Arrange
        var fs = new FaultInjectingFileSystem();
        fs.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var rotation = new OtlpFileRotationOptions { MaxMegabytes = MaxMegabytesFor100Bytes };
        var writer = new SharedFileWriter(
            fs,
            "/logs/data.jsonl",
            append: false,
            createDirectory: false,
            rotation,
            timeProvider
        );

        var first = Encoding.UTF8.GetBytes(new string('A', 59) + "\n");
        var second = Encoding.UTF8.GetBytes(new string('B', 59) + "\n");
        var third = Encoding.UTF8.GetBytes(new string('C', 59) + "\n");

        // Act
        writer.Write(first, 0, first.Length);

        fs.FailNextMove = true;
        Assert.Throws<IOException>(() => writer.Write(second, 0, second.Length));

        // Flush while stream is closed after failed rotation should not throw
        writer.Flush();

        // Recovery on next over-limit write retries rotation
        writer.Write(third, 0, third.Length);
        writer.DisposeStream();

        // Assert
        var expectedRotatedPath = "/logs/data-2026-11-29T05-02-14.173-size.jsonl";
        Assert.True(fs.FileExists(expectedRotatedPath));
        Assert.True(fs.FileExists("/logs/data.jsonl"));
        Assert.Equal(new string('A', 59) + "\n", fs.File.ReadAllText(expectedRotatedPath));
        Assert.Equal(new string('C', 59) + "\n", fs.File.ReadAllText("/logs/data.jsonl"));
    }

    [Fact]
    public void RotateMoveFailureAppendsWithoutTruncationOnSmallerWriteTest()
    {
        // Arrange
        var fs = new FaultInjectingFileSystem();
        fs.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var rotation = new OtlpFileRotationOptions { MaxMegabytes = MaxMegabytesFor100Bytes };
        var writer = new SharedFileWriter(
            fs,
            "/logs/data.jsonl",
            append: false,
            createDirectory: false,
            rotation,
            timeProvider
        );

        var first = Encoding.UTF8.GetBytes(new string('A', 59) + "\n"); // 60 bytes
        var failingLarge = Encoding.UTF8.GetBytes(new string('B', 59) + "\n"); // 60 bytes -> triggers rotate
        var smaller = Encoding.UTF8.GetBytes(new string('C', 19) + "\n"); // 20 bytes -> 60 + 20 <= 100
        var nextTrigger = Encoding.UTF8.GetBytes(new string('D', 29) + "\n"); // 30 bytes -> 80 + 30 > 100

        // Act
        writer.Write(first, 0, first.Length);

        fs.FailNextMove = true;
        Assert.Throws<IOException>(() => writer.Write(failingLarge, 0, failingLarge.Length));

        // Smaller write fits under maxBytes: should reopen in append mode without truncating first
        writer.Write(smaller, 0, smaller.Length);

        // Next write exceeds maxBytes because currentBytes tracked both first (60) and smaller (20)
        writer.Write(nextTrigger, 0, nextTrigger.Length);
        writer.DisposeStream();

        // Assert
        var expectedRotatedPath = "/logs/data-2026-11-29T05-02-14.173-size.jsonl";
        Assert.True(fs.FileExists(expectedRotatedPath));
        Assert.True(fs.FileExists("/logs/data.jsonl"));
        Assert.Equal(
            new string('A', 59) + "\n" + new string('C', 19) + "\n",
            fs.File.ReadAllText(expectedRotatedPath)
        );
        Assert.Equal(new string('D', 29) + "\n", fs.File.ReadAllText("/logs/data.jsonl"));
    }

    [Fact]
    public void RotateOpenFailureAfterMoveRecoversOnNextWriteTest()
    {
        // Arrange
        var fs = new FaultInjectingFileSystem();
        fs.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var rotation = new OtlpFileRotationOptions { MaxMegabytes = MaxMegabytesFor100Bytes };
        var writer = new SharedFileWriter(
            fs,
            "/logs/data.jsonl",
            append: false,
            createDirectory: false,
            rotation,
            timeProvider
        );

        var first = Encoding.UTF8.GetBytes(new string('A', 59) + "\n");
        var second = Encoding.UTF8.GetBytes(new string('B', 59) + "\n");
        var third = Encoding.UTF8.GetBytes(new string('C', 59) + "\n");

        // Act
        writer.Write(first, 0, first.Length);

        fs.FailNextFileStreamNew = true;
        Assert.Throws<IOException>(() => writer.Write(second, 0, second.Length));

        // Flush while stream is null after failed reopen should not throw
        writer.Flush();

        // Next write should open active file and write without rotating again
        writer.Write(third, 0, third.Length);
        writer.DisposeStream();

        // Assert
        var files = fs.Directory.GetFiles("/logs");
        Assert.Equal(2, files.Length);

        var expectedRotatedPath = "/logs/data-2026-11-29T05-02-14.173-size.jsonl";
        Assert.True(fs.FileExists(expectedRotatedPath));
        Assert.True(fs.FileExists("/logs/data.jsonl"));
        Assert.Equal(new string('A', 59) + "\n", fs.File.ReadAllText(expectedRotatedPath));
        Assert.Equal(new string('C', 59) + "\n", fs.File.ReadAllText("/logs/data.jsonl"));
    }

    [Fact]
    public void RotateFailureFollowedByDisposeDoesNotThrowTest()
    {
        // Arrange
        var fs = new FaultInjectingFileSystem();
        fs.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var rotation = new OtlpFileRotationOptions { MaxMegabytes = MaxMegabytesFor100Bytes };
        var writer = new SharedFileWriter(
            fs,
            "/logs/data.jsonl",
            append: false,
            createDirectory: false,
            rotation,
            timeProvider
        );

        var first = Encoding.UTF8.GetBytes(new string('A', 59) + "\n");
        var second = Encoding.UTF8.GetBytes(new string('B', 59) + "\n");

        // Act
        writer.Write(first, 0, first.Length);
        fs.FailNextMove = true;
        Assert.Throws<IOException>(() => writer.Write(second, 0, second.Length));

        // Assert - DisposeStream should not throw ObjectDisposedException
        writer.DisposeStream();
        Assert.Equal(new string('A', 59) + "\n", fs.File.ReadAllText("/logs/data.jsonl"));
    }

    [Fact]
    public void ExporterReturnsFailureOnRotateMoveIoExceptionTest()
    {
        // Arrange
        var fs = new FaultInjectingFileSystem();
        fs.AddDirectory("/logs");
        var timeProvider = new MockTimeProvider(
            new DateTimeOffset(2026, 11, 29, 5, 2, 14, 173, TimeSpan.Zero)
        );
        var options = new OtlpFileOptions
        {
            Path = "/logs/traces.jsonl",
            Rotation = new OtlpFileRotationOptions { MaxMegabytes = MaxMegabytesFor100Bytes },
            FileSystem = fs,
            TimeProvider = timeProvider,
        };

        using var exporter = new OtlpFileActivityExporter(options);
        using var activity1 = new Activity("span-1").Start();
        using var activity2 = new Activity("span-2").Start();
        using var activity3 = new Activity("span-3").Start();

        // Act
        var firstResult = exporter.Export(new Batch<Activity>(new[] { activity1 }, 1));

        fs.FailNextMove = true;
        var failedResult = exporter.Export(new Batch<Activity>(new[] { activity2 }, 1));

        var recoveredResult = exporter.Export(new Batch<Activity>(new[] { activity3 }, 1));

        // Assert
        Assert.Equal(ExportResult.Success, firstResult);
        Assert.Equal(ExportResult.Failure, failedResult);
        Assert.Equal(ExportResult.Success, recoveredResult);

        var expectedRotatedPath = "/logs/traces-2026-11-29T05-02-14.173-size.jsonl";
        Assert.True(fs.FileExists(expectedRotatedPath));
        Assert.Contains("span-1", fs.File.ReadAllText(expectedRotatedPath));
        Assert.Contains("span-3", fs.File.ReadAllText("/logs/traces.jsonl"));
    }

    private sealed class FaultInjectingFileSystem : MockFileSystem
    {
        private readonly FaultInjectingFile file;
        private readonly FaultInjectingFileStreamFactory fileStream;

        public FaultInjectingFileSystem()
        {
            this.file = new FaultInjectingFile(this);
            this.fileStream = new FaultInjectingFileStreamFactory(this);
        }

        public bool FailNextMove { get; set; }

        public bool FailNextFileStreamNew { get; set; }

        public override IFile File => this.file;

        public override IFileStreamFactory FileStream => this.fileStream;

        private sealed class FaultInjectingFile : MockFile
        {
            private readonly FaultInjectingFileSystem owner;

            public FaultInjectingFile(FaultInjectingFileSystem owner)
                : base(owner)
            {
                this.owner = owner;
            }

            public override void Move(string sourceFileName, string destFileName)
            {
                if (this.owner.FailNextMove)
                {
                    this.owner.FailNextMove = false;
                    throw new IOException("Simulated transient file lock during rotation move.");
                }

                base.Move(sourceFileName, destFileName);
            }
        }

        private sealed class FaultInjectingFileStreamFactory
            : MockFileStreamFactory,
                IFileStreamFactory
        {
            private readonly FaultInjectingFileSystem owner;

            public FaultInjectingFileStreamFactory(FaultInjectingFileSystem owner)
                : base(owner)
            {
                this.owner = owner;
            }

            FileSystemStream IFileStreamFactory.New(
                string path,
                FileMode mode,
                FileAccess access,
                FileShare share
            )
            {
                if (this.owner.FailNextFileStreamNew)
                {
                    this.owner.FailNextFileStreamNew = false;
                    throw new IOException("Simulated transient open error after rotation.");
                }

                return base.New(path, mode, access, share);
            }
        }
    }
}
