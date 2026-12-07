namespace WinMeter.Ui;

/// <summary>
/// Where a tooltip goes relative to its reading: above the taskbar, or below it
/// when the taskbar is at the top of the display. Plain arithmetic, so it can be
/// tested for any taskbar height and scale.
/// </summary>
internal static class TipPlacement
{
    // DIPs between the taskbar's edge and the card.
    public const double Gap = 8;

    // DIPs of transparent margin around the card, kept for its shadow. StripTips.xaml matches it.
    public const double ShadowRoom = 10;

    /// <summary>
    /// The card's offsets from the reading's top-left corner, in device pixels, as
    /// WPF's custom popup placement takes them: X centers the card on the reading,
    /// Above and Below are the two places it can go. The popup and reading sizes are
    /// device pixels. roomAbove and roomBelow are the DIPs from the reading's top up
    /// to the taskbar's top edge and from its bottom down to the taskbar's bottom edge.
    /// </summary>
    public static (double X, double Above, double Below) Offsets(
        double popupWidth, double popupHeight, double readingWidth, double readingHeight,
        double scale, double roomAbove, double roomBelow)
    {
        var x = (readingWidth - popupWidth) / 2;
        var above = -popupHeight - (roomAbove + Gap - ShadowRoom) * scale;
        var below = readingHeight + (roomBelow + Gap - ShadowRoom) * scale;
        return (x, above, below);
    }
}
