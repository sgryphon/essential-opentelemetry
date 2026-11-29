using System.Globalization;
using System.IO.Abstractions;

namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Coordinates synchronized writes and optional size-based rotation to a single file path
/// across one or more exporters.
/// </summary>
internal sealed class SharedFileWriter
{
    private const string TimestampFormat = "yyyy-MM-ddTHH-mm-ss.fff";
    private const string RotationReasonSuffix = "-size";

    private readonly object syncRoot = new();
    private readonly long? maxBytes;
    private readonly int maxBackups;
    private readonly double? maxDays;
    private readonly bool localTime;
    private readonly TimeProvider timeProvider;
    private Stream? stream;
    private long currentBytes;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SharedFileWriter"/> class.
    /// </summary>
    /// <param name="fileSystem">The file system abstraction to use.</param>
    /// <param name="fullPath">The normalized full path to the target file.</param>
    /// <param name="append">Whether to append to an existing file or truncate it.</param>
    /// <param name="createDirectory">Whether to create the parent directory if missing.</param>
    /// <param name="rotation">Optional rotation settings.</param>
    /// <param name="timeProvider">Time provider for rotation timestamps.</param>
    public SharedFileWriter(
        IFileSystem fileSystem,
        string fullPath,
        bool append,
        bool createDirectory,
        OtlpFileRotationOptions? rotation,
        TimeProvider timeProvider
    )
    {
        this.FileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
        this.FullPath = fullPath ?? throw new ArgumentNullException(nameof(fullPath));
        this.timeProvider = timeProvider ?? throw new ArgumentNullException(nameof(timeProvider));

        if (rotation != null && rotation.Enabled)
        {
            this.maxBytes = rotation.MaxBytes;
            this.maxBackups = rotation.MaxBackups;
            this.maxDays = rotation.MaxDays;
            this.localTime = rotation.LocalTime;
        }

        if (createDirectory)
        {
            var directory = fileSystem.Path.GetDirectoryName(fullPath);
            if (directory != null && directory.Length > 0)
            {
                fileSystem.Directory.CreateDirectory(directory);
            }
        }

        var openAppend = append || this.maxBytes.HasValue;
        this.stream = OpenStream(fileSystem, fullPath, openAppend);
        this.currentBytes = this.stream.Length;

        if (this.maxBytes.HasValue)
        {
            CleanupBackups(GetNow());
        }
    }

    /// <summary>
    /// Gets the file system instance associated with this writer.
    /// </summary>
    internal IFileSystem FileSystem { get; }

    /// <summary>
    /// Gets the normalized full path associated with this writer.
    /// </summary>
    internal string FullPath { get; }

    /// <summary>
    /// Gets or sets the reference count managed by <see cref="SharedFileWriterRegistry"/>.
    /// </summary>
    internal int RefCount { get; set; }

    /// <summary>
    /// Writes a serialized OTLP JSONL record to the file, rotating first if configured and needed.
    /// </summary>
    public void Write(byte[] buffer, int offset, int count)
    {
        lock (this.syncRoot)
        {
            if (this.disposed)
            {
                return;
            }

            if (
                this.maxBytes.HasValue
                && this.currentBytes > 0
                && this.currentBytes + count > this.maxBytes.Value
            )
            {
                Rotate();
            }

            this.stream ??= OpenStream(this.FileSystem, this.FullPath, append: true);
            this.stream.Write(buffer, offset, count);
            this.stream.Flush();
            this.currentBytes += count;
        }
    }

    /// <summary>
    /// Flushes the underlying file stream.
    /// </summary>
    public void Flush()
    {
        lock (this.syncRoot)
        {
            if (this.disposed)
            {
                return;
            }

            this.stream?.Flush();
        }
    }

    /// <summary>
    /// Disposes the underlying file stream. Called by <see cref="SharedFileWriterRegistry"/>
    /// when the last reference is released.
    /// </summary>
    internal void DisposeStream()
    {
        lock (this.syncRoot)
        {
            if (this.disposed)
            {
                return;
            }

            this.disposed = true;
            if (this.stream != null)
            {
                try
                {
                    this.stream.Flush();
                }
                finally
                {
                    this.stream.Dispose();
                    this.stream = null;
                }
            }
        }
    }

    private static Stream OpenStream(IFileSystem fileSystem, string fullPath, bool append)
    {
        var fileMode = append ? FileMode.Append : FileMode.Create;
        return fileSystem.FileStream.New(
            fullPath,
            fileMode,
            FileAccess.Write,
            FileShare.Read | FileShare.Delete
        );
    }

    private void Rotate()
    {
        // Called inside lock(this.syncRoot)
        if (this.stream != null)
        {
            try
            {
                this.stream.Flush();
            }
            finally
            {
                this.stream.Dispose();
                this.stream = null;
            }
        }

        var now = GetNow();
        var rotatedPath = GetRotatedFilePath(now);
        this.FileSystem.File.Move(this.FullPath, rotatedPath);
        this.currentBytes = 0;

        this.stream = OpenStream(this.FileSystem, this.FullPath, append: false);

        CleanupBackups(now);
    }

