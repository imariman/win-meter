using System;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinMeter.Ui;

// Frozen brushes for the taskbar strip, made from StripColors or, in a
// high-contrast theme, from the system window and text colors.
internal sealed class StripPalette
{
    public static readonly StripPalette Dark = new(StripColors.Dark);
    public static readonly StripPalette Light = new(StripColors.Light);

    private static StripPalette? _highContrast;

    private readonly Color _window;
    private readonly Color _windowText;

    private StripPalette(StripColors colors)
    {
        Background = Solid(colors.Background);
        Hover = Solid(colors.Hover);
        Outline = Hover;
        Text = Solid(colors.Text);
        Muted = Solid(colors.Muted);
        High = Solid(colors.High);
        Critical = Solid(colors.Critical);
        Cpu = Solid(colors.Cpu);
        Memory = Solid(colors.Memory);
        Gpu = Solid(colors.Gpu);
        Disk = Solid(colors.Disk);
        Network = Solid(colors.Network);
        Battery = Solid(colors.Battery);
        Temperature = Solid(colors.Temperature);
    }

    // High contrast allows only the theme's own colors, so every text and the
    // selection bar use the window text color, and hover adds no fill. Tooltips
    // are outlined in the text color, since the hover color is the window color.
    private StripPalette(Color window, Color windowText)
    {
        _window = window;
        _windowText = windowText;
        Background = Hover = Solid(window);
        Text = Muted = Outline = High = Critical = Cpu = Memory = Gpu = Disk = Network = Battery = Temperature = Solid(windowText);
    }

    public Brush Background { get; }

    public Brush Hover { get; }

    public Brush Text { get; }

    public Brush Muted { get; }

    // The edge of the strip's tooltips.
    public Brush Outline { get; }

    public Brush High { get; }

    public Brush Critical { get; }

    public Brush Cpu { get; }

    public Brush Memory { get; }

    public Brush Gpu { get; }

    public Brush Disk { get; }

    public Brush Network { get; }

    public Brush Battery { get; }

    public Brush Temperature { get; }

    // Reuses the last palette while the system colors stay the same, so the
    // strip does not repaint on every check.
    public static StripPalette HighContrast()
    {
        var window = SystemColors.WindowColor;
        var windowText = SystemColors.WindowTextColor;
        if (_highContrast is not { } cached || cached._window != window || cached._windowText != windowText)
        {
            _highContrast = new StripPalette(window, windowText);
        }

        return _highContrast;
    }

    private static Brush Solid(uint rgb)
    {
        return Solid(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
    }

    private static Brush Solid(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

internal static class StripTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private const string SettingsKey = @"Software\WinMeter";
    private const string ThemeValue = "Theme";

    public static StripPalette Current()
    {
        if (SystemParameters.HighContrast)
        {
            return StripPalette.HighContrast();
        }

        var light = Saved() switch
        {
            ThemeChoice.Light => true,
            ThemeChoice.Dark => false,
            _ => TaskbarIsLight()
        };
        return light ? StripPalette.Light : StripPalette.Dark;
    }

    // Stored with the other strip choices, so it survives a restart and a
    // running copy's strip picks it up on its next sample. The dashboard reads
    // the same choice; see DashboardTheme.
    public static bool Save(ThemeChoice choice)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(SettingsKey, writable: true);
            if (choice == ThemeChoice.System)
            {
                key.DeleteValue(ThemeValue, throwOnMissingValue: false);
            }
            else
            {
                key.SetValue(ThemeValue, ThemeChoices.Name(choice), RegistryValueKind.String);
            }

            return true;
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    public static ThemeChoice Saved()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(SettingsKey, writable: false);
            return ThemeChoices.TryParse(key?.GetValue(ThemeValue) as string, out var choice) ? choice : ThemeChoice.System;
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return ThemeChoice.System;
        }
    }

    // The taskbar follows the Windows mode (SystemUsesLightTheme), which can
    // differ from the app mode (AppsUseLightTheme).
    private static bool TaskbarIsLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey, writable: false);
            return key?.GetValue("SystemUsesLightTheme") is int value && value != 0;
        }
        catch (Exception e) when (e is SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }
}
