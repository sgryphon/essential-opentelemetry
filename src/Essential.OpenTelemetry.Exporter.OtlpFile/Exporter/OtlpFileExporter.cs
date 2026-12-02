using System.Globalization;
using OpenTelemetry;
using ProtoCommon = OpenTelemetry.Proto.Common.V1;
using ProtoResource = OpenTelemetry.Proto.Resource.V1;

namespace Essential.OpenTelemetry.Exporter;

/// <summary>
/// Base class for OTLP file exporters.
/// Provides common functionality for exporting OpenTelemetry data in OTLP JSON Protobuf Encoding format.
/// </summary>
/// <typeparam name="T">The type of telemetry data to export.</typeparam>
internal abstract class OtlpFileExporter<T> : BaseExporter<T>
    where T : class
{
    /// <summary>
    /// The number of ticks representing the Unix epoch (January 1, 1970 00:00:00 UTC).
    /// </summary>
#if NETSTANDARD2_1_OR_GREATER
    private static readonly long UnixEpochTicks = DateTimeOffset.UnixEpoch.Ticks;
#else
    private static readonly long UnixEpochTicks = new DateTimeOffset(
        1970,
        1,
        1,
        0,
        0,
        0,
        TimeSpan.Zero
    ).Ticks;
#endif

    private const long NanosecondsPerTick = 1_000_000 / TimeSpan.TicksPerMillisecond;

    private readonly IOtlpOutput output;
    private bool disposed;

    /// <summary>
    /// Gets the configuration options for the exporter.
    /// </summary>
    protected OtlpFileOptions Options { get; private set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="OtlpFileExporter{T}"/> class.
    /// </summary>
    /// <param name="options">Configuration options for the exporter.</param>
    protected OtlpFileExporter(OtlpFileOptions options)
    {
        this.Options = options ?? new OtlpFileOptions();
        this.output = CreateOutput(this.Options);
    }

    private static IOtlpOutput CreateOutput(OtlpFileOptions options)
    {
        if (!string.IsNullOrEmpty(options.Path))
        {
            return new FileOtlpOutput(options);
        }

        return new ConsoleOtlpOutput(options.Console);
    }

    /// <summary>
    /// Serializes an OTLP message into a buffer and writes it to the configured output.
    /// </summary>
    /// <param name="serializeAction">Action that serializes the OTLP message to a stream.</param>
    /// <returns><see cref="ExportResult.Success"/> if written; <see cref="ExportResult.Failure"/> on I/O error.</returns>
    protected ExportResult WriteSerialized(Action<Stream> serializeAction)
    {
        using var buffer = new MemoryStream();
        serializeAction(buffer);
        try
        {
            this.output.Write(buffer.GetBuffer(), 0, (int)buffer.Length);
            return ExportResult.Success;
        }
        catch (IOException)
        {
            return ExportResult.Failure;
        }
        catch (UnauthorizedAccessException)
        {
            return ExportResult.Failure;
        }
    }

    /// <inheritdoc/>
    protected override bool OnForceFlush(int timeoutMilliseconds)
    {
        try
        {
            this.output.Flush();
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <inheritdoc/>
    protected override void Dispose(bool disposing)
    {
        if (!this.disposed)
        {
            if (disposing)
            {
                this.output.Dispose();
            }

            this.disposed = true;
        }

        base.Dispose(disposing);
    }

    /// <summary>
    /// Creates a protobuf Resource message from the OpenTelemetry resource.
    /// </summary>
    /// <returns>A protobuf Resource message containing the resource attributes.</returns>
    protected ProtoResource.Resource CreateProtoResource()
    {
        var protoResource = new ProtoResource.Resource();
        var resource = this.ParentProvider?.GetResource();
        if (resource != null)
        {
            foreach (var attribute in resource.Attributes)
            {
                protoResource.Attributes.Add(CreateKeyValue(attribute.Key, attribute.Value));
            }
        }

        return protoResource;
    }

    /// <summary>
    /// Creates a protobuf KeyValue message from a key and value.
    /// </summary>
    /// <param name="key">The attribute key.</param>
    /// <param name="value">The attribute value.</param>
    /// <returns>A protobuf KeyValue message.</returns>
    protected static ProtoCommon.KeyValue CreateKeyValue(string key, object? value)
    {
        return new ProtoCommon.KeyValue { Key = key, Value = CreateAttributeValue(value) };
    }

    private static ProtoCommon.AnyValue CreateAttributeValue(object? value)
    {
        // Binary attributes have their own OTLP type. Distinguish byte[] from sbyte[],
        // which the CLR also permits casting to byte[].
        if (value is byte[] bytes && value.GetType() == typeof(byte[]))
        {
            return new ProtoCommon.AnyValue
            {
                BytesValue = Google.Protobuf.ByteString.CopyFrom(bytes),
            };
        }

        if (
            value is Array array
            && array
                is string[]
                    or bool[]
                    or sbyte[]
                    or short[]
                    or ushort[]
                    or int[]
                    or uint[]
                    or long[]
                    or ulong[]
                    or float[]
                    or double[]
                    or decimal[]
        )
        {
            var elements = new ProtoCommon.ArrayValue();
            foreach (var element in array)
            {
                elements.Values.Add(CreateScalarValue(element));
            }
            return new ProtoCommon.AnyValue { ArrayValue = elements };
        }

        return CreateScalarValue(value);
    }

    private static ProtoCommon.AnyValue CreateScalarValue(object? value) =>
        value switch
        {
            bool b => new() { BoolValue = b },
            byte or sbyte or short or ushort or int or uint or long => new()
            {
                IntValue = Convert.ToInt64(value, CultureInfo.InvariantCulture),
            },
            float f => new() { DoubleValue = f },
            double d => new() { DoubleValue = d },
            // Use strings to preserve the full range or precision.
            ulong ul => new() { StringValue = ul.ToString(CultureInfo.InvariantCulture) },
            decimal dec => new() { StringValue = dec.ToString(CultureInfo.InvariantCulture) },
            _ => new() { StringValue = value?.ToString() ?? string.Empty },
        };

    /// <summary>
    /// Converts a DateTimeOffset to Unix nanoseconds.
    /// </summary>
    /// <param name="dateTimeOffset">The DateTimeOffset to convert.</param>
    /// <returns>The Unix timestamp in nanoseconds.</returns>
    protected static ulong DateTimeOffsetToUnixNano(DateTimeOffset dateTimeOffset)
    {
        var unixTicks = dateTimeOffset.ToUniversalTime().Ticks - UnixEpochTicks;
        return (ulong)unixTicks * NanosecondsPerTick;
    }
}
