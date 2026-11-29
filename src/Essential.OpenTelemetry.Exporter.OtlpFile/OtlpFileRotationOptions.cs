namespace Essential.OpenTelemetry;

/// <summary>
/// Rotation options for the OTLP file exporter, aligned with the OpenTelemetry Collector file exporter.
/// </summary>
public class OtlpFileRotationOptions
{
    private const long BytesPerMegabyte = 1024L * 1024L;

    /// <summary>
    /// Gets or sets a value indicating whether file rotation is enabled.
    /// Defaults to <c>true</c>.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Gets or sets the maximum size in megabytes of the telemetry file before it is rotated.
    /// Defaults to 100.
    /// </summary>
    public int MaxMegabytes { get; set; } = 100;

    /// <summary>
    /// Gets or sets the maximum number of days to retain rotated telemetry files based on the
    /// timestamp encoded in their filename. <c>null</c> or <c>0</c> means unlimited.
    /// Defaults to <c>null</c>.
    /// </summary>
    public int? MaxDays { get; set; }

    /// <summary>
    /// Gets or sets the maximum number of rotated telemetry backup files to retain.
    /// <c>0</c> means unlimited. Defaults to 100.
    /// </summary>
    public int MaxBackups { get; set; } = 100;

    /// <summary>
    /// Gets or sets a value indicating whether timestamps in rotated backup filenames
    /// use the host's local time (<c>true</c>) or UTC (<c>false</c>). Defaults to <c>false</c>.
    /// </summary>
    public bool LocalTime { get; set; }

    /// <summary>
    /// Optional byte-level override for <see cref="MaxMegabytes"/> used in unit tests.
    /// </summary>
    internal long? MaxBytesOverride { get; set; }

    /// <summary>
    /// Gets the effective maximum file size in bytes.
    /// </summary>
    internal long MaxBytes => this.MaxBytesOverride ?? (this.MaxMegabytes * BytesPerMegabyte);

    /// <summary>
    /// Creates a shallow copy of the rotation options.
    /// </summary>
    internal OtlpFileRotationOptions Clone()
    {
        return new OtlpFileRotationOptions
        {
            Enabled = this.Enabled,
            MaxMegabytes = this.MaxMegabytes,
            MaxDays = this.MaxDays,
            MaxBackups = this.MaxBackups,
            LocalTime = this.LocalTime,
            MaxBytesOverride = this.MaxBytesOverride,
        };
    }
}
