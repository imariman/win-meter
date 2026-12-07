using System.Drawing;
using WinMeter.Ui;

namespace WinMeter.Tests;

public class StripLayoutTests
{
    // The strip's size in DIPs: 32 high, and about this wide with CPU and RAM.
    private const double Width = 313.6;
    private const double Height = 32;

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(1.75)]
    [InlineData(2.0)]
    public void MatchesThePlacementBeforePhysicalPixels(double scale)
    {
        // The strip used to be placed in DIPs, which WPF then scaled.
        var barHeight = (int)Math.Round(48 * scale);
        var bar = new Rectangle(0, 2000 - barHeight, 3000, barHeight);
        const int trayLeft = 2600;
        var oldX = Math.Max(trayLeft / scale - Width - 6, bar.Left / scale + 4) * scale;
        var oldY = (bar.Top / scale + (barHeight / scale - Height) / 2) * scale;

        var corner = StripLayout.Position(bar, trayLeft, Width, Height, scale);

        Assert.InRange(corner.X, oldX - 1, oldX + 1);
        Assert.InRange(corner.Y, oldY - 1, oldY + 1);
    }

    [Fact]
    public void SitsLeftOfTheTrayOnTheMainTaskbarAt125Percent()
    {
        // 1920 x 1080 at 125%: the taskbar is 60 px high and the tray starts at 1574.
        var corner = StripLayout.Position(new Rectangle(0, 1020, 1920, 60), 1574, Width, Height, 1.25);

        // 1574 - (313.6 + 6) * 1.25 = 1174.5, which WPF rounded up.
        Assert.Equal(new Point(1175, 1030), corner);
    }

    [Fact]
    public void UsesTheScaleOfItsOwnDisplay()
    {
        // An extra display at 150% beside a main one at 100%: taller taskbar, larger strip.
        var bar = new Rectangle(1920, 2088, 3840, 72);

        var corner = StripLayout.Position(bar, 1920 + 3600, Width, Height, 1.5);

        Assert.Equal(1920 + 3600 - 470 - 9, corner.X);
        Assert.Equal(2088 + 12, corner.Y);
    }

    [Fact]
    public void WorksLeftOfTheMainDisplay()
    {
        // Displays left of the main one have negative coordinates.
        var bar = new Rectangle(-1920, 1032, 1920, 48);

        var corner = StripLayout.Position(bar, -120, Width, Height, 1.0);

        Assert.Equal(new Point(-120 - 314 - 6, 1040), corner);
    }

    [Fact]
    public void StopsShortOfTheTaskbarStart()
    {
        var bar = new Rectangle(-1280, 984, 1280, 40);

        var corner = StripLayout.Position(bar, -1280 + 200, Width, Height, 1.0);

        Assert.Equal(-1280 + 4, corner.X);
    }

    [Fact]
    public void FitsOnlyAHorizontalVisibleTaskbar()
    {
        var display = new Rectangle(-1920, 0, 1920, 1080);

        Assert.False(StripLayout.Unfit(new Rectangle(-1920, 1032, 1920, 48), display));
        Assert.True(StripLayout.Unfit(new Rectangle(-1920, 0, 48, 1080), display), "vertical");
        Assert.True(StripLayout.Unfit(new Rectangle(-1920, 1070, 1920, 10), display), "too thin");
        Assert.True(StripLayout.Unfit(new Rectangle(-1920, 1078, 1920, 48), display), "auto-hidden");
    }

    [Fact]
    public void TrayInsetFindsTheLeftmostTrayItem()
    {
        // The Windows 11 tray items UI Automation reported for a 1920 px taskbar at 125%.
        var bar = new Rectangle(0, 1020, 1920, 60);
        var items = new[]
        {
            new RectangleF(1573, 1020, 40, 60),
            new RectangleF(1698, 1020, 30, 60),
            new RectangleF(1813, 1020, 87, 60),
            new RectangleF(1905, 1020, 15, 60),
        };

        Assert.Equal(1920 - 1573, StripLayout.TrayInset(bar, items));
    }

    [Fact]
    public void TrayInsetSkipsItemsOutsideTheTrayEnd()
    {
        // An extra display's taskbar with only a clock; noise elsewhere is ignored.
        var bar = new Rectangle(1920, 1032, 1920, 48);
        var items = new[]
        {
            new RectangleF(1960, 1032, 40, 48),
            new RectangleF(3000, 0, 40, 48),
            new RectangleF(3500, 1032, 0, 48),
            new RectangleF(3700, 1032, 110, 48),
        };

        Assert.Equal(3840 - 3700, StripLayout.TrayInset(bar, items));
        Assert.Equal(0, StripLayout.TrayInset(bar, []));
    }

    [Fact]
    public void FullscreenHidesOnlyAfterTheTaskbarWasSeenRaised()
    {
        var signal = new FullscreenSignal();

        Assert.False(signal.Hides(lowered: true));
        Assert.False(signal.Hides(lowered: false));
        Assert.True(signal.Hides(lowered: true));
        Assert.False(signal.Hides(lowered: false));
    }
}
