using WinMeter.Ui;

namespace WinMeter.Tests;

public class TipPlacementTests
{
    // Device pixels, as WPF hands them over.
    private const double PopupWidth = 287;
    private const double PopupHeight = 160;
    private const double ReadingWidth = 60;
    private const double ReadingHeight = 40;

    public static TheoryData<double, double> Rooms => new()
    {
        { 1, 0 },
        { 1, 8 },
        { 1.25, 8 },
        { 1.25, 20 },
        { 1.5, 4 },
        { 2, 12 }
    };

    [Theory]
    [MemberData(nameof(Rooms))]
    public void AboveLeavesTheGapOverTheTaskbar(double scale, double room)
    {
        var (_, above, _) = TipPlacement.Offsets(PopupWidth, PopupHeight, ReadingWidth, ReadingHeight, scale, room, 0);

        // The card is drawn inside a transparent margin kept for its shadow.
        var cardBottom = above + PopupHeight - TipPlacement.ShadowRoom * scale;
        var taskbarTop = -room * scale;
        Assert.Equal(TipPlacement.Gap * scale, taskbarTop - cardBottom, 6);
    }

    // A taskbar at the top of the display: the card goes under it, however tall it is.
    [Theory]
    [MemberData(nameof(Rooms))]
    public void BelowLeavesTheGapUnderTheTaskbar(double scale, double room)
    {
        var (_, _, below) = TipPlacement.Offsets(PopupWidth, PopupHeight, ReadingWidth, ReadingHeight, scale, 0, room);

        var cardTop = below + TipPlacement.ShadowRoom * scale;
        var taskbarBottom = ReadingHeight + room * scale;
        Assert.Equal(TipPlacement.Gap * scale, cardTop - taskbarBottom, 6);
    }

    [Fact]
    public void ATallerTaskbarMovesTheCardBelowIt()
    {
        var (_, _, thin) = TipPlacement.Offsets(PopupWidth, PopupHeight, ReadingWidth, ReadingHeight, 1.25, 0, 8);
        var (_, _, tall) = TipPlacement.Offsets(PopupWidth, PopupHeight, ReadingWidth, ReadingHeight, 1.25, 0, 20);
        Assert.Equal(12 * 1.25, tall - thin, 6);
    }

    [Fact]
    public void CardIsCenteredOnTheReading()
    {
        var (x, _, _) = TipPlacement.Offsets(PopupWidth, PopupHeight, ReadingWidth, ReadingHeight, 1.25, 8, 8);
        Assert.Equal(ReadingWidth / 2, x + PopupWidth / 2, 6);
    }
}
