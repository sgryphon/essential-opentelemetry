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

        ValidateOptions(options);

        this.writer = SharedFileWriterRegistry.Acquire(options);
    }

    private static void ValidateOptions(OtlpFileOptions options)
    {
        if (options.Rotation != null && options.Rotation.Enabled)
        {
            if (options.Append)
            {
                throw new ArgumentException(
                    "Append cannot be enabled when file rotation is enabled.",
                    nameof(options)
                );
            }

            if (
                !double.IsFinite(options.Rotation.MaxMegabytes)
                || options.Rotation.MaxMegabytes <= 0
                || options.Rotation.MaxMegabytes >= OtlpFileRotationOptions.MaxMegabytesUpperBound
            )
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    options.Rotation.MaxMegabytes,
                    "Rotation MaxMegabytes must be a finite number greater than zero."
                );
            }

            if (options.Rotation.MaxBackups < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    options.Rotation.MaxBackups,
                    "Rotation MaxBackups must not be negative."
                );
            }

            if (
                options.Rotation.MaxDays.HasValue
                && (
                    !double.IsFinite(options.Rotation.MaxDays.Value)
                    || options.Rotation.MaxDays.Value < 0
                )
            )
            {
                throw new ArgumentOutOfRangeException(
                    nameof(options),
                    options.Rotation.MaxDays.Value,
                    "Rotation MaxDays must be a finite non-negative number."
                );
            }
        }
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
