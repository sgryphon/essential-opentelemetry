using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Essential.OpenTelemetry;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

using var startupSource = new ActivitySource("WebConsole");
var builder = WebApplication.CreateBuilder(args);

// Clear default logging
builder.Logging.ClearProviders();

// Add OpenTelemetry with Colored Console exporter
builder
    .Services.AddOpenTelemetry()
    .WithLogging(logging =>
    {
        logging.AddColoredConsoleExporter();
    })
    .WithTracing(tracing =>
    {
        // ASP.NET Core instrumentation creates spans for HTTP requests
        tracing
            .AddAspNetCoreInstrumentation()
            .AddSource(startupSource.Name)
            .AddColoredConsoleExporter();
    })
    .WithMetrics(metrics =>
    {
        // Collect metrics from ASP.NET Core
        metrics
            .AddAspNetCoreInstrumentation()
            // Keep instruments that start with "http.server.request", and drop others
            .AddView(instrument =>
                instrument.Name.StartsWith("http.server.request", StringComparison.Ordinal)
                    ? null
                    : MetricStreamConfiguration.Drop
            )
            .AddColoredConsoleExporter(exportIntervalMilliseconds: 60_000);
    });

var app = builder.Build();

app.MapGet("/", () => "Hello World!");

await app.StartAsync();

using (var checks = startupSource.StartActivity("Startup checks"))
{
    await Task.Delay(500);
    app.Logger.CacheEndpointMissing();
    app.Logger.EmailApiKeyMissing();
}

await app.WaitForShutdownAsync();

// Source-generated log methods
internal static partial class LoggerExtensions
{
    [LoggerMessage(
        Level = LogLevel.Warning,
        EventId = 4001,
        Message = "No cache endpoint configured"
    )]
    public static partial void CacheEndpointMissing(this ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Error,
        EventId = 5001,
        Message = "Missing email API key; email sending will be disabled"
    )]
    public static partial void EmailApiKeyMissing(this ILogger logger);
}
