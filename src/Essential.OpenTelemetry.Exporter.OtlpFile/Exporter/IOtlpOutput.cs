namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Abstraction for writing serialized OTLP JSONL bytes to an output destination.
/// </summary>
internal interface IOtlpOutput : IDisposable
{
    /// <summary>
    /// Writes a complete serialized OTLP JSONL record to the output destination.
    /// </summary>
    /// <param name="buffer">The buffer containing UTF-8 encoded JSONL bytes.</param>
    /// <param name="offset">The zero-based byte offset in <paramref name="buffer"/> at which to begin copying bytes.</param>
    /// <param name="count">The number of bytes to write.</param>
    void Write(byte[] buffer, int offset, int count);

    /// <summary>
    /// Flushes any buffered data to the underlying output destination.
    /// </summary>
    void Flush();
}
