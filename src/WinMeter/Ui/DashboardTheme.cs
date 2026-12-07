using System;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinMeter.Ui;

// Picks the dashboard's colors: the high-contrast theme's own colors when one
// is on, otherwise the saved theme choice, and with System the Windows app
// mode (AppsUseLightTheme), which can differ from the taskbar's.
internal static class DashboardTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    public static DashboardColors Current()
    {
        if (SystemParameters.HighContrast)
        {
            return DashboardColors.HighContrast(
                Argb(SystemColors.WindowColor),
                Argb(SystemColors.WindowTextColor),
                Argb(SystemColors.HighlightColor),
                Argb(SystemColors.HighlightTextColor),
                Argb(SystemColors.GrayTextColor));
        }

        var light = StripTheme.Saved() switch
        {
            ThemeChoice.Light => true,
            ThemeChoice.Dark => false,
            _ => AppsAreLight()
        };
        return light ? DashboardColors.Light : DashboardColors.Dark;
    }

    // Frozen brushes under the keys the dashboard's XAML looks up.
    public static ResourceDictionary Brushes(DashboardColors colors)
    {
        var brushes = new ResourceDictionary();
        foreach (var (key, color) in colors.Brushes)
        {
            var brush = new SolidColorBrush(Color.FromArgb((byte)(color >> 24), (byte)(color >> 16), (byte)(color >> 8), (byte)color));
            brush.Freeze();
            brushes[key] = brush;
        }

        return brushes;
    }

    // Unreadable or missing counts as dark, the dashboard's look before it had a light one.
    private static bool AppsAreLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, writable: false);
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    private static uint Argb(Color color)
    {
        return (uint)color.A << 24 | (uint)color.R << 16 | (uint)color.G << 8 | color.B;
    }
}
