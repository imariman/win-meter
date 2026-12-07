using System;
using System.Collections.Generic;

namespace WinMeter.Ui;

// Which palette WinMeter uses, set on the home screen or with --theme. System
// follows Windows: the strip the taskbar's mode, the dashboard the app mode.
internal enum ThemeChoice
{
    System,
    Light,
    Dark
}

internal static class ThemeChoices
{
    private const string Option = "--theme";

    public static bool TryParse(string? text, out ThemeChoice choice)
    {
        switch (text?.Trim().ToLowerInvariant())
        {
            case "light":
                choice = ThemeChoice.Light;
                return true;
            case "dark":
                choice = ThemeChoice.Dark;
                return true;
            case "system":
            case "auto":
                choice = ThemeChoice.System;
                return true;
            default:
                choice = ThemeChoice.System;
                return false;
        }
    }

    // Reads "--theme value" or "--theme=value"; the last one wins. Returns null
    // when there is none. A value that is not a theme, or a missing value, is
    // returned in invalid and leaves the result null.
    public static ThemeChoice? FromArguments(IReadOnlyList<string> args, out string? invalid)
    {
        ThemeChoice? found = null;
        invalid = null;
        for (var i = 0; i < args.Count; i++)
        {
            string value;
            if (string.Equals(args[i], Option, StringComparison.OrdinalIgnoreCase))
            {
                value = i + 1 < args.Count ? args[++i] : "";
            }
            else if (args[i].StartsWith(Option + "=", StringComparison.OrdinalIgnoreCase))
            {
                value = args[i].Substring(Option.Length + 1);
            }
            else
            {
                continue;
            }

            if (TryParse(value, out var choice))
            {
                found = choice;
                invalid = null;
            }
            else
            {
                found = null;
                invalid = value;
            }
        }

        return found;
    }

    public static string Name(ThemeChoice choice)
    {
        return choice switch
        {
            ThemeChoice.Light => "light",
            ThemeChoice.Dark => "dark",
            _ => "system"
        };
    }
}
