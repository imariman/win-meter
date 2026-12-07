using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinMeter.Ui;

/// <summary>
/// Finds Explorer's taskbars and reads their state. Every position is in
/// physical pixels, the same space Explorer works in.
/// </summary>
internal static class Taskbars
{
    // With "Show my taskbar on all displays" on, every extra display gets a
    // Shell_SecondaryTrayWnd of its own.
    private const string MainClass = "Shell_TrayWnd";
    private const string SecondaryClass = "Shell_SecondaryTrayWnd";
    private const int ExtendedStyleIndex = -20;
    private const long TopmostStyle = 0x00000008;
    private const int MostTaskbars = 32;

    // The main taskbar has a notification area; an extra display's taskbar may
    // have a clock window instead, as on Windows 10.
    private static readonly string[] TrayClasses = { "TrayNotifyWnd", "ClockButton" };

    /// <summary>The main taskbar first, then one per extra display.</summary>
    public static List<IntPtr> Find()
    {
        var found = new List<IntPtr>();
        var main = FindWindowEx(IntPtr.Zero, IntPtr.Zero, MainClass, null);
        if (main != IntPtr.Zero)
        {
            found.Add(main);
        }

        var other = IntPtr.Zero;
        while (found.Count < MostTaskbars && (other = FindWindowEx(IntPtr.Zero, other, SecondaryClass, null)) != IntPtr.Zero)
        {
            found.Add(other);
        }

        return found;
    }

    /// <summary>The taskbar's bounds, or false when it is gone or hidden.</summary>
    public static bool TryGetBounds(IntPtr taskbar, out System.Drawing.Rectangle bounds)
    {
        bounds = System.Drawing.Rectangle.Empty;
        if (!IsWindow(taskbar) || !IsWindowVisible(taskbar) || !GetWindowRect(taskbar, out var rect))
        {
            return false;
        }

        bounds = System.Drawing.Rectangle.FromLTRB(rect.Left, rect.Top, rect.Right, rect.Bottom);
        return true;
    }

    /// <summary>
    /// True while Explorer has dropped the taskbar out of the topmost band. It
    /// does that, per display, when a fullscreen window opens there, right
    /// before it sends ABN_FULLSCREENAPP, and lifts it back when the window
    /// closes.
    /// </summary>
    public static bool IsLowered(IntPtr taskbar)
    {
        return (GetWindowLongPtr(taskbar, ExtendedStyleIndex).ToInt64() & TopmostStyle) == 0;
    }

    /// <summary>
    /// Left edge of the window that holds the taskbar's notification area or
    /// clock, or null when the taskbar has none, as on an extra display on
    /// Windows 11.
    /// </summary>
    public static int? TrayWindowLeft(IntPtr taskbar)
    {
        foreach (var name in TrayClasses)
        {
            var tray = FindWindowEx(taskbar, IntPtr.Zero, name, null);
            if (tray != IntPtr.Zero && IsWindowVisible(tray) && GetWindowRect(tray, out var rect) && rect.Right > rect.Left)
            {
                return rect.Left;
            }
        }

        return null;
    }

    /// <summary>The scale of the taskbar's display, 1 at 100%.</summary>
    public static double Scale(IntPtr taskbar)
    {
        var dpi = GetDpiForWindow(taskbar);
        return dpi == 0 ? 1 : dpi / 96d;
    }

    private static IntPtr GetWindowLongPtr(IntPtr handle, int index)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr64(handle, index) : new IntPtr(GetWindowLong32(handle, index));
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr childAfter, string className, string? windowName);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr window);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr window, out Rect32 rect);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr handle, int index);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
