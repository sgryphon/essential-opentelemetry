# Essential .NET OpenTelemetry OTLP File Exporter

OTLP File exporter for OpenTelemetry .NET that outputs OpenTelemetry signals to files or stdout (console) in JSONL format compatible with the [OpenTelemetry Protocol File Exporter specification](https://github.com/open-telemetry/opentelemetry-specification/blob/main/specification/protocol/file-exporter.md) and the OpenTelemetry Collector JSON File Receiver.

This exporter is part of the [Essential .NET OpenTelemetry](https://github.com/sgryphon/essential-opentelemetry) project, which provides guidance, additional exporters, and extensions for .NET OpenTelemetry implementations.

## Features

- Outputs logs, traces, and metrics in OTLP protobuf JSON format (one JSON object per line)
- Writes to stdout by default (ideal for container/pod log scraping), or to configured file paths (per signal or shared)
- Size-based file rotation with `MaxMegabytes`, `MaxBackups`, `MaxDays`, and `LocalTime`
- Compatible with OpenTelemetry Collector file exporter/receiver
- Supports structured logging with semantic attributes

## Installation

Install the required NuGet packages via `dotnet` or another package manager:

```powershell
dotnet add package OpenTelemetry.Extensions.Hosting
dotnet add package Essential.OpenTelemetry.Exporter.OtlpFile
```

## Getting started

For a standard .NET host application, add the following using statements:

```csharp
using Essential.OpenTelemetry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
```

Then clear the default loggers and configure OpenTelemetry with the OTLP file exporter:

```csharp
builder.Logging.ClearProviders();
builder.Services.AddOpenTelemetry()
    .WithLogging(logging =>
    {
        logging.AddOtlpFileExporter(options =>
        {
            options.Path = "output/logs.jsonl";
            options.CreateDirectory = true;
        });
    });
```

To write to stdout instead, for example in containerized environments (Docker, Kubernetes, or PaaS) where a log collector scrapes container stdout, omit `Path` and call `AddOtlpFileExporter()` with no options. Note that while the OpenTelemetry specification recommends writing different signals (logs, traces, and metrics) to separate files, writing to stdout naturally mixes all signals on the same stream.

## Writing to files with `appsettings.json`

Configure named `OtlpFileOptions` sections (matching the OpenTelemetry Collector `fileexporter` pattern) to write each signal to its own file, as recommended by the OpenTelemetry specification:

```json
{
  "OtlpFile": {
    "Logs": {
      "Path": "output/logs.jsonl",
      "CreateDirectory": true,
      "Rotation": {
        "MaxMegabytes": 10,
        "MaxDays": 7,
        "MaxBackups": 5,
        "LocalTime": false
      }
    },
    "Traces": {
      "Path": "output/traces.jsonl",
      "CreateDirectory": true
    },
    "Metrics": {
      "Path": "output/metrics.jsonl",
      "CreateDirectory": true
    }
  }
}
```

```csharp
builder.Services.Configure<OtlpFileOptions>("logs", builder.Configuration.GetSection("OtlpFile:Logs"));
builder.Services.Configure<OtlpFileOptions>("traces", builder.Configuration.GetSection("OtlpFile:Traces"));
builder.Services.Configure<OtlpFileOptions>("metrics", builder.Configuration.GetSection("OtlpFile:Metrics"));

builder
    .Services.AddOpenTelemetry()
    .WithLogging(logging => logging.AddOtlpFileExporter("logs"))
    .WithTracing(tracing => tracing.AddOtlpFileExporter("traces"))
    .WithMetrics(metrics => metrics.AddOtlpFileExporter("metrics"));
```

Available `OtlpFileOptions` properties:

- `Path`: File path to write to. When `null` or empty, writes to stdout. Relative paths resolve against the current working directory (matching the OpenTelemetry Collector).
- `Append`: `true` to append to an existing file, `false` (default) to truncate on open. Cannot be combined with active `Rotation` (rotation always preserves the existing active file across restarts).
- `CreateDirectory`: `true` to create the parent directory if it does not exist, `false` (default).
- `Rotation`: Optional `OtlpFileRotationOptions` (when `null`, rotation is disabled). Note that an empty `"Rotation": {}` section in `IConfiguration` binds to `null` and leaves rotation disabled; specify at least one property such as `"Rotation": { "Enabled": true }`:
  - `Enabled`: `true` (default) to enable rotation, `false` to disable without removing settings.
  - `MaxMegabytes`: Maximum size in megabytes before rotating (fractional values such as `0.001` are supported). Defaults to `100`.
  - `MaxDays`: Maximum number of days to retain rotated backups (fractional values are supported; `null` or `0` = unlimited). Defaults to `null`.
  - `MaxBackups`: Maximum number of rotated backups to retain (`0` = unlimited). Defaults to `100`.
  - `LocalTime`: `true` to format rotated timestamps in local time, `false` (default) for UTC.

When rotation is enabled:

- The active file at `Path` is kept (opened in append mode) across process restarts rather than truncated, and existing backups exceeding `MaxDays` or `MaxBackups` are pruned on startup.
- When a write would cause the active file to exceed `MaxMegabytes`, it is renamed with a timestamp and `-size` suffix before the extension (for example, `logs-2026-11-29T05-02-14.173-size.jsonl`), a fresh active file is opened at `Path`, and older backups exceeding `MaxDays` or `MaxBackups` are removed.
- A single record larger than `MaxMegabytes` is written to its own file (which then exceeds the configured limit) rather than being dropped.

When multiple exporters in the same process write to the same `Path`, they share a single writer whose rotation settings come from the first exporter initialized for that path. Use matching `Rotation` settings for all exporters sharing a path (for example, via a shared `Configure<OtlpFileOptions>` registration). Only one process should write to a given `Path`; concurrent writes from multiple processes to the same file are not synchronized.

See [SimpleOtlpFile](https://github.com/sgryphon/essential-opentelemetry/tree/main/examples/SimpleOtlpFile) for a complete working example.

## Output format

The exporter outputs one JSON object per line (JSONL) in OTLP protobuf JSON format. The example below is formatted for readability:

```json
{
  "resourceLogs": [
    {
      "resource": { "attributes": [] },
      "scopeLogs": [
        {
          "scope": { "name": "Program" },
          "logRecords": [
            {
              "timeUnixNano": "1771035371041000000",
              "observedTimeUnixNano": "1771035371041000000",
              "severityNumber": 9,
              "severityText": "Information",
              "body": { "stringValue": "Hello from Alice" },
              "attributes": [
                { "key": "Name", "value": { "stringValue": "Alice" } }
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

## License

Essential.OpenTelemetry OtlpFile Exporter - OTLP JSON file output for OpenTelemetry logs, traces, and metrics.
Copyright (C) 2026 Gryphon Technology Pty Ltd

This library is free software: you can redistribute it and/or modify it under the terms of the GNU Lesser General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version.

This library is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU Lesser General Public License and GNU General Public License for more details.

You should have received a copy of the GNU Lesser General Public License and GNU General Public License along with this library. If not, see <https://www.gnu.org/licenses/>.
