using System;
using System.IO;
using System.Security;
using System.Windows.Media;
using Microsoft.Win32;

namespace WinMeter.Ui;

// Colors for the taskbar strip. The background matches the opaque Windows 11
// taskbar, and the hover and selected fills are solid so they never stack.
// Every text color keeps at least 4.5:1 contrast (WCAG AA) on the background
// and on both fills. Dark keeps the dashboard accents; light uses deeper tones
// of the same hues.
internal sealed class StripPalette
{
    public static readonly StripPalette Dark = new(
        background: 0x1C1C1C,
        hover: 0x292929,
        selected: 0x313131,
        text: 0xF8FAFC,
        high: 0xFBBF24,
        critical: 0xF87171,
        cpu: 0x60A5FA,
        memory: 0x4ADE80,
        gpu: 0xF472B6,
        disk: 0x2DD4BF,
        network: 0xA78BFA,
        battery: 0xFB923C,
        temperature: 0xFB7185);

    public static readonly StripPalette Light = new(
        background: 0xEEEEEE,
        hover: 0xFAFAFA,
        selected: 0xFFFFFF,
        text: 0x1B1B1B,
        high: 0x8F5200,
        critical: 0xB42318,
        cpu: 0x1D4ED8,
        memory: 0x166534,
        gpu: 0xBE185D,
        disk: 0x0F766E,
        network: 0x6D28D9,
        battery: 0x9A3412,
        temperature: 0xBE123C);

    private StripPalette(
        uint background,
        uint hover,
        uint selected,
        uint text,
        uint high,
        uint critical,
        uint cpu,
        uint memory,
        uint gpu,
        uint disk,
        uint network,
        uint battery,
        uint temperature)
    {
        Background = Solid(background);
        Hover = Solid(hover);
        Selected = Solid(selected);
        Text = Solid(text);
        High = Solid(high);
        Critical = Solid(critical);
        Cpu = Solid(cpu);
        Memory = Solid(memory);
        Gpu = Solid(gpu);
        Disk = Solid(disk);
        Network = Solid(network);
        Battery = Solid(battery);
        Temperature = Solid(temperature);
    }

    public Brush Background { get; }

    public Brush Hover { get; }

    public Brush Selected { get; }

    public Brush Text { get; }

    public Brush High { get; }

    public Brush Critical { get; }

    public Brush Cpu { get; }

    public Brush Memory { get; }

    public Brush Gpu { get; }

    public Brush Disk { get; }

    public Brush Network { get; }

    public Brush Battery { get; }

    public Brush Temperature { get; }

    private static Brush Solid(uint rgb)
    {
        var brush = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
        brush.Freeze();
        return brush;
    }
}

internal static class StripTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    // Set by --theme light or --theme dark. Null follows the taskbar.
    public static bool? ForcedLight { get; set; }

    public static StripPalette Current()
    {
        return (ForcedLight ?? TaskbarIsLight()) ? StripPalette.Light : StripPalette.Dark;
    }

    public static bool TryParse(string? name, out bool? light)
    {
        switch (name?.Trim().ToLowerInvariant())
        {
            case "light":
                light = true;
                return true;
            case "dark":
                light = false;
                return true;
            case "system":
            case "auto":
                light = null;
                return true;
            default:
                light = null;
                return false;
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
