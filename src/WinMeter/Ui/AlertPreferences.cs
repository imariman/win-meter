using Microsoft.Win32;

namespace WinMeter.Ui;

internal static class AlertPreferences
{
    private const string KeyPath = @"Software\WinMeter";
    private const string WarnWhenHotValue = "WarnWhenHot";

    private static bool? _warnWhenHot;

    // Read once, then cached: the tray asks on every sample.
    public static bool WarnWhenHot => _warnWhenHot ??= Read(WarnWhenHotValue, true);

    public static void SetWarnWhenHot(bool on)
    {
        if (WarnWhenHot == on)
        {
            return;
        }

        using var key = Registry.CurrentUser.CreateSubKey(KeyPath, writable: true);
        key.SetValue(WarnWhenHotValue, on ? 1 : 0, RegistryValueKind.DWord);
        _warnWhenHot = on;
    }

    private static bool Read(string name, bool fallback)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: false);
        return key?.GetValue(name) is int number ? number != 0 : fallback;
    }
}
