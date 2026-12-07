using WinMeter.Ui;

namespace WinMeter.Tests;

public class DashboardColorsTests
{
    public static TheoryData<string> Palettes => new() { nameof(DashboardColors.Dark), nameof(DashboardColors.Light) };

    // Window, window text, highlight, highlight text and gray text of the Windows 11 contrast themes.
    public static TheoryData<string, uint, uint, uint, uint, uint> ContrastThemes => new()
    {
        { "Aquatic", 0xFF202020, 0xFFFFFFFF, 0xFF8EE3F0, 0xFF263B50, 0xFFA6A6A6 },
        { "Desert", 0xFFFFFAEF, 0xFF3D3D3D, 0xFF903909, 0xFFFFF5E3, 0xFF676767 },
        { "Dusk", 0xFF2D3236, 0xFFFFFFFF, 0xFFA1BFDE, 0xFF212D3B, 0xFFA6A6A6 },
        { "Night sky", 0xFF000000, 0xFFFFFFFF, 0xFFD6B4FD, 0xFF2B2B2B, 0xFFA6A6A6 }
    };

    // WCAG AA for text of this size.
    [Theory]
    [MemberData(nameof(Palettes))]
    public void EveryTextKeepsFourAndAHalfToOne(string palette)
    {
        foreach (var (name, text, fill) in Palette(palette).TextPairs)
        {
            var ratio = DashboardColors.Contrast(text, fill);
            Assert.True(ratio >= 4.5, $"{palette} {name}: {ratio:0.00}");
        }
    }

    // WCAG 1.4.11 for focus rings, switches, meters and chart lines.
    [Theory]
    [MemberData(nameof(Palettes))]
    public void EveryControlPartKeepsThreeToOne(string palette)
    {
        foreach (var (name, color, fill) in Palette(palette).GraphicPairs)
        {
            var ratio = DashboardColors.Contrast(color, fill);
            Assert.True(ratio >= 3, $"{palette} {name}: {ratio:0.00}");
        }
    }

    [Theory]
    [MemberData(nameof(Palettes))]
    public void TextColorsAreOpaque(string palette)
    {
        foreach (var (name, text, fill) in Palette(palette).TextPairs)
        {
            Assert.True(text >> 24 == 0xFF, $"{palette} {name}: the text is see-through");
            Assert.True(fill >> 24 == 0xFF, $"{palette} {name}: the fill is see-through");
        }
    }

    [Theory]
    [MemberData(nameof(Palettes))]
    public void HoverAndSelectionShow(string palette)
    {
        var colors = Palette(palette);
        Assert.True(DashboardColors.Contrast(DashboardColors.Over(colors.Hover, colors.Card), colors.Card) >= 1.1, $"{palette} hover on a card");
        Assert.True(DashboardColors.Contrast(DashboardColors.Over(colors.Hover, colors.Surface), colors.Surface) >= 1.1, $"{palette} hover on the surface");
        Assert.True(DashboardColors.Contrast(colors.Selected, colors.Card) >= 1.15, $"{palette} selected segment");
        Assert.True(DashboardColors.Contrast(colors.Raised, colors.Card) >= 1.05, $"{palette} chosen chip");
    }

    [Theory]
    [MemberData(nameof(Palettes))]
    public void WarningColorsDifferFromNormalText(string palette)
    {
        var colors = Palette(palette);
        Assert.True(DashboardColors.Contrast(colors.Warning, colors.TextPrimary) >= 1.5, $"{palette} warning against text");
        Assert.True(DashboardColors.Contrast(colors.Critical, colors.TextPrimary) >= 1.5, $"{palette} critical against text");
        Assert.True(DashboardColors.Contrast(colors.Warning, colors.Critical) >= 1.2, $"{palette} warning against critical");
    }

    // The two parts of WinMeter name a reading with the same color.
    [Theory]
    [MemberData(nameof(Palettes))]
    public void AccentsMatchTheStrip(string palette)
    {
        var colors = Palette(palette);
        var strip = palette == nameof(DashboardColors.Dark) ? StripColors.Dark : StripColors.Light;
        Assert.Equal(Opaque(strip.Cpu), colors.Cpu);
        Assert.Equal(Opaque(strip.Memory), colors.Memory);
        Assert.Equal(Opaque(strip.Gpu), colors.Gpu);
        Assert.Equal(Opaque(strip.Disk), colors.Disk);
        Assert.Equal(Opaque(strip.Network), colors.Network);
        Assert.Equal(Opaque(strip.Battery), colors.Battery);
        Assert.Equal(Opaque(strip.Temperature), colors.Temperature);
        Assert.Equal(Opaque(strip.High), colors.Warning);
        Assert.Equal(Opaque(strip.Critical), colors.Critical);
    }

