using Essential.System;

namespace Essential.OpenTelemetry;

/// <summary>
/// Options for the OTLP file exporter.
/// </summary>
public class OtlpFileOptions
{
    // By default use a shared system console, so that exporters can synchronise on the same lock
    private static readonly SystemConsole sharedSystemConsole = new();

    /// <summary>
    /// Gets or sets the output to use for writing. Defaults to SystemConsole (stdout).
    /// </summary>
    internal IConsole Console { get; set; } = sharedSystemConsole;

    /// <summary>
    /// Creates a shallow copy of the options so per-exporter configuration callbacks
    /// do not mutate shared options instances.
    /// </summary>
    internal OtlpFileOptions Clone()
    {
        return new OtlpFileOptions { Console = this.Console };
    }
}
