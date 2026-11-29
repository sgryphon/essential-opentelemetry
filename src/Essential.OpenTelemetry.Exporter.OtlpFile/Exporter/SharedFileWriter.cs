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

    private readonly object syncRoot = new();
    private readonly long? maxBytes;
    private readonly bool localTime;
    private readonly TimeProvider timeProvider;
    private Stream stream;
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

        this.stream = OpenStream(fileSystem, fullPath, append);
        this.currentBytes = 0;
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

            this.stream.Flush();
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
            try
            {
                this.stream.Flush();
            }
            finally
            {
                this.stream.Dispose();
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
        this.stream.Flush();
        this.stream.Dispose();

        var rotatedPath = GetRotatedFilePath();
        this.FileSystem.File.Move(this.FullPath, rotatedPath);

        this.stream = OpenStream(this.FileSystem, this.FullPath, append: false);
        this.currentBytes = 0;
    }

    private string GetRotatedFilePath()
    {
        var timestamp = this.localTime
            ? this.timeProvider.GetLocalNow()
            : this.timeProvider.GetUtcNow();
        var formattedTimestamp = timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture);

        var directory = this.FileSystem.Path.GetDirectoryName(this.FullPath);
        var nameWithoutExtension = this.FileSystem.Path.GetFileNameWithoutExtension(this.FullPath);
        var extension = this.FileSystem.Path.GetExtension(this.FullPath);

        var baseName = $"{nameWithoutExtension}-{formattedTimestamp}-size";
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

    private string BuildPath(string? directory, string fileName)
    {
        return directory != null && directory.Length > 0
            ? this.FileSystem.Path.Combine(directory, fileName)
            : fileName;
    }
}
