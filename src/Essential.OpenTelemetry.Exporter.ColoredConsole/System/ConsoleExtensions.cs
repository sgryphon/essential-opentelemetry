namespace Essential.System;

internal static class ConsoleExtensions
{
    public static IConsole WriteColor(
        this IConsole console,
        string value,
        ConsoleColor foreground,
        ConsoleColor background
    )
    {
        var originalForeground = console.ForegroundColor;
        var originalBackground = console.BackgroundColor;
        try
        {
            console.ForegroundColor = foreground;
            console.BackgroundColor = background;
            console.Write(value);
        }
        finally
        {
            try
            {
                console.ForegroundColor = originalForeground;
            }
            finally
            {
                console.BackgroundColor = originalBackground;
            }
        }

        return console;
    }
}
