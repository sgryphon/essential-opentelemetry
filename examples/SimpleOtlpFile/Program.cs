// Simple OpenTelemetry OTLP file output example (multi-targeting net10.0, net9.0, net8.0)
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Essential.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

#if NET10_0
const string ServiceName = "SimpleOtlpFile-Net10";
const string FrameworkVersion = ".NET 10.0";
#elif NET9_0
const string ServiceName = "SimpleOtlpFile-Net9";
const string FrameworkVersion = ".NET 9.0";
#elif NET8_0
const string ServiceName = "SimpleOtlpFile-Net8";
const string FrameworkVersion = ".NET 8.0";
#else
const string ServiceName = "SimpleOtlpFile";
const string FrameworkVersion = "Unknown";
#endif

var activitySource = new ActivitySource(ServiceName);
var meter = new Meter(ServiceName);

var builder = Host.CreateApplicationBuilder(
    new HostApplicationBuilderSettings { Args = args, ContentRootPath = AppContext.BaseDirectory }
);
builder.Logging.ClearProviders();

// Bind named OtlpFileOptions sections from appsettings.json
builder.Services.Configure<OtlpFileOptions>(
    "logs",
    builder.Configuration.GetSection("OtlpFile:Logs")
);
builder.Services.Configure<OtlpFileOptions>(
    "traces",
    builder.Configuration.GetSection("OtlpFile:Traces")
);
builder.Services.Configure<OtlpFileOptions>(
    "metrics",
    builder.Configuration.GetSection("OtlpFile:Metrics")
);

builder
    .Services.AddOpenTelemetry()
    .WithLogging(logging =>
    {
        logging.AddOtlpFileExporter("logs");
    })
    .WithTracing(tracing =>
    {
        tracing.AddSource(ServiceName).AddOtlpFileExporter("traces");
    })
    .WithMetrics(metrics =>
    {
        metrics.AddMeter(ServiceName).AddOtlpFileExporter("metrics");
    });
using var host = builder.Build();

var logger = host.Services.GetRequiredService<ILogger<Program>>();
var tracerProvider = host.Services.GetRequiredService<TracerProvider>();
var meterProvider = host.Services.GetRequiredService<MeterProvider>();

// Create a simple counter metric
var requestCounter = meter.CreateCounter<int>("requests", "count", "Number of requests");

Console.WriteLine($"Running on {FrameworkVersion} - writing OTLP JSONL to output/*.jsonl");
Console.WriteLine(
    "Run for 5-10 seconds to test file rotation (rotates ~1 file/sec, max 5 backups). Press Ctrl+C to exit."
);

using var cts = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cts.Cancel();
};

var iteration = 0;
while (!cts.IsCancellationRequested)
{
    iteration++;

    // Create a simple activity (span)
    using (var activity = activitySource.StartActivity("SampleOperation"))
    {
        logger.HelloWorld(FrameworkVersion, iteration);
        requestCounter.Add(1);
    }

    meterProvider.ForceFlush();

    try
    {
        await Task.Delay(TimeSpan.FromSeconds(1), cts.Token);
    }
    catch (OperationCanceledException)
    {
        break;
    }
}

// Force flush to ensure all telemetry is exported before exit
meterProvider.ForceFlush();
tracerProvider.ForceFlush();

// Source-generated log methods
internal static partial class LoggerExtensions
{
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Hello world from {FrameworkVersion} (iteration {Iteration})"
    )]
    public static partial void HelloWorld(
        this ILogger logger,
        string frameworkVersion,
        int iteration
    );
}
