namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Output implementation that writes OTLP JSONL records to a file via a shared,
/// path-coordinated <see cref="SharedFileWriter"/>.
/// </summary>
internal sealed class FileOtlpOutput : IOtlpOutput
{
    private SharedFileWriter? writer;

    /// <summary>
    /// Initializes a new instance of the <see cref="FileOtlpOutput"/> class.
    /// </summary>
    /// <param name="options">Configuration options specifying the target file path and behavior.</param>
    public FileOtlpOutput(OtlpFileOptions options)
    {
        if (options == null)
            throw new ArgumentNullException(nameof(options));
        if (string.IsNullOrEmpty(options.Path))
            throw new ArgumentException("File path must be specified.", nameof(options));

        this.writer = SharedFileWriterRegistry.Acquire(
            options.FileSystem,
            options.Path!,
            options.Append,
            options.CreateDirectory
        );
    }

    /// <inheritdoc/>
    public void Write(byte[] buffer, int offset, int count)
    {
        this.writer?.Write(buffer, offset, count);
    }

    /// <inheritdoc/>
    public void Flush()
    {
        this.writer?.Flush();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        var current = Interlocked.Exchange(ref this.writer, null);
        if (current != null)
        {
            SharedFileWriterRegistry.Release(current);
        }
    }
}
