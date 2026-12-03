![Essential OpenTelemetry](docs/images/diagnostics-logo-64.png)

# Essential .NET OpenTelemetry

Guidance, additional exporters, and other extensions for [OpenTelemetry .NET](https://github.com/open-telemetry/opentelemetry-dotnet).

This project provides exporters that make it easy to adopt OpenTelemetry from day one:

- **[Colored Console Exporter](src/Essential.OpenTelemetry.Exporter.ColoredConsole/README.md)** comfortably replaces the default console logging with color-coded logs, traces, and metrics for local development.
- **[OTLP File Exporter](src/Essential.OpenTelemetry.Exporter.OtlpFile/README.md)** outputs logs, traces, and metrics in OTLP protobuf JSONL format to rotating files or stdout, ideal for container log scraping and OpenTelemetry Collector integration.

OpenTelemetry is widely supported by many diagnostics and application performance management providers — this project brings that to your development console and file outputs.

[![Build](https://github.com/sgryphon/essential-opentelemetry/actions/workflows/build-pipeline.yml/badge.svg)](https://github.com/sgryphon/essential-opentelemetry/actions/workflows/build-pipeline.yml)
[![codecov](https://codecov.io/gh/sgryphon/essential-opentelemetry/branch/main/graph/badge.svg)](https://codecov.io/gh/sgryphon/essential-opentelemetry)

## Packages

| Package                                                                                                          | NuGet                                                                                                                                                                          | Description                                                  |
| ---------------------------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------------------------------------------------------------------------------ | ------------------------------------------------------------ |
| [Essential.OpenTelemetry.Exporter.ColoredConsole](src/Essential.OpenTelemetry.Exporter.ColoredConsole/README.md) | [![NuGet](https://img.shields.io/nuget/v/Essential.OpenTelemetry.Exporter.ColoredConsole.svg)](https://www.nuget.org/packages/Essential.OpenTelemetry.Exporter.ColoredConsole) | Color-coded console exporter for logs, traces, and metrics   |
| [Essential.OpenTelemetry.Exporter.OtlpFile](src/Essential.OpenTelemetry.Exporter.OtlpFile/README.md)             | [![NuGet](https://img.shields.io/nuget/v/Essential.OpenTelemetry.Exporter.OtlpFile.svg)](https://www.nuget.org/packages/Essential.OpenTelemetry.Exporter.OtlpFile)             | OTLP JSONL file and stdout exporter with size-based rotation |

Install via `dotnet` or another package manager:

```powershell
dotnet add package Essential.OpenTelemetry.Exporter.ColoredConsole
dotnet add package Essential.OpenTelemetry.Exporter.OtlpFile
```

## Getting started

### Colored Console exporter

![Example Colored Console ASP.NET web project telemetry](docs/images/screen-example-web-console.png)

1. Install the [ColoredConsole NuGet package](https://www.nuget.org/packages/Essential.OpenTelemetry.Exporter.ColoredConsole):

```powershell
dotnet add package Essential.OpenTelemetry.Exporter.ColoredConsole
```

2. Add the following using statements:

```csharp
using Essential.OpenTelemetry;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
```

3. In your host services, clear the default loggers and configure OpenTelemetry with the colored console exporter:

```csharp
builder.Logging.ClearProviders();
builder.Services.AddOpenTelemetry()
    .WithLogging(logging =>
    {
        logging.AddColoredConsoleExporter();
    });
```

Existing logging will then output using OpenTelemetry, and you can continue development knowing that your application has access to the entire [OpenTelemetry ecosystem](https://opentelemetry.io/ecosystem/vendors/).

See the [Colored Console Exporter README](src/Essential.OpenTelemetry.Exporter.ColoredConsole/README.md) for ASP.NET Core tracing and metrics setup.

### OTLP File exporter

![Example OTLP File logs JSONL output](docs/images/otel-example-otlp-file.png)

1. Install the [OtlpFile NuGet package](https://www.nuget.org/packages/Essential.OpenTelemetry.Exporter.OtlpFile):

```powershell
dotnet add package Essential.OpenTelemetry.Exporter.OtlpFile
```

2. Configure OpenTelemetry with the OTLP file exporter (omit `Path` to write to stdout instead, for example for container log scraping):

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

See the [OTLP File Exporter README](src/Essential.OpenTelemetry.Exporter.OtlpFile/README.md) for `appsettings.json` configuration, per-signal files, and size-based rotation options.

## Documentation

New to OpenTelemetry? Check out our [Getting Started Guide](docs/Getting-Started.md) for a walk through for setting up OpenTelemetry logging.

- [Getting Started](docs/Getting-Started.md) - New to OpenTelemetry? Check out our walk through guide.
- [Logging Levels](docs/Logging-Levels.md) - How to use logging levels.
- [Event IDs](docs/Event-Ids.md) - How to use events.
- [Performance Testing](docs/Performance.md) - Performance benchmarks and comparisons.

## Examples

See [Examples](examples/README.md) for the full list of sample projects covering both exporters, rotation, and OpenTelemetry Collector integration.

To run a quick console example, clone this repository (with submodules) and run:

```powershell
dotnet run --project .\examples\SimpleConsole --framework net10.0
```

The examples support earlier frameworks as well, e.g. if you are still using `net8.0`.

For more details on the project see the [Development instructions](docs/Development.md).

## Earlier related projects

For earlier generations of .NET diagnostics frameworks, see the related projects:

- Essential Logging, for Microsoft.Extensions.Logging: <https://github.com/sgryphon/essential-logging>
- Essential Diagnostics, for System.Diagnostics: <https://github.com/sgryphon/essential-diagnostics>

## License

Copyright (C) 2026 Gryphon Technology Pty Ltd

This library is free software: you can redistribute it and/or modify it under the terms of the GNU Lesser General Public License as published by the Free Software Foundation, either version 3 of the License, or (at your option) any later version.

This library is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU Lesser General Public License and GNU General Public License for more details.

You should have received a copy of the [GNU Lesser General Public License](COPYING.LESSER) and [GNU General Public License](COPYING) along with this library. If not, see <https://www.gnu.org/licenses/>.
