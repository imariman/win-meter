using System;
using System.Collections.Generic;

namespace WinMeter.Ui;

// Colors of the dashboard (home screen and detail screens), as 0xAARRGGBB. Dark
// is the original palette. Light uses the same slate family turned around, with
// the strip's light accents. Every text color keeps at least 4.5:1 contrast
// (WCAG AA) on each fill it is drawn on, hover fills included, and every
// control part at least 3:1 (WCAG 1.4.11); the tests check TextPairs and
// GraphicPairs. A record, so two palettes with the same colors are equal.
internal sealed record DashboardColors
{
    public static readonly DashboardColors Dark = new()
    {
        Surface = 0xFF0F172A,
        Card = 0xFF172136,
        CardBorder = 0xFF243149,
        Raised = 0xFF22304A,
        RaisedBorder = 0xFF3B4A63,
        Track = 0xFF26324A,
        Divider = 0x1FFFFFFF,
        Hover = 0x1FFFFFFF,
        Selected = 0xFF334155,
        TextPrimary = 0xFFF8FAFC,
        TextSecondary = 0xFFCBD5E1,
        TextMuted = 0xFF94A3B8,
        TextDisabled = 0xFF94A3B8,
        SelectedText = 0xFFF8FAFC,
        Focus = 0xFF60A5FA,
        SwitchOn = 0xFF3B82F6,
        SwitchKnobOn = 0xFFF8FAFC,
        Warning = 0xFFFBBF24,
        Critical = 0xFFF87171,
        Cpu = 0xFF60A5FA,
        Memory = 0xFF4ADE80,
        Gpu = 0xFFF472B6,
        Disk = 0xFF2DD4BF,
        Network = 0xFFA78BFA,
        Battery = 0xFFFB923C,
        Temperature = 0xFFFB7185,
        ScrollThumb = 0x33FFFFFF,
        ScrollThumbHover = 0x66FFFFFF,
        ChartGrid = 0x28FFFFFF,
        ChartGuide = 0x16FFFFFF,
        ChartProbe = 0x5AFFFFFF,
        WindowBorder = 0xFF334155
    };

    public static readonly DashboardColors Light = new()
    {
        Surface = 0xFFF1F5F9,
        Card = 0xFFFFFFFF,
        CardBorder = 0xFFE2E8F0,
        Raised = 0xFFEEF2F7,
        RaisedBorder = 0xFFCBD5E1,
        Track = 0xFFE2E8F0,
        Divider = 0x1F0F172A,
        Hover = 0x120F172A,
        Selected = 0xFFE2E8F0,
        TextPrimary = 0xFF0F172A,
        TextSecondary = 0xFF334155,
        TextMuted = 0xFF526077,
        TextDisabled = 0xFF526077,
        SelectedText = 0xFF0F172A,
        Focus = 0xFF2563EB,
        SwitchOn = 0xFF2563EB,
        SwitchKnobOn = 0xFFFFFFFF,
        Warning = 0xFF8F5200,
        Critical = 0xFFA11A1A,
        Cpu = 0xFF1D4ED8,
        Memory = 0xFF166534,
        Gpu = 0xFFB01657,
        Disk = 0xFF0D6B64,
        Network = 0xFF6D28D9,
        Battery = 0xFF9A3412,
        Temperature = 0xFFBE123C,
        ScrollThumb = 0x330F172A,
        ScrollThumbHover = 0x660F172A,
        ChartGrid = 0x2E0F172A,
        ChartGuide = 0x1A0F172A,
        ChartProbe = 0x660F172A,
        WindowBorder = 0xFFCBD5E1
    };

    public uint Surface { get; init; }

    public uint Card { get; init; }

    public uint CardBorder { get; init; }

    // Menus, key caps and the chosen taskbar chips.
    public uint Raised { get; init; }

    public uint RaisedBorder { get; init; }

    // Meter and switch tracks.
    public uint Track { get; init; }

    public uint Divider { get; init; }

    // Laid over the fill under the pointer.
    public uint Hover { get; init; }

    // The chosen chart range or theme.
    public uint Selected { get; init; }

    public uint TextPrimary { get; init; }

    public uint TextSecondary { get; init; }

    public uint TextMuted { get; init; }

    public uint TextDisabled { get; init; }

    public uint SelectedText { get; init; }

    public uint Focus { get; init; }

    public uint SwitchOn { get; init; }

    public uint SwitchKnobOn { get; init; }

    public uint Warning { get; init; }

    public uint Critical { get; init; }

    public uint Cpu { get; init; }

    public uint Memory { get; init; }

    public uint Gpu { get; init; }

    public uint Disk { get; init; }

    public uint Network { get; init; }

    public uint Battery { get; init; }

    public uint Temperature { get; init; }

    public uint ScrollThumb { get; init; }

    public uint ScrollThumbHover { get; init; }

    public uint ChartGrid { get; init; }

    public uint ChartGuide { get; init; }

    public uint ChartProbe { get; init; }

    // The window frame DWM draws, or null for the system's own.
    public uint? WindowBorder { get; init; }

