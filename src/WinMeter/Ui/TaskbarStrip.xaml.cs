using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;
using WinMeter.Metrics;

namespace WinMeter.Ui;

public partial class TaskbarStrip : Window
{
    private const int ExtendedStyleIndex = -20;
    private const int ToolWindowStyle = 0x00000080;
    private const int NoActivateStyle = 0x08000000;
    private const int MouseActivateMessage = 0x0021;
    private const int MouseActivateNoActivate = 3;
    private const uint NoSize = 0x0001;
    private const uint NoZOrder = 0x0004;
    private const uint NoActivate = 0x0010;
    private const uint ForegroundChanged = 0x0003;
    private const uint OutOfContext = 0x0000;
    private const uint SkipOwnProcess = 0x0002;
    private const uint WindowAbove = 3;
    private const uint AppBarNew = 0x00000000;
    private const uint AppBarRemove = 0x00000001;
    private const long FullscreenAppNotification = 2;
    private const int SettingChangeMessage = 0x001A;
    private const int DisplayChangeMessage = 0x007E;
    private const string TextKey = "StripText";
    private const string HighKey = "StripHigh";
    private const string CriticalKey = "StripCritical";
    private static readonly IntPtr TopmostBand = new(-1);

    // Explorer broadcasts this after it (re)creates the taskbar; app bars
    // registered with the previous instance have to register again.
    private static readonly uint TaskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");
    private static readonly uint AppBarCallbackMessage = RegisterWindowMessage("WinMeter.AppBar");

