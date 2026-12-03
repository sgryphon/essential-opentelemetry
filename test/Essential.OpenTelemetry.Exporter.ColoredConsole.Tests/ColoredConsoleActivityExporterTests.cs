using System.Diagnostics;
using OpenTelemetry;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Xunit;

namespace Essential.OpenTelemetry.Exporter.ColoredConsole.Tests;

[Collection("ColoredConsoleTests")]
public class ColoredConsoleActivityExporterTests(ITestContextAccessor tc)
{
    [Fact]
    public async Task BasicActivityOutputTest()
    {
        // Arrange
        var mockConsole = new MockConsole { BackgroundColor = ConsoleColor.Blue };
        using var tracerProvider = Sdk.CreateTracerProviderBuilder()
            .AddSource("TestActivitySource")
            .ConfigureResource(res => res.AddService("console-test"))
            .AddColoredConsoleExporter(configure =>
            {
                configure.TimestampFormat = string.Empty;
                configure.Console = mockConsole;
            })
            .Build();

        // Act
        using var activitySource = new ActivitySource("TestActivitySource");
        var traceId = default(string);
        using (var activity1 = activitySource.StartActivity("TestActivity"))
        {
            traceId = activity1?.TraceId.ToHexString();

            await Task.Delay(100, tc.Current.CancellationToken);
        }

        // Assert
        var output = mockConsole.GetOutput();
        global::System.Console.WriteLine("Output: {0}", output);

        // The ID pair precedes the duration and uses the caller's background.
        Assert.Matches(@"^SPAN \[TestActivity\] [0-9a-f]{32}-[0-9a-f]{16} \S+ms", output);
        Assert.NotNull(traceId);
        Assert.Contains(traceId, output, StringComparison.InvariantCulture);
        var idWrite = Assert.Single(
            mockConsole.Writes,
            write => write.Foreground == ConsoleColor.DarkGray
        );
        Assert.Matches($"^ {traceId}-[0-9a-f]{{16}}$", idWrite.Text);
        Assert.Equal(ConsoleColor.Blue, idWrite.Background);
        Assert.Equal(MockConsole.DefaultForeground, mockConsole.Writes[^1].Foreground);
    }

    [Fact]
    public async Task MultipleActivityOutputTest()
    {
        // Arrange
        var mockConsole = new MockConsole();
        using var tracerProvider = Sdk.CreateTracerProviderBuilder()
            .AddSource("OuterActivitySource", "InnerActivitySource")
            .ConfigureResource(res => res.AddService("console-test"))
            .AddColoredConsoleExporter(configure =>
            {
                configure.TimestampFormat = string.Empty;
                configure.Console = mockConsole;
            })
            .Build();

        // Act
        using var activitySource = new ActivitySource("OuterActivitySource");
        var traceId = default(string);

        using (var activity1 = activitySource.StartActivity("OuterActivity"))
        {
            traceId = activity1?.TraceId.ToHexString();

            await Task.Delay(100, tc.Current.CancellationToken);

            using var activitySource2 = new ActivitySource("InnerActivitySource");
            using (var activity2 = activitySource2.StartActivity("InnerActivity"))
            {
                await Task.Delay(200, tc.Current.CancellationToken);
            }

            await Task.Delay(400, tc.Current.CancellationToken);
        }

        // Assert
        var output = mockConsole.GetOutput();
        global::System.Console.WriteLine("Output: {0}", output);

        // Inner Activity completes first, so should be output first
        Assert.Matches(@"^SPAN \[InnerActivity\]", output);
        Assert.Matches(@"SPAN \[OuterActivity\]", output);
        Assert.NotNull(traceId);

        var lines = output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries);

        var values0 = lines[0].Split(' ');
        Assert.Contains(traceId, values0[2], StringComparison.InvariantCulture);
        var values1 = lines[1].Split(' ');
        Assert.Contains(traceId, values1[2], StringComparison.InvariantCulture);
    }

    [Fact]
    public async Task ErrorActivityOutputTest()
    {
        // Arrange
        var mockConsole = new MockConsole { BackgroundColor = ConsoleColor.Blue };
        var tracerProvider = Sdk.CreateTracerProviderBuilder()
            .AddSource("TestActivitySource")
            .ConfigureResource(res => res.AddService("console-test"))
            .AddColoredConsoleExporter(configure =>
            {
                configure.TimestampFormat = string.Empty;
                configure.Console = mockConsole;
            })
            .Build();

        // Act
        using (var activitySource = new ActivitySource("TestActivitySource"))
        {
            using (var activity1 = activitySource.StartActivity("TestActivity"))
            {
                await Task.Delay(100, tc.Current.CancellationToken);
                activity1?.SetStatus(ActivityStatusCode.Error, "Failed");
            }
        }

        // Dispose to ensure all activities are exported
        tracerProvider?.Dispose();

        // Assert
        var output = mockConsole.GetOutput();
        global::System.Console.WriteLine("Output: {0}", output);

        // Contains ERROR indicator
        Assert.Matches(@"^SPAN ERROR", output);
        Assert.Contains(("SPAN", ConsoleColor.DarkCyan, ConsoleColor.Blue), mockConsole.Writes);
        Assert.Contains(("ERROR", ConsoleColor.Black, ConsoleColor.DarkRed), mockConsole.Writes);
    }
}
