using System.IO.Abstractions;

namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Coordinates synchronized writes to a single file path across one or more exporters.
/// </summary>
internal sealed class SharedFileWriter
{
    private readonly object syncRoot = new();
    private readonly Stream stream;
    private bool disposed;

    /// <summary>
    /// Initializes a new instance of the <see cref="SharedFileWriter"/> class.
    /// </summary>
    /// <param name="fileSystem">The file system abstraction to use.</param>
    /// <param name="fullPath">The normalized full path to the target file.</param>
    /// <param name="append">Whether to append to an existing file or truncate it.</param>
    /// <param name="createDirectory">Whether to create the parent directory if missing.</param>
    public SharedFileWriter(
        IFileSystem fileSystem,
        string fullPath,
        bool append,
        bool createDirectory
    )
    {
        this.FileSystem = fileSystem ?? throw new ArgumentNullException(nameof(fileSystem));
        this.FullPath = fullPath ?? throw new ArgumentNullException(nameof(fullPath));

        if (createDirectory)
        {
            var directory = fileSystem.Path.GetDirectoryName(fullPath);
            if (directory != null && directory.Length > 0)
            {
                fileSystem.Directory.CreateDirectory(directory);
            }
        }

        var fileMode = append ? FileMode.Append : FileMode.Create;
        this.stream = fileSystem.FileStream.New(
            fullPath,
            fileMode,
            FileAccess.Write,
            FileShare.Read | FileShare.Delete
        );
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
    /// Writes a serialized OTLP JSONL record to the file and flushes the stream.
    /// </summary>
    public void Write(byte[] buffer, int offset, int count)
    {
        lock (this.syncRoot)
        {
            if (this.disposed)
            {
                return;
            }

            this.stream.Write(buffer, offset, count);
            this.stream.Flush();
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
}