    private delegate IntPtr WndProcDelegate(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    private delegate void WinEventDelegate(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint thread, uint time);

    private WndProcDelegate? _wndProc;
    private IntPtr _previousProc;

    // After a shell event the strip is placed at once and once more shortly
    // after, because the shell may still be reordering its own windows.
    private readonly DispatcherTimer _settle = new() { Interval = TimeSpan.FromMilliseconds(250) };
    private WinEventDelegate? _foregroundProc;
    private IntPtr _foregroundHook;
    // The window the shell knows as an app bar, kept so the strip can leave the
    // list with the handle it joined with.
    private IntPtr _appBar;
    private bool _closed;
    private StripPalette? _palette;
    private readonly Dictionary<TextBlock, string> _levels = new();

    // The taskbar this strip sits on: the main one or one on an extra display.
    private readonly IntPtr _taskbar;
    private readonly TaskbarTray _tray;
    private readonly FullscreenSignal _fullscreen = new();

    private Snapshot? _shown;
    private readonly StripTips _tips;

    public event EventHandler? OpenRequested;

    public event EventHandler<MeterKind>? MeterRequested;

    public event EventHandler? MenuRequested;

    /// <summary>
    /// A fullscreen window opened or closed, Explorer restarted, or a display
    /// changed. Other strips may need to look again too.
    /// </summary>
    public event EventHandler? ShellChanged;

    public TaskbarStrip(IntPtr taskbar)
    {
        _taskbar = taskbar;
        _tray = new TaskbarTray(taskbar, Dispatcher, Settle);
        InitializeComponent();
        ApplyTheme();
        _settle.Tick += (_, _) =>
        {
            _settle.Stop();
            Place();
        };

        _tips = new StripTips(this);
        _tips.Attach(MenuHit);
        _tips.Attach(CpuHit, MeterKind.Cpu);
        _tips.Attach(RamHit, MeterKind.Memory);
        _tips.Attach(GpuHit, MeterKind.Gpu);
        _tips.Attach(SsdHit, MeterKind.Disk);
        _tips.Attach(NetHit, MeterKind.Network);
        _tips.Attach(BatHit, MeterKind.Battery);
        _tips.Attach(TmpHit, MeterKind.Temperature);
    }

    public void Apply(Snapshot snapshot)
    {
        ApplyTheme();
        _shown = snapshot;
        CpuValue.Text = Format.Percent(snapshot.CpuPercent);
        RamValue.Text = Format.Percent(snapshot.RamPercent);
        SsdValue.Text = Format.Percent(snapshot.DiskUsedPercent);
        GpuValue.Text = snapshot.GpuReady ? Format.Percent(snapshot.GpuPercent) : "—";
        Paint(CpuValue, snapshot.CpuPercent);
        Paint(RamValue, snapshot.RamPercent);
        Paint(SsdValue, snapshot.DiskUsedPercent);
        Paint(GpuValue, snapshot.GpuReady ? snapshot.GpuPercent : 0);
        NetValue.Text = MeterText.StripNet(snapshot);
        PaintLevel(NetValue, MeterText.ConnectionLevel(snapshot));
        if (snapshot.BatteryPresent)
        {
            BatValue.Text = Format.Percent(snapshot.BatteryPercent);
            PaintBattery(BatValue, snapshot.BatteryPercent, snapshot.BatteryCharging);
        }

        if (snapshot.TempReady)
        {
            TmpValue.Text = Format.Degrees(snapshot.TempCelsius);
            Paint(TmpValue, snapshot.TempCelsius);
        }

        ApplyVisibility();
        _tips.Apply(snapshot);
    }

    public void ApplyVisibility()
    {
        CpuHit.Visibility = Shown(MeterKind.Cpu);
        RamHit.Visibility = Shown(MeterKind.Memory);
        GpuHit.Visibility = Shown(MeterKind.Gpu);
        SsdHit.Visibility = Shown(MeterKind.Disk);
        NetHit.Visibility = Shown(MeterKind.Network);
        BatHit.Visibility = _shown?.BatteryPresent == true && StripPreferences.Shows(MeterKind.Battery) ? Visibility.Visible : Visibility.Collapsed;
        TmpHit.Visibility = _shown?.TempReady == true && StripPreferences.Shows(MeterKind.Temperature) ? Visibility.Visible : Visibility.Collapsed;
        UpdateLayout();
        Place();
    }

    private void Paint(TextBlock value, double percent)
    {
        PaintLevel(value, LoadLevel.For(percent));
    }

    private void PaintBattery(TextBlock value, double percent, bool charging)
    {
        PaintLevel(value, LoadLevel.ForBattery(percent, charging));
    }

    // A resource reference, not a brush, so a palette switch repaints the
    // value. It is set again only when the level changes.
    private void PaintLevel(TextBlock value, string level)
    {
        var key = level switch
        {
            LoadLevel.Critical => CriticalKey,
            LoadLevel.High => HighKey,
            _ => TextKey
        };
        if (_levels.TryGetValue(value, out var shown) && shown == key)
        {
            return;
        }

        _levels[value] = key;
        value.SetResourceReference(TextBlock.ForegroundProperty, key);
    }

    // Follows the taskbar's light or dark theme, a theme saved with --theme,
    // or the high-contrast colors. Runs on every sample as well as on the
    // theme broadcast, and does nothing while the palette stays the same.
    internal void ApplyTheme()
    {
        var palette = StripTheme.Current();
        if (ReferenceEquals(palette, _palette))
        {
            return;
        }

        _palette = palette;
        Resources["StripBackground"] = palette.Background;
        Resources["StripHover"] = palette.Hover;
        Resources[TextKey] = palette.Text;
        Resources["StripMuted"] = palette.Muted;
        Resources["StripOutline"] = palette.Outline;
        Resources[HighKey] = palette.High;
        Resources[CriticalKey] = palette.Critical;
        Resources["StripCpu"] = palette.Cpu;
        Resources["StripMemory"] = palette.Memory;
        Resources["StripGpu"] = palette.Gpu;
        Resources["StripDisk"] = palette.Disk;
        Resources["StripNetwork"] = palette.Network;
        Resources["StripBattery"] = palette.Battery;
        Resources["StripTemperature"] = palette.Temperature;
    }

    private static Visibility Shown(MeterKind kind)
    {
        return StripPreferences.Shows(kind) ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Place()
    {
        if (_closed)
        {
            return;
        }

        // Positions are physical pixels. WinMeter is per-monitor DPI aware like
        // Explorer, so they hold on every display whatever its scale.
        if (!Taskbars.TryGetBounds(_taskbar, out var bar) || IsCovered(bar) || _tray.Left(bar) is not int trayLeft)
        {
            if (IsVisible)
            {
                Hide();
            }

            return;
        }

        UpdateLayout();
        var corner = StripLayout.Position(bar, trayLeft, ActualWidth > 1 ? ActualWidth : 320, Height, Taskbars.Scale(_taskbar));
        var handle = new WindowInteropHelper(this).EnsureHandle();
        SetWindowPos(handle, IntPtr.Zero, corner.X, corner.Y, 0, 0, NoSize | NoZOrder | NoActivate);
        var scale = Taskbars.Scale(_taskbar);
        _tips.Fit((corner.Y - bar.Top) / scale, (bar.Bottom - corner.Y) / scale - Height);
        var appeared = !IsVisible;
        if (appeared)
        {
            Show();
        }

        // The taskbar lifts itself to the top of the topmost band whenever it is
        // clicked or activated, which covers the strip. Lift the strip back only
        // then, so it does not fight other topmost windows such as tooltips.
        if (appeared || IsBelow(handle, _taskbar))
        {
            SetWindowPos(handle, TopmostBand, corner.X, corner.Y, 0, 0, NoSize | NoActivate);
        }
    }

    // The strip hides with a vertical or auto-hidden taskbar, and with a taskbar
    // Explorer has lowered for a fullscreen window on its display.
    private bool IsCovered(System.Drawing.Rectangle bar)
    {
        // The display under the taskbar's top edge: an auto-hidden taskbar can
        // lie mostly on a neighbouring display, which FromHandle would pick.
        var display = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(bar.Left + bar.Width / 2, bar.Top)).Bounds;
        return StripLayout.Unfit(bar, display) || _fullscreen.Hides(Taskbars.IsLowered(_taskbar));
    }

    private static bool IsBelow(IntPtr window, IntPtr other)
    {
        var above = GetWindow(window, WindowAbove);
        for (var i = 0; above != IntPtr.Zero && i < 4096; i++)
        {
            if (above == other)
            {
                return true;
            }

            above = GetWindow(above, WindowAbove);
        }

        return false;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        var style = GetWindowLongPtr(handle, ExtendedStyleIndex);
        SetWindowLongPtr(handle, ExtendedStyleIndex, new IntPtr(style.ToInt64() | ToolWindowStyle | NoActivateStyle));
        _wndProc = FilterActivation;
        _previousProc = SetWindowLongPtr(handle, -4, Marshal.GetFunctionPointerForDelegate(_wndProc));
        var source = HwndSource.FromHwnd(handle);
        source?.AddHook(KeepClickWithoutActivation);
        source?.AddHook(OnShellMessage);

        // The shell tells app bars when a fullscreen window (video, game,
        // slideshow) opens or closes; that is the same moment it drops its own
        // taskbar behind that window. Registering without ABM_SETPOS reserves
        // no screen space: the strip only listens.
        RegisterAppBar(handle);

        // The taskbar lifts itself above the strip when it becomes active.
        _foregroundProc = OnForegroundChanged;
        _foregroundHook = SetWinEventHook(ForegroundChanged, ForegroundChanged, IntPtr.Zero, _foregroundProc, 0, 0, OutOfContext | SkipOwnProcess);
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        _tray.Forget();
        Settle();
    }

    // The strip leaves the shell's app bar list while its window still exists;
    // by OnClosed WPF has destroyed it. Nothing here cancels the close.
    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel)
        {
            RemoveAppBar();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _closed = true;
        _settle.Stop();
        if (_foregroundHook != IntPtr.Zero)
        {
            UnhookWinEvent(_foregroundHook);
            _foregroundHook = IntPtr.Zero;
        }

        // A close that skipped OnClosing still names the window it registered.
        RemoveAppBar();
        base.OnClosed(e);
    }

