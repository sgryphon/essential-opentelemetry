using Essential.System;

namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Output implementation that writes OTLP JSONL records to standard output (console).
/// </summary>
internal sealed class ConsoleOtlpOutput : IOtlpOutput
{
    private readonly IConsole console;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConsoleOtlpOutput"/> class.
    /// </summary>
    /// <param name="console">The console abstraction to write to.</param>
    public ConsoleOtlpOutput(IConsole console)
    {
        this.console = console ?? throw new ArgumentNullException(nameof(console));
    }

    /// <inheritdoc/>
    public void Write(byte[] buffer, int offset, int count)
    {
        lock (this.console.SyncRoot)
        {
            var stream = this.console.OpenStandardOutput();
            stream.Write(buffer, offset, count);
            stream.Flush();
        }
    }

    /// <inheritdoc/>
    public void Flush()
    {
        lock (this.console.SyncRoot)
        {
            var stream = this.console.OpenStandardOutput();
            stream.Flush();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        // Standard output stream is owned by the process and should not be disposed.
    }
}
