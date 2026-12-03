namespace Essential.System;

internal static class ConsoleExtensions
{
    public static IConsole WriteColor(
        this IConsole console,
        string value,
        ConsoleColor? foreground,
        ConsoleColor? background = null
    )
    {
        ConsoleColor? originalForeground = foreground.HasValue ? console.ForegroundColor : null;
        ConsoleColor? originalBackground = background.HasValue ? console.BackgroundColor : null;
        try
        {
            if (foreground.HasValue)
            {
                console.ForegroundColor = foreground.Value;
            }

            if (background.HasValue)
            {
                console.BackgroundColor = background.Value;
            }

            console.Write(value);
        }
        finally
        {
            if (originalForeground.HasValue)
            {
                console.ForegroundColor = originalForeground.Value;
            }

            if (originalBackground.HasValue)
            {
                console.BackgroundColor = originalBackground.Value;
            }
        }

        return console;
    }
}