    private void RegisterAppBar(IntPtr handle)
    {
        var data = new AppBarData { Size = Marshal.SizeOf<AppBarData>(), Window = handle, CallbackMessage = AppBarCallbackMessage };
        // ABM_NEW also fails for a window already on the list, so a failure
        // keeps the handle: removing one the shell no longer has is harmless.
        if (SHAppBarMessage(AppBarNew, ref data) != UIntPtr.Zero)
        {
            _appBar = handle;
        }
    }

    private void RemoveAppBar()
    {
        if (_appBar == IntPtr.Zero)
        {
            return;
        }

        var data = new AppBarData { Size = Marshal.SizeOf<AppBarData>(), Window = _appBar };
        SHAppBarMessage(AppBarRemove, ref data);
        _appBar = IntPtr.Zero;
    }

    private IntPtr OnShellMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == (int)AppBarCallbackMessage && wParam.ToInt64() == FullscreenAppNotification)
        {
            // A fullscreen window opened or closed. The shell may tell only the
            // app bars on that display, so every strip looks again.
            Settle();
            ShellChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (message == (int)TaskbarCreatedMessage)
        {
            // Explorer restarted; the new shell knows nothing about this app bar.
            RegisterAppBar(window);
            _tray.Forget();
            Settle();
            ShellChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (message == DisplayChangeMessage)
        {
            // A display came, went, or changed size: taskbars may follow.
            _tray.Forget();
            Settle();
            ShellChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (message == SettingChangeMessage && IsColorSetChange(wParam, lParam))
        {
            // Windows switched between light and dark. The broadcast is sent,
            // so return to the sender first and repaint afterwards.
            Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(ApplyTheme));
        }

        return IntPtr.Zero;
    }

    // lParam is a string only when wParam is 0; for SPI_* notifications it is
    // something else and must not be read.
    private static bool IsColorSetChange(IntPtr wParam, IntPtr lParam)
    {
        return wParam == IntPtr.Zero
            && lParam != IntPtr.Zero
            && string.Equals(Marshal.PtrToStringUni(lParam), "ImmersiveColorSet", StringComparison.Ordinal);
    }

    private void OnForegroundChanged(IntPtr hook, uint eventType, IntPtr window, int objectId, int childId, uint thread, uint time)
    {
        Settle();
    }

    internal void Settle()
    {
        if (_closed)
        {
            return;
        }

        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Place));
        _settle.Stop();
        _settle.Start();
    }

    private IntPtr FilterActivation(IntPtr window, int message, IntPtr wParam, IntPtr lParam)
    {
        if (message == MouseActivateMessage)
        {
            return new IntPtr(MouseActivateNoActivate);
        }

        return CallWindowProc(_previousProc, window, message, wParam, lParam);
    }

    private static IntPtr KeepClickWithoutActivation(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message != MouseActivateMessage)
        {
            return IntPtr.Zero;
        }

        handled = true;
        return new IntPtr(MouseActivateNoActivate);
    }

    public void Highlight(MeterKind? kind)
    {
        CpuHighlight.Opacity = kind == MeterKind.Cpu ? 1 : 0;
        RamHighlight.Opacity = kind == MeterKind.Memory ? 1 : 0;
        SsdHighlight.Opacity = kind == MeterKind.Disk ? 1 : 0;
        GpuHighlight.Opacity = kind == MeterKind.Gpu ? 1 : 0;
        NetHighlight.Opacity = kind == MeterKind.Network ? 1 : 0;
        BatHighlight.Opacity = kind == MeterKind.Battery ? 1 : 0;
        TmpHighlight.Opacity = kind == MeterKind.Temperature ? 1 : 0;
    }

    private void Logo_Click(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        Highlight(null);
        OpenRequested?.Invoke(this, EventArgs.Empty);
    }

    private void Segment_Click(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement { Tag: string name } && Enum.TryParse(name, out MeterKind kind))
        {
            MeterRequested?.Invoke(this, kind);
        }
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (!e.Handled)
        {
            OpenRequested?.Invoke(this, EventArgs.Empty);
        }

        base.OnMouseLeftButtonUp(e);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        MenuRequested?.Invoke(this, EventArgs.Empty);
        base.OnMouseRightButtonUp(e);
    }

    private static IntPtr GetWindowLongPtr(IntPtr handle, int index)
    {
        return IntPtr.Size == 8 ? GetWindowLongPtr64(handle, index) : new IntPtr(GetWindowLong32(handle, index));
    }

    private static IntPtr SetWindowLongPtr(IntPtr handle, int index, IntPtr value)
    {
        return IntPtr.Size == 8
            ? SetWindowLongPtr64(handle, index, value)
            : new IntPtr(SetWindowLong32(handle, index, value.ToInt32()));
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool SetWindowPos(IntPtr window, IntPtr insertAfter, int x, int y, int width, int height, uint flags);

    [DllImport("user32.dll")]
    private static extern IntPtr CallWindowProc(IntPtr previous, IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern IntPtr GetWindow(IntPtr window, uint command);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint RegisterWindowMessage(string name);

    [DllImport("shell32.dll")]
    private static extern UIntPtr SHAppBarMessage(uint message, ref AppBarData data);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventDelegate callback, uint processId, uint threadId, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong32(IntPtr handle, int index, int value);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr handle, int index, IntPtr value);

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect32
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct AppBarData
    {
        public int Size;
        public IntPtr Window;
        public uint CallbackMessage;
        public uint Edge;
        public Rect32 Bounds;
        public IntPtr Param;
    }
}