    private string GetRotatedFilePath(DateTimeOffset now)
    {
        var formattedTimestamp = now.ToString(TimestampFormat, CultureInfo.InvariantCulture);

        var directory = this.FileSystem.Path.GetDirectoryName(this.FullPath);
        var nameWithoutExtension = this.FileSystem.Path.GetFileNameWithoutExtension(this.FullPath);
        var extension = this.FileSystem.Path.GetExtension(this.FullPath);

        var baseName = $"{nameWithoutExtension}-{formattedTimestamp}{RotationReasonSuffix}";
        var candidate = BuildPath(directory, $"{baseName}{extension}");

        var suffix = 1;
        while (this.FileSystem.File.Exists(candidate))
        {
            candidate = BuildPath(
                directory,
                $"{baseName}-{suffix.ToString(CultureInfo.InvariantCulture)}{extension}"
            );
            suffix++;
        }

        return candidate;
    }

    private void CleanupBackups(DateTimeOffset now)
    {
        var enforceMaxDays = this.maxDays.HasValue && this.maxDays.Value > 0;
        var enforceMaxBackups = this.maxBackups > 0;

        if (!enforceMaxDays && !enforceMaxBackups)
        {
            return;
        }

        var directory = this.FileSystem.Path.GetDirectoryName(this.FullPath);
        if (directory == null || directory.Length == 0)
        {
            directory = ".";
        }

        if (!this.FileSystem.Directory.Exists(directory))
        {
            return;
        }

        var nameWithoutExtension = this.FileSystem.Path.GetFileNameWithoutExtension(this.FullPath);
        var extension = this.FileSystem.Path.GetExtension(this.FullPath);
        var prefix = $"{nameWithoutExtension}-";

        var backups = new List<(string Path, DateTime Timestamp, int Suffix)>();

        foreach (var filePath in this.FileSystem.Directory.GetFiles(directory))
        {
            var fileName = this.FileSystem.Path.GetFileName(filePath);
            if (
                TryParseBackupFileName(
                    fileName,
                    prefix,
                    extension,
                    out var timestamp,
                    out var suffix
                )
            )
            {
                backups.Add((filePath, timestamp, suffix));
            }
        }

        if (backups.Count == 0)
        {
            return;
        }

        backups.Sort(
            static (a, b) =>
            {
                var timeComparison = b.Timestamp.CompareTo(a.Timestamp);
                return timeComparison != 0 ? timeComparison : b.Suffix.CompareTo(a.Suffix);
            }
        );

        var cutoff =
            enforceMaxDays && this.maxDays!.Value < (now.DateTime - DateTime.MinValue).TotalDays
                ? now.DateTime.AddDays(-this.maxDays.Value)
                : DateTime.MinValue;
        var retainedCount = 0;

        foreach (var backup in backups)
        {
            var expired = enforceMaxDays && backup.Timestamp < cutoff;
            var exceedsCount = enforceMaxBackups && retainedCount >= this.maxBackups;

            if (expired || exceedsCount)
            {
                try
                {
                    this.FileSystem.File.Delete(backup.Path);
                }
                catch (IOException)
                {
                    // Ignore transient file lock errors during best-effort backup pruning
                }
                catch (UnauthorizedAccessException)
                {
                    // Ignore permission errors during best-effort backup pruning
                }
            }
            else
            {
                retainedCount++;
            }
        }
    }

    private static bool TryParseBackupFileName(
        string fileName,
        string prefix,
        string extension,
        out DateTime timestamp,
        out int suffix
    )
    {
        timestamp = default;
        suffix = 0;

        if (
            !fileName.StartsWith(prefix, StringComparison.Ordinal)
            || !fileName.EndsWith(extension, StringComparison.Ordinal)
        )
        {
            return false;
        }

        var middleLength = fileName.Length - prefix.Length - extension.Length;
        var minLength = TimestampFormat.Length + RotationReasonSuffix.Length;
        if (middleLength < minLength)
        {
            return false;
        }

        var middle = fileName.Substring(prefix.Length, middleLength);
        var timestampPart = middle.Substring(0, TimestampFormat.Length);
        var remainder = middle.Substring(TimestampFormat.Length);

        if (remainder == RotationReasonSuffix)
        {
            suffix = 0;
        }
        else if (
            remainder.StartsWith(RotationReasonSuffix + "-", StringComparison.Ordinal)
            && int.TryParse(
                remainder.Substring(RotationReasonSuffix.Length + 1),
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out suffix
            )
            && suffix > 0
        )
        {
            // Valid disambiguated backup suffix
        }
        else
        {
            return false;
        }

        return DateTime.TryParseExact(
            timestampPart,
            TimestampFormat,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out timestamp
        );
    }

    private DateTimeOffset GetNow() =>
        this.localTime ? this.timeProvider.GetLocalNow() : this.timeProvider.GetUtcNow();

    private string BuildPath(string? directory, string fileName)
    {
        return directory != null && directory.Length > 0
            ? this.FileSystem.Path.Combine(directory, fileName)
            : fileName;
    }
}
