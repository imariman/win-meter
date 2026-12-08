using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace WinMeter;

internal static class AutoStart
{
    private const string ValueName = "WinMeter";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: false);
        return key?.GetValue(ValueName) is string value && value.Length > 0;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true)
            ?? Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (!enabled)
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
            return;
        }

        var path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        key.SetValue(ValueName, Quote(path));
    }

    /// <summary>
    /// When "Start with Windows" is on for a WinMeter.exe that has since moved or been replaced,
    /// points it at <paramref name="exe"/> and keeps any arguments after the program. Off stays off.
    /// </summary>
    public static void Follow(string exe)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
            if (key?.GetValue(ValueName) is not string value || value.Length == 0)
            {
                return;
            }

            var (program, rest) = LinkRules.SplitCommand(value);
            if (!LinkRules.SamePath(program, exe))
            {
                key.SetValue(ValueName, Quote(exe) + rest);
            }
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
        }
    }

    private static string Quote(string path)
    {
        return "\"" + path + "\"";
    }
}
