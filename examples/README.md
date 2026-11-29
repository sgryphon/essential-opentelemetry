# Examples

Sample applications demonstrating Essential .NET OpenTelemetry exporters.

Clone this repository (including submodules) and run any example from the repository root. Multi-targeting examples support `net10.0`, `net9.0`, and `net8.0`.

## Colored Console Exporter

| Example                         | Description                                                        | Run command                                                         |
| ------------------------------- | ------------------------------------------------------------------ | ------------------------------------------------------------------- |
| [SimpleConsole](SimpleConsole/) | Console app emitting logs, traces, and metrics (`.NET 8/9/10`)     | `dotnet run --project ./examples/SimpleConsole --framework net10.0` |
| [WebConsole](WebConsole/)       | ASP.NET Core web app with HTTP tracing and metrics instrumentation | `dotnet run --project ./examples/WebConsole --framework net10.0`    |
| [Net60Console](Net60Console/)   | Console app targeting `.NET 6.0`                                   | `dotnet run --project ./examples/Net60Console`                      |

## OTLP File Exporter

| Example                                          | Description                                                                                           | Run command                                                            |
| ------------------------------------------------ | ----------------------------------------------------------------------------------------------------- | ---------------------------------------------------------------------- |
| [SimpleOtlpFile](SimpleOtlpFile/)                | Writes logs, traces, and metrics to rotating JSONL files via `appsettings.json` (~1 KB rotation demo) | `dotnet run --project ./examples/SimpleOtlpFile --framework net10.0`   |
| [SimpleOtlpStdout](SimpleOtlpStdout/)            | Writes OTLP JSONL to stdout (for container/pod log scraping)                                          | `dotnet run --project ./examples/SimpleOtlpStdout --framework net10.0` |
| [OtlpFileCollector](OtlpFileCollector/README.md) | End-to-end verification with OpenTelemetry Collector and Aspire Dashboard via Docker/Podman Compose   | See [OtlpFileCollector/README.md](OtlpFileCollector/README.md)         |