    // The dark set is the dashboard as it looked before it had a light one.
    [Fact]
    public void DarkKeepsTheOriginalColors()
    {
        var dark = DashboardColors.Dark;
        var expected = new Dictionary<string, uint>
        {
            ["SurfaceBrush"] = 0xFF0F172A,
            ["CardBrush"] = 0xFF172136,
            ["CardBorderBrush"] = 0xFF243149,
            ["RaisedBrush"] = 0xFF22304A,
            ["RaisedBorderBrush"] = 0xFF3B4A63,
            ["TrackBrush"] = 0xFF26324A,
            ["DividerBrush"] = 0x1FFFFFFF,
            ["HoverBrush"] = 0x1FFFFFFF,
            ["SelectedBrush"] = 0xFF334155,
            ["TextPrimaryBrush"] = 0xFFF8FAFC,
            ["TextSecondaryBrush"] = 0xFFCBD5E1,
            ["TextMutedBrush"] = 0xFF94A3B8,
            ["TextDisabledBrush"] = 0xFF94A3B8,
            ["SelectedTextBrush"] = 0xFFF8FAFC,
            ["FocusBrush"] = 0xFF60A5FA,
            ["SwitchOnBrush"] = 0xFF3B82F6,
            ["SwitchKnobOnBrush"] = 0xFFF8FAFC,
            ["WarningBrush"] = 0xFFFBBF24,
            ["CriticalBrush"] = 0xFFF87171,
            ["CpuBrush"] = 0xFF60A5FA,
            ["MemoryBrush"] = 0xFF4ADE80,
            ["GpuBrush"] = 0xFFF472B6,
            ["DiskBrush"] = 0xFF2DD4BF,
            ["NetworkBrush"] = 0xFFA78BFA,
            ["BatteryBrush"] = 0xFFFB923C,
            ["TempBrush"] = 0xFFFB7185,
            ["ScrollThumbBrush"] = 0x33FFFFFF,
            ["ScrollThumbHoverBrush"] = 0x66FFFFFF,
            ["ChartGridBrush"] = 0x28FFFFFF,
            ["ChartGuideBrush"] = 0x16FFFFFF,
            ["ChartProbeBrush"] = 0x5AFFFFFF
        };

        Assert.Equal(expected, dark.Brushes.ToDictionary(entry => entry.Key, entry => entry.Color));
        Assert.Equal(0xFF334155u, dark.WindowBorder);
    }

    [Theory]
    [MemberData(nameof(Palettes))]
    public void EveryKeyIsListedOnce(string palette)
    {
        var keys = Palette(palette).Brushes.Select(entry => entry.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(keys, key => Assert.EndsWith("Brush", key));
    }

    [Theory]
    [MemberData(nameof(ContrastThemes))]
    public void HighContrastUsesOnlyTheThemesPairs(string theme, uint window, uint windowText, uint highlight, uint highlightText, uint grayText)
    {
        var colors = DashboardColors.HighContrast(window, windowText, highlight, highlightText, grayText);
        var allowed = new HashSet<(uint, uint)> { (windowText, window), (grayText, window), (highlightText, highlight) };
        foreach (var (name, text, fill) in colors.TextPairs)
        {
            Assert.True(allowed.Contains((text, fill)), $"{theme} {name}: {text:X8} on {fill:X8} is not a pair of the theme");
            Assert.True(DashboardColors.Contrast(text, fill) >= 4.5, $"{theme} {name}: {DashboardColors.Contrast(text, fill):0.00}");
        }

        foreach (var (name, color, fill) in colors.GraphicPairs)
        {
            Assert.True(DashboardColors.Contrast(color, fill) >= 3, $"{theme} {name}: {DashboardColors.Contrast(color, fill):0.00}");
        }

        Assert.Null(colors.WindowBorder);
    }

    [Fact]
    public void HighContrastPalettesWithTheSameColorsAreEqual()
    {
        var first = DashboardColors.HighContrast(0xFF000000, 0xFFFFFFFF, 0xFFD6B4FD, 0xFF2B2B2B, 0xFFA6A6A6);
        var second = DashboardColors.HighContrast(0xFF000000, 0xFFFFFFFF, 0xFFD6B4FD, 0xFF2B2B2B, 0xFFA6A6A6);
        var other = DashboardColors.HighContrast(0xFFFFFAEF, 0xFF3D3D3D, 0xFF903909, 0xFFFFF5E3, 0xFF676767);
        Assert.Equal(first, second);
        Assert.NotEqual(first, other);
        Assert.NotEqual(DashboardColors.Dark, DashboardColors.Light);
    }

    [Fact]
    public void OverBlendsByAlpha()
    {
        Assert.Equal(0xFF123456u, DashboardColors.Over(0xFF123456, 0xFFFFFFFF));
        Assert.Equal(0xFFFFFFFFu, DashboardColors.Over(0x00123456, 0xFFFFFFFF));
        Assert.Equal(0xFF808080u, DashboardColors.Over(0x80FFFFFF, 0xFF000000));
        Assert.Equal(0xFF333C4Eu, DashboardColors.Over(0x1FFFFFFF, 0xFF172136));
    }

    [Fact]
    public void ContrastMatchesTheWcagFormula()
    {
        Assert.Equal(21, DashboardColors.Contrast(0xFF000000, 0xFFFFFFFF), 2);
        Assert.Equal(1, DashboardColors.Contrast(0xFF777777, 0xFF777777), 2);
        Assert.Equal(4.48, DashboardColors.Contrast(0xFF777777, 0xFFFFFFFF), 2);
    }

    private static DashboardColors Palette(string name)
    {
        return name == nameof(DashboardColors.Dark) ? DashboardColors.Dark : DashboardColors.Light;
    }

    private static uint Opaque(uint rgb)
    {
        return 0xFF000000 | rgb;
    }
}
