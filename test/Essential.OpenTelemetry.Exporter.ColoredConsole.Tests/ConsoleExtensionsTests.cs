using Essential.System;
using Xunit;

namespace Essential.OpenTelemetry.Exporter.ColoredConsole.Tests;

public class ConsoleExtensionsTests
{
    private readonly MockConsole console = new()
    {
        ForegroundColor = ConsoleColor.Cyan,
        BackgroundColor = ConsoleColor.Blue,
    };

    [Fact]
    public void WriteColorRestoresCallerColorsTest()
    {
        // Arrange
        this.console.BeforeWrite = () =>
        {
            Assert.Equal(ConsoleColor.White, this.console.ForegroundColor);
            Assert.Equal(ConsoleColor.DarkRed, this.console.BackgroundColor);
        };

        // Act
        this.console.WriteColor("ERROR", ConsoleColor.White, ConsoleColor.DarkRed);

        // Assert
        Assert.Equal("ERROR", this.console.GetOutput());
        Assert.Equal(ConsoleColor.Cyan, this.console.ForegroundColor);
        Assert.Equal(ConsoleColor.Blue, this.console.BackgroundColor);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void WriteColorRestoresCallerColorsOnFailureTest(bool failDuringWrite)
    {
        // Arrange
        var failure = new IOException();
        if (failDuringWrite)
        {
            this.console.BeforeWrite = () => throw failure;
        }
        else
        {
            this.console.BeforeSetBackground = _ =>
            {
                this.console.BeforeSetBackground = null;
                throw failure;
            };
        }

        // Act
        var error = Assert.Throws<IOException>(() =>
            this.console.WriteColor("ERROR", ConsoleColor.White, ConsoleColor.DarkRed)
        );

        // Assert
        Assert.Same(failure, error);
        Assert.Empty(this.console.Output);
        Assert.Equal(ConsoleColor.Cyan, this.console.ForegroundColor);
        Assert.Equal(ConsoleColor.Blue, this.console.BackgroundColor);
    }

    [Fact]
    public void WriteColorRestoresBackgroundWhenForegroundRestoreFailsTest()
    {
        // Arrange
        var failure = new IOException();
        this.console.BeforeSetForeground = color =>
        {
            if (color == ConsoleColor.Cyan)
            {
                throw failure;
            }
        };

        // Act
        var error = Assert.Throws<IOException>(() =>
            this.console.WriteColor("ERROR", ConsoleColor.White, ConsoleColor.DarkRed)
        );

        // Assert
        Assert.Same(failure, error);
        Assert.Equal("ERROR", this.console.GetOutput());
        Assert.Equal(ConsoleColor.Blue, this.console.BackgroundColor);
    }
}