    // High contrast allows only the theme's own pairs: window text and gray
    // text on the window color, highlight text on the highlight color. Hover
    // adds no fill, and every reading, level and accent uses the window text.
    public static DashboardColors HighContrast(uint window, uint windowText, uint highlight, uint highlightText, uint grayText)
    {
        return new DashboardColors
        {
            Surface = window,
            Card = window,
            CardBorder = windowText,
            Raised = window,
            RaisedBorder = windowText,
            Track = window,
            Divider = windowText,
            Hover = 0x00000000,
            Selected = highlight,
            TextPrimary = windowText,
            TextSecondary = windowText,
            TextMuted = windowText,
            TextDisabled = grayText,
            SelectedText = highlightText,
            Focus = highlight,
            SwitchOn = highlight,
            SwitchKnobOn = highlightText,
            Warning = windowText,
            Critical = windowText,
            Cpu = windowText,
            Memory = windowText,
            Gpu = windowText,
            Disk = windowText,
            Network = windowText,
            Battery = windowText,
            Temperature = windowText,
            ScrollThumb = grayText,
            ScrollThumbHover = windowText,
            ChartGrid = grayText,
            ChartGuide = grayText,
            ChartProbe = windowText,
            WindowBorder = null
        };
    }

    // The resource keys the dashboard's XAML looks up, with their colors.
    public IReadOnlyList<(string Key, uint Color)> Brushes =>
    [
        ("SurfaceBrush", Surface),
        ("CardBrush", Card),
        ("CardBorderBrush", CardBorder),
        ("RaisedBrush", Raised),
        ("RaisedBorderBrush", RaisedBorder),
        ("TrackBrush", Track),
        ("DividerBrush", Divider),
        ("HoverBrush", Hover),
        ("SelectedBrush", Selected),
        ("TextPrimaryBrush", TextPrimary),
        ("TextSecondaryBrush", TextSecondary),
        ("TextMutedBrush", TextMuted),
        ("TextDisabledBrush", TextDisabled),
        ("SelectedTextBrush", SelectedText),
        ("FocusBrush", Focus),
        ("SwitchOnBrush", SwitchOn),
        ("SwitchKnobOnBrush", SwitchKnobOn),
        ("WarningBrush", Warning),
        ("CriticalBrush", Critical),
        ("CpuBrush", Cpu),
        ("MemoryBrush", Memory),
        ("GpuBrush", Gpu),
        ("DiskBrush", Disk),
        ("NetworkBrush", Network),
        ("BatteryBrush", Battery),
        ("TempBrush", Temperature),
        ("ScrollThumbBrush", ScrollThumb),
        ("ScrollThumbHoverBrush", ScrollThumbHover),
        ("ChartGridBrush", ChartGrid),
        ("ChartGuideBrush", ChartGuide),
        ("ChartProbeBrush", ChartProbe)
    ];

    // Every text color with each fill it is drawn on, as the XAML draws them.
    // Muted text never sits on a hover fill: chips and range buttons brighten
    // their label under the pointer.
    public IReadOnlyList<(string Name, uint Text, uint Fill)> TextPairs
    {
        get
        {
            var cardHover = Over(Hover, Card);
            var surfaceHover = Over(Hover, Surface);
            return
            [
                ("primary on surface", TextPrimary, Surface),
                ("primary on card", TextPrimary, Card),
                ("primary on raised", TextPrimary, Raised),
                ("primary on card hover", TextPrimary, cardHover),
                ("primary on surface hover", TextPrimary, surfaceHover),
                ("primary on menu hover", TextPrimary, Over(Hover, Raised)),
                ("secondary on surface", TextSecondary, Surface),
                ("secondary on card", TextSecondary, Card),
                ("secondary on card hover", TextSecondary, cardHover),
                ("secondary on surface hover", TextSecondary, surfaceHover),
                ("muted on surface", TextMuted, Surface),
                ("muted on card", TextMuted, Card),
                ("disabled on menu", TextDisabled, Raised),
                ("selected text", SelectedText, Selected),
                ("warning on card", Warning, Card),
                ("critical on card", Critical, Card),
                ("critical on surface", Critical, Surface)
            ];
        }
    }

    // Parts that are not text but must be seen: focus rings, switches, meters,
    // charts and the dots that name a reading. Focus rings on segments and
    // switches are drawn outside the control, on the card or surface, because
    // their filled states can be the focus color itself.
    public IReadOnlyList<(string Name, uint Color, uint Fill)> GraphicPairs =>
    [
        ("focus on surface", Focus, Surface),
        ("focus on card", Focus, Card),
        ("switch on surface", SwitchOn, Surface),
        ("knob on switch", SwitchKnobOn, SwitchOn),
        ("knob on track", TextSecondary, Track),
        ("warning on card", Warning, Card),
        ("critical on card", Critical, Card),
        ("cpu on card", Cpu, Card),
        ("memory on card", Memory, Card),
        ("gpu on card", Gpu, Card),
        ("disk on card", Disk, Card),
        ("network on card", Network, Card),
        ("battery on card", Battery, Card),
        ("temperature on card", Temperature, Card)
    ];

    // The color seen where top, with its alpha, is laid over an opaque bottom.
    public static uint Over(uint top, uint bottom)
    {
        var alpha = (top >> 24) / 255.0;
        var result = 0xFF000000u;
        for (var shift = 0; shift <= 16; shift += 8)
        {
            var upper = (top >> shift) & 0xFF;
            var lower = (bottom >> shift) & 0xFF;
            result |= (uint)Math.Round(upper * alpha + lower * (1 - alpha)) << shift;
        }

        return result;
    }

    // WCAG 2.x contrast ratio of two opaque colors, from 1 to 21.
    public static double Contrast(uint a, uint b)
    {
        var x = Luminance(a);
        var y = Luminance(b);
        return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
    }

    private static double Luminance(uint rgb)
    {
        return 0.2126 * Channel(rgb >> 16) + 0.7152 * Channel(rgb >> 8) + 0.0722 * Channel(rgb);
    }

    private static double Channel(uint value)
    {
        var c = (value & 0xFF) / 255.0;
        return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
    }
}
