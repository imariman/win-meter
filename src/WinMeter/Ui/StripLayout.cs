using System;
using System.Collections.Generic;
using System.Drawing;

namespace WinMeter.Ui;

/// <summary>
/// Where a strip goes on its taskbar. Plain arithmetic in physical pixels, with
/// no window or display behind it, so it can be tested for any layout and scale.
/// </summary>
internal static class StripLayout
{
    // In DIPs: the gap left of the notification area, and the room kept at the
    // taskbar's left end when the strip runs out of space.
    private const double TrayGap = 6;
    private const double StartGap = 4;

    /// <summary>
    /// Top-left corner of a strip <paramref name="width"/> by
    /// <paramref name="height"/> DIPs, at <paramref name="scale"/> (1 at 100%),
    /// just left of <paramref name="trayLeft"/> and centered on the taskbar.
    /// </summary>
    public static Point Position(Rectangle bar, int trayLeft, double width, double height, double scale)
    {
        var x = Math.Max(Round(trayLeft - (width + TrayGap) * scale), Round(bar.Left + StartGap * scale));
        var y = Round(bar.Top + (bar.Height - height * scale) / 2);
        return new Point(x, y);
    }

    /// <summary>True for a taskbar the strip does not fit: vertical, too thin, or auto-hidden off its display.</summary>
    public static bool Unfit(Rectangle bar, Rectangle display)
    {
        return bar.Width < bar.Height || bar.Height < 20 || bar.Top >= display.Bottom - 4;
    }

    /// <summary>
    /// Distance from the taskbar's right edge to the leftmost tray item in its
    /// right half (clock, notification bell, Show desktop), or 0 when there is none.
    /// </summary>
    public static int TrayInset(Rectangle bar, IEnumerable<RectangleF> trayItems)
    {
        var left = (float)bar.Right;
        foreach (var item in trayItems)
        {
            if (item.Width >= 1 && item.Height >= 1
                && item.Left >= bar.Left + bar.Width / 2f && item.Left < left
                && item.Top < bar.Bottom && item.Bottom > bar.Top)
            {
                left = item.Left;
            }
        }

        return bar.Right - (int)Math.Floor(left);
    }

    // Halves round up, as WPF did when the strip was placed in DIPs.
    private static int Round(double pixels)
    {
        return (int)Math.Floor(pixels + 0.5);
    }
}

/// <summary>
/// Explorer drops a taskbar out of the topmost band while a fullscreen window
/// covers its display, and lifts it back when the window closes. This turns that
/// into "hide the strip", trusting a lowered taskbar only once it has been seen
/// raised, so a taskbar that is never topmost cannot keep its strip hidden.
/// </summary>
internal sealed class FullscreenSignal
{
    private bool _seenRaised;

    public bool Hides(bool lowered)
    {
        _seenRaised |= !lowered;
        return lowered && _seenRaised;
    }
}
