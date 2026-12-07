using System;
using System.Runtime.InteropServices;

namespace WinMeter.Ui;

// The keyboard shortcut's way in: open the home screen by the notification area
// rather than at the mouse, which may be anywhere when a key opened it.
public partial class DashboardWindow
{
    private bool _byTray;

    public void ToggleFromHotkey()
    {
        if (IsVisible)
        {
            Dismiss();
            return;
        }

        ShowFromMenu(byTray: true);
    }

    /// <summary>
    /// Lines the dashboard up with the right end of the taskbar strip, which sits just
    /// left of the notification area. False when there is no taskbar to line up with.
    /// </summary>
    private bool PlaceByTray()
    {
        var taskbar = FindWindow("Shell_TrayWnd", null);
        var notify = taskbar == IntPtr.Zero ? IntPtr.Zero : FindWindowEx(taskbar, IntPtr.Zero, "TrayNotifyWnd", null);
        if (notify == IntPtr.Zero || !GetWindowRect(notify, out var tray))
        {
            return false;
        }

        UpdateLayout();
        var scale = Scale();
        var area = System.Windows.Forms.Screen.FromHandle(taskbar).WorkingArea;
        FitHome(area.Height / scale.Y);
        var width = ActualWidth > 1 ? ActualWidth : Width;
        var height = ActualHeight > 1 ? ActualHeight : 420;
        var left = area.Left / scale.X;
        var top = area.Top / scale.Y;
        var right = area.Right / scale.X;
        var bottom = area.Bottom / scale.Y;

        // The strip ends 6 px left of the notification area. A taskbar on the left or
        // right is handled by the clamp; one at the top puts the dashboard under it.
        var x = tray.Left / scale.X - 6 - width;
        var trayIsHigh = (tray.Top + tray.Bottom) / 2 < (area.Top + area.Bottom) / 2;
        var y = trayIsHigh ? top + 8 : bottom - height - 8;

        Left = Math.Max(left + 8, Math.Min(x, right - width - 8));
        Top = Math.Max(top + 8, Math.Min(y, bottom - height - 8));
        return true;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindow(string className, string? windowName);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string? windowName);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out TrayRect rect);

    [StructLayout(LayoutKind.Sequential)]
    private struct TrayRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
