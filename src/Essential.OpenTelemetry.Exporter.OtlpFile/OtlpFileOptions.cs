using System.IO.Abstractions;
using Essential.System;

namespace Essential.OpenTelemetry;

/// <summary>
/// Options for the OTLP file exporter.
/// </summary>
public class OtlpFileOptions
{
    // By default use a shared system console, so that exporters can synchronise on the same lock
    private static readonly SystemConsole sharedSystemConsole = new();

    // By default use a shared file system, so that exporters targeting the same path share a writer
    private static readonly FileSystem sharedFileSystem = new();

    /// <summary>
    /// Gets or sets the path to the output file.
    /// When <c>null</c> or empty, telemetry is written to standard output (console).
    /// </summary>
    public string? Path { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to append to an existing file (<c>true</c>)
    /// or truncate it on open (<c>false</c>). Defaults to <c>false</c>.
    /// </summary>
    public bool Append { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether to create the parent directory of <see cref="Path"/>
    /// if it does not exist. Defaults to <c>false</c>.
    /// </summary>
    public bool CreateDirectory { get; set; }

    /// <summary>
    /// Gets or sets optional file rotation settings.
    /// Rotation is active only when this property is non-null and <see cref="OtlpFileRotationOptions.Enabled"/> is <c>true</c>.
    /// </summary>
    /// <remarks>
    /// When multiple exporters share the same <see cref="Path"/>, they share a single underlying writer whose
    /// rotation settings are determined by the first exporter initialized for that path. Configure matching
    /// rotation settings across all exporters targeting the same path (for example, via shared
    /// <c>Configure&lt;OtlpFileOptions&gt;</c>).
    /// </remarks>
    public OtlpFileRotationOptions? Rotation { get; set; }

    /// <summary>
    /// Gets or sets the output to use for writing. Defaults to SystemConsole (stdout).
    /// </summary>
    internal IConsole Console { get; set; } = sharedSystemConsole;

    /// <summary>
    /// Gets or sets the file system abstraction used for file output.
    /// </summary>
    internal IFileSystem FileSystem { get; set; } = sharedFileSystem;

    /// <summary>
    /// Gets or sets the time provider used for rotation timestamps.
    /// </summary>
    internal TimeProvider TimeProvider { get; set; } = TimeProvider.System;

    /// <summary>
    /// Creates a shallow copy of the options so per-exporter configuration callbacks
    /// do not mutate shared options instances.
    /// </summary>
    internal OtlpFileOptions Clone()
    {
        return new OtlpFileOptions
        {
            Path = this.Path,
            Append = this.Append,
            CreateDirectory = this.CreateDirectory,
            Rotation = this.Rotation?.Clone(),
            Console = this.Console,
            FileSystem = this.FileSystem,
            TimeProvider = this.TimeProvider,
        };
    }
}
