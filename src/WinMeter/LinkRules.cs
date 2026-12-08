using System;
using System.IO;

namespace WinMeter;

/// <summary>What WinMeter does with one of its shortcut files when it starts.</summary>
internal enum LinkStep
{
    /// <summary>Leave it: it already opens this WinMeter.exe, there is none, or it opens some other program.</summary>
    Keep,

    /// <summary>Make it. Only the first start adds WinMeter to the Start menu.</summary>
    Create,

    /// <summary>Point it at this WinMeter.exe, because the one it opens was moved, renamed or replaced.</summary>
    Retarget
}

/// <summary>The start-up rules for WinMeter's shortcut files, on plain paths, so they are unit tested.</summary>
internal static class LinkRules
{
    /// <param name="exists">Whether the shortcut file is there.</param>
    /// <param name="target">The program it opens, or null when that could not be read.</param>
    /// <param name="exe">This WinMeter.exe.</param>
    /// <param name="create">Whether to make the shortcut when it is missing.</param>
    public static LinkStep Plan(bool exists, string? target, string exe, bool create)
    {
        if (!exists)
        {
            return create ? LinkStep.Create : LinkStep.Keep;
        }

        if (string.IsNullOrWhiteSpace(target) || SamePath(target, exe))
        {
            return LinkStep.Keep;
        }

        // A shortcut of the same name that opens another program is the user's own.
        return IsWinMeter(target) ? LinkStep.Retarget : LinkStep.Keep;
    }

    /// <summary>WinMeter.exe, and the names a browser gives a second download, such as "WinMeter (1).exe".</summary>
    public static bool IsWinMeter(string path)
    {
        var name = Path.GetFileName(path.Trim());
        return name.StartsWith("WinMeter", StringComparison.OrdinalIgnoreCase)
            && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
    }

    public static bool SamePath(string first, string second)
    {
        try
        {
            return string.Equals(Path.GetFullPath(first.Trim()), Path.GetFullPath(second.Trim()), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception error) when (error is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return false;
        }
    }
}
