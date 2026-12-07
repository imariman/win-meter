using System;
using System.IO;
using System.Security;
using Microsoft.Win32;

namespace WinMeter.Ui;

internal static class AlertPreferences
{
    private const string WarnWhenHotValue = "WarnWhenHot";

    // Set only when the registry refused the last change, so the switch still
    // holds for this session.
    private static bool? _unsaved;

    // Read through, like StripPreferences: a change made outside the app counts.
    public static bool WarnWhenHot => _unsaved ?? Read(WarnWhenHotValue, true);

    public static void SetWarnWhenHot(bool on)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(StripPreferences.KeyPath, writable: true);
            key.SetValue(WarnWhenHotValue, on ? 1 : 0, RegistryValueKind.DWord);
            _unsaved = null;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException)
        {
            _unsaved = on;
        }
    }

    private static bool Read(string name, bool fallback)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StripPreferences.KeyPath, writable: false);
            return key?.GetValue(name) is int number ? number != 0 : fallback;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or SecurityException)
        {
            return fallback;
        }
    }
}
