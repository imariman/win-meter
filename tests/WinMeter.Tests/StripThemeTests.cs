using WinMeter.Ui;

namespace WinMeter.Tests;

public class StripThemeTests
{
    public static TheoryData<string> Palettes => new() { nameof(StripColors.Dark), nameof(StripColors.Light) };

    // ThemeChoice is internal, so the cases name it by its saved name.
    [Theory]
    [InlineData("light", "light")]
    [InlineData("LIGHT", "light")]
    [InlineData(" dark ", "dark")]
    [InlineData("system", "system")]
    [InlineData("auto", "system")]
    public void ParsesThemeNames(string text, string expected)
    {
        Assert.True(ThemeChoices.TryParse(text, out var choice));
        Assert.Equal(expected, ThemeChoices.Name(choice));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ligth")]
    [InlineData("--once")]
    public void RejectsOtherText(string? text)
    {
        Assert.False(ThemeChoices.TryParse(text, out _));
    }

    [Fact]
    public void SavedNameReadsBack()
    {
        foreach (var choice in Enum.GetValues<ThemeChoice>())
        {
            Assert.True(ThemeChoices.TryParse(ThemeChoices.Name(choice), out var read));
            Assert.Equal(choice, read);
        }
    }

    [Theory]
    [InlineData(new[] { "--theme", "light" }, "light")]
    [InlineData(new[] { "--theme=dark" }, "dark")]
    [InlineData(new[] { "--THEME=Light" }, "light")]
    [InlineData(new[] { "--once", "--theme", "system" }, "system")]
    [InlineData(new[] { "--theme", "light", "--theme=dark" }, "dark")]
    public void ReadsTheThemeArgument(string[] args, string expected)
    {
        var choice = ThemeChoices.FromArguments(args, out var invalid);
        Assert.NotNull(choice);
        Assert.Equal(expected, ThemeChoices.Name(choice.Value));
        Assert.Null(invalid);
    }

    [Theory]
    [InlineData(new[] { "--theme", "ligth" }, "ligth")]
    [InlineData(new[] { "--theme=" }, "")]
    [InlineData(new[] { "--theme" }, "")]
    [InlineData(new[] { "--theme", "dark", "--theme", "blue" }, "blue")]
    public void ReportsABadThemeArgument(string[] args, string expected)
    {
        Assert.Null(ThemeChoices.FromArguments(args, out var invalid));
        Assert.Equal(expected, invalid);
    }

    [Fact]
    public void NoThemeArgumentLeavesTheSavedChoice()
    {
        Assert.Null(ThemeChoices.FromArguments(["--once", "--themes", "light"], out var invalid));
        Assert.Null(invalid);
    }

    // WCAG AA for text of this size.
    [Theory]
    [MemberData(nameof(Palettes))]
    public void EveryTextColorKeepsFourAndAHalfToOne(string palette)
    {
        var colors = Palette(palette);
        foreach (var (name, color) in colors.TextColors)
        {
            Assert.True(Contrast(color, colors.Background) >= 4.5, $"{palette} {name} on the background: {Contrast(color, colors.Background):0.00}");
            Assert.True(Contrast(color, colors.Hover) >= 4.5, $"{palette} {name} on the hover fill: {Contrast(color, colors.Hover):0.00}");
        }
    }

    // WCAG AAA for the names of the tooltip rows, which sit on the background.
    [Theory]
    [MemberData(nameof(Palettes))]
    public void MutedTextKeepsSevenToOneAndIsQuieterThanText(string palette)
    {
        var colors = Palette(palette);
        Assert.True(Contrast(colors.Muted, colors.Background) >= 7, $"{palette} muted text on the background: {Contrast(colors.Muted, colors.Background):0.00}");
        Assert.True(Contrast(colors.Muted, colors.Background) < Contrast(colors.Text, colors.Background), $"{palette} muted text is as strong as text");
    }

    [Theory]
    [MemberData(nameof(Palettes))]
    public void HoverFillShowsAgainstTheBackground(string palette)
    {
        var colors = Palette(palette);
        Assert.True(Contrast(colors.Hover, colors.Background) >= 1.15, $"{palette} hover: {Contrast(colors.Hover, colors.Background):0.00}");
    }

    [Theory]
    [MemberData(nameof(Palettes))]
    public void WarningColorsDifferFromNormalText(string palette)
    {
        var colors = Palette(palette);
        Assert.True(Contrast(colors.High, colors.Text) >= 1.5, $"{palette} High against text");
        Assert.True(Contrast(colors.Critical, colors.Text) >= 1.5, $"{palette} Critical against text");
        Assert.True(Contrast(colors.High, colors.Critical) >= 1.2, $"{palette} High against Critical");
    }

    [Fact]
    public void ContrastMatchesTheWcagFormula()
    {
        Assert.Equal(21, Contrast(0x000000, 0xFFFFFF), 2);
        Assert.Equal(1, Contrast(0x777777, 0x777777), 2);
        Assert.Equal(4.48, Contrast(0x777777, 0xFFFFFF), 2);
    }

    private static StripColors Palette(string name)
    {
        return name == nameof(StripColors.Dark) ? StripColors.Dark : StripColors.Light;
    }

    private static double Contrast(uint a, uint b)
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
