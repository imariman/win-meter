using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using WinMeter.Metrics;

namespace WinMeter.Ui;

public partial class DashboardWindow : Window
{
    private const int ExtendedStyleIndex = -20;
    private const int ToolWindowStyle = 0x00000080;
    private const int CornerPreferenceAttribute = 33;
    private const int RoundCorners = 2;
    private const int BorderColorAttribute = 34;
    private const uint DefaultBorderColor = 0xFFFFFFFF; // DWMWA_COLOR_DEFAULT
    private const int SettingChangeMessage = 0x001A;
    private const int SystemColorChangeMessage = 0x0015;
    private const int ThemeChangedMessage = 0x031A;
    private const int HighContrastSetting = 0x0043; // SPI_SETHIGHCONTRAST
    private const string AccentKey = "FocusAccentBrush";
    private const double LargestHomeList = 520;
    private const double SmallestHomeList = 200;

    private bool _allowDeactivate;
    private DateTime _hiddenAt = DateTime.MinValue;
    private DateTime _suppressDismissUntil;
    private int _dialogs;
    private ProcessTarget? _menuTarget;
    private bool _exporting;
    private DashboardColors? _colors;
    private DashboardViewModel? _model;

    public event EventHandler? Dismissed;

    // The theme choice on the home screen changed; the strips follow it too.
    public event EventHandler? ThemeChanged;

    // Per-second samples of the last hour and one-minute averages of the last day, for Export history.
    internal Func<(Snapshot[] Seconds, Snapshot[] Minutes)>? HistorySource { get; set; }

    public DashboardWindow()
    {
        InitializeComponent();
        var version = typeof(DashboardWindow).Assembly.GetName().Version;
        VersionText.Text = version == null ? string.Empty : "v" + version.ToString(3);
        HeatAlertBox.ToolTip = Tray.HeatNotifier.RuleText;
        FocusChart.Probed += (_, index) => (DataContext as DashboardViewModel)?.Probe(index);
        DataContextChanged += (_, _) => Follow(DataContext as DashboardViewModel);
        ApplyTheme();
    }

    public void ToggleFromTray()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        if ((DateTime.UtcNow - _hiddenAt).TotalMilliseconds < 300)
        {
            return;
        }

        _byTray = false;
        ShowNearCursor();
    }

    public void ShowFromMenu(bool byTray = false)
    {
        // The save dialog is modal to the dashboard; the strip stays clickable meanwhile.
        if (_exporting)
        {
            return;
        }

        _byTray = byTray;
        ClearExportStatus();
        if (DataContext is DashboardViewModel model)
        {
            model.SetFocus(null);
        }

        if (IsVisible)
        {
            Activate();
            PlaceNearCursor();
            RefreshChrome();
            return;
        }

        ShowNearCursor();
    }

    public bool ShowMeter(MeterKind kind)
    {
        if (DataContext is not DashboardViewModel model || _exporting)
        {
            return false;
        }

        _byTray = false;
        ClearExportStatus();
        if (IsVisible && model.Focus == kind)
        {
            // The dashboard stays up while one of its dialogs is open, and so does the highlight.
            Dismiss();
            return IsVisible;
        }

        model.SetFocus(kind);
        if (IsVisible)
        {
            Activate();
            PlaceNearCursor();
            return true;
        }

        ShowNearCursor();
        return true;
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (IsVisible && _allowDeactivate)
        {
            KeepAboveTaskbar();
        }
    }

    // Opened from a strip on a display with another scale, the window changes
    // DPI after it was placed with the old one. Its size in DIPs stays the same,
    // so OnRenderSizeChanged does not run: place it again at the new scale.
    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        if (IsVisible)
        {
            PlaceNearCursor();
        }
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        var handle = new WindowInteropHelper(this).Handle;
        var preference = RoundCorners;
        DwmSetWindowAttribute(handle, CornerPreferenceAttribute, ref preference, sizeof(int));
        PaintBorder();
        var style = GetWindowLongPtr(handle, ExtendedStyleIndex);
        SetWindowLongPtr(handle, ExtendedStyleIndex, new IntPtr(style.ToInt64() | ToolWindowStyle));
        HwndSource.FromHwnd(handle)?.AddHook(OnMessage);
    }

    // Follows the saved theme choice, the Windows app mode, or a high-contrast
    // theme. Runs when Windows changes its colors and before each show, and
    // does nothing while the colors stay the same.
    internal void ApplyTheme()
    {
        var colors = DashboardTheme.Current();
        if (colors == _colors)
        {
            return;
        }

        _colors = colors;
        Resources.MergedDictionaries.Clear();
        Resources.MergedDictionaries.Add(DashboardTheme.Brushes(colors));

        // The process row menu's popup does not look up this window's resources.
        ProcessRowMenu.Resources.MergedDictionaries.Clear();
        ProcessRowMenu.Resources.MergedDictionaries.Add(DashboardTheme.Brushes(colors));
        ShowAccent();
        PaintBorder();
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == SystemColorChangeMessage
            || message == ThemeChangedMessage
            || (message == SettingChangeMessage && (wParam == new IntPtr(HighContrastSetting) || IsColorSetChange(wParam, lParam))))
        {
            // Windows switched between light and dark, or into or out of high contrast. The
            // broadcast is sent, so return to the sender first, and let WPF take in the new
            // system colors before reading them.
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

    private void PaintBorder()
    {
        var handle = new WindowInteropHelper(this).Handle;
        if (handle == IntPtr.Zero || _colors == null)
        {
            return;
        }

        // DWM takes a COLORREF, 0x00BBGGRR.
        var border = _colors.WindowBorder is uint argb
            ? (int)(((argb & 0xFF) << 16) | (argb & 0xFF00) | ((argb >> 16) & 0xFF))
            : unchecked((int)DefaultBorderColor);
        DwmSetWindowAttribute(handle, BorderColorAttribute, ref border, sizeof(int));
    }

    private void Follow(DashboardViewModel? model)
    {
        if (_model != null)
        {
            _model.PropertyChanged -= OnModelChanged;
        }

        _model = model;
        if (_model != null)
        {
            _model.PropertyChanged += OnModelChanged;
        }

        ShowAccent();
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(DashboardViewModel.Focus))
        {
            ShowAccent();
        }
    }

    // The detail screen's chart and process meters take the accent of its reading.
    private void ShowAccent()
    {
        var key = _model?.Focus switch
        {
            MeterKind.Memory => "MemoryBrush",
            MeterKind.Gpu => "GpuBrush",
            MeterKind.Disk => "DiskBrush",
            MeterKind.Network => "NetworkBrush",
            MeterKind.Battery => "BatteryBrush",
            MeterKind.Temperature => "TempBrush",
            _ => "CpuBrush"
        };
        Resources[AccentKey] = Resources[key];
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (!_allowDeactivate || !IsVisible || DateTime.UtcNow < _suppressDismissUntil || PointerIsOverStrip())
        {
            return;
        }

        Dismiss();
    }

    private bool PointerIsOverStrip()
    {
        var cursor = System.Windows.Forms.Cursor.Position;
        var under = WindowFromPoint(new NativePoint(cursor.X, cursor.Y));
        if (under == IntPtr.Zero)
        {
            return false;
        }

        var root = GetAncestor(under, 2);
        if (root == IntPtr.Zero)
        {
            root = under;
        }

        var self = new WindowInteropHelper(this).Handle;
        GetWindowThreadProcessId(root, out var processId);
        return root != self && processId == (uint)Environment.ProcessId;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Dismiss();
        }

        base.OnKeyDown(e);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Dismiss();
    }

    private void Dismiss()
    {
        // A dialog owned by the dashboard, the save dialog included, takes activation
        // from it. Stay up behind it, and until the export has its result.
        if (!IsVisible || _dialogs > 0 || _exporting)
        {
            return;
        }

        Hide();
        _hiddenAt = DateTime.UtcNow;
        Dismissed?.Invoke(this, EventArgs.Empty);
    }

    private void ShowNearCursor()
    {
        ApplyTheme();
        _allowDeactivate = false;
        ClearExportStatus();
        _suppressDismissUntil = DateTime.UtcNow.AddMilliseconds(500);
        PlaceNearCursor();
        Show();
        Activate();
        UpdateLayout();
        PlaceNearCursor();
        _allowDeactivate = true;
        RefreshChrome();
        AnimateIn();
    }

    private void AnimateIn()
    {
        // Respect the Windows "Animation effects" setting.
        if (!SystemParameters.ClientAreaAnimation)
        {
            return;
        }

        var duration = TimeSpan.FromMilliseconds(180);
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration) { EasingFunction = ease });
        RootOffset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(8, 0, duration) { EasingFunction = ease });
    }

    private void Range_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string tag } || !int.TryParse(tag, out var seconds))
        {
            return;
        }

        if (DataContext is DashboardViewModel model)
        {
            model.SetRange(seconds);
        }

        RefreshChrome();
    }

    private void Strip_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.CheckBox box || box.Tag is not string name || !Enum.TryParse(name, out MeterKind kind))
        {
            return;
        }

        StripPreferences.Set(kind, box.IsChecked == true);
    }

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement { Tag: string name } || !ThemeChoices.TryParse(name, out var choice))
        {
            return;
        }

        // When the choice cannot be saved, the buttons go back to the saved one.
        StripTheme.Save(choice);
        ApplyTheme();
        RefreshChrome();
        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Startup_Click(object sender, RoutedEventArgs e)
    {
        AutoStart.Set(StartupBox.IsChecked == true);
    }

    // Each switch then shows the file as it is, so one Windows refused to write or delete flips back.
    private void StartMenu_Click(object sender, RoutedEventArgs e)
    {
        AppLinks.SetStartMenu(StartMenuBox.IsChecked == true);
        StartMenuBox.IsChecked = AppLinks.InStartMenu;
    }

    private void Desktop_Click(object sender, RoutedEventArgs e)
    {
        AppLinks.SetDesktop(DesktopBox.IsChecked == true);
        DesktopBox.IsChecked = AppLinks.OnDesktop;
    }

    private void HeatAlert_Click(object sender, RoutedEventArgs e)
    {
        AlertPreferences.SetWarnWhenHot(HeatAlertBox.IsChecked == true);
    }

    private void Exit_Click(object sender, RoutedEventArgs e)
    {
        System.Windows.Application.Current?.Shutdown();
    }

    private async void Export_Click(object sender, RoutedEventArgs e)
    {
        if (HistorySource == null || _exporting)
        {
            return;
        }

        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Export history",
            FileName = HistoryExport.DefaultFileName(DateTime.Now),
            DefaultExt = ".csv",
            AddExtension = true,
            Filter = "CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            OverwritePrompt = true,
            DefaultDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)
        };

        // Until the file is written: the dashboard stays open and in place, and the strip
        // cannot switch it to a detail view, where the result would not be seen.
        _exporting = true;
        try
        {
            ClearExportStatus();
            var chosen = dialog.ShowDialog(this);

            // Take the focus back, so clicking elsewhere closes the dashboard as usual.
            if (IsVisible && !IsActive)
            {
                Activate();
            }

            if (chosen == true)
            {
                await SaveAsync(dialog.FileName);
            }
        }
        finally
        {
            _exporting = false;
        }
    }

    private async Task SaveAsync(string path)
    {
        // Copy here, write on a pool thread: a slow, network or OneDrive folder must not
        // stall this dispatcher, which also runs the strip's updates.
        var (seconds, minutes) = HistorySource!();
        ShowExportStatus("Saving\u2026", "TextMutedBrush");
        try
        {
            var rows = await Task.Run(() => HistoryExport.Save(path, seconds, minutes));
            ShowExportStatus("Saved " + rows.ToString("N0", System.Globalization.CultureInfo.CurrentCulture) + " rows to " + Path.GetFileName(path), "TextMutedBrush");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or System.Security.SecurityException)
        {
            ShowExportStatus("Could not save the history. " + ex.Message, "CriticalBrush");
        }
    }

    private void ShowExportStatus(string text, string brushKey)
    {
        ExportStatus.Text = text;
        ExportStatus.SetResourceReference(System.Windows.Controls.TextBlock.ForegroundProperty, brushKey);
        ExportStatus.Visibility = Visibility.Visible;
        UpdateLayout();
        UIElementAutomationPeer.CreatePeerForElement(ExportStatus)?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }

    private void ClearExportStatus()
    {
        ExportStatus.Visibility = Visibility.Collapsed;
        ExportStatus.Text = string.Empty;
    }

    private void Breakdown_ContextMenuOpening(object sender, System.Windows.Controls.ContextMenuEventArgs e)
    {
        var row = (e.OriginalSource as FrameworkElement)?.DataContext as CoreLoad
            ?? (e.OriginalSource as FrameworkContentElement)?.DataContext as CoreLoad;
        if (row?.Pid is not int pid)
        {
            // Volumes and adapters share this list; only process rows have a menu.
            e.Handled = true;
            return;
        }

        // Read now: the rows refresh every second, and the menu acts on the one right-clicked.
        var target = ProcessTarget.Read(pid, row.Label, row.Created);
        if (!target.HasActions)
        {
            // Such as System, or a protected process with no readable path: nothing to click.
            e.Handled = true;
            return;
        }

        _menuTarget = target;
        EndTaskItem.Visibility = target.CanEnd ? Visibility.Visible : Visibility.Collapsed;
        EndTaskItem.IsEnabled = target.MayEnd;
        EndTaskItem.ToolTip = target.MayEnd ? null : "Windows does not let WinMeter end this process.";
        OpenLocationItem.IsEnabled = target.CanOpenLocation;
    }

    private void EndTask_Click(object sender, RoutedEventArgs e)
    {
        var target = _menuTarget;
        if (target == null || !target.CanEnd || !target.MayEnd)
        {
            return;
        }

        var question = "End " + target.Title + "?" + Environment.NewLine + Environment.NewLine + "Any unsaved work in it will be lost.";
        if (Prompt(question, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        var problem = target.End();
        if (problem != null)
        {
            Prompt(problem, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK);
        }
    }

    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        var target = _menuTarget;
        if (target == null || !target.CanOpenLocation)
        {
            return;
        }

        try
        {
            target.OpenLocation();
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            Prompt("WinMeter could not open File Explorer." + Environment.NewLine + Environment.NewLine + error.Message, MessageBoxButton.OK, MessageBoxImage.Warning, MessageBoxResult.OK);
        }
    }

    private MessageBoxResult Prompt(string text, MessageBoxButton buttons, MessageBoxImage icon, MessageBoxResult fallback)
    {
        _dialogs++;
        try
        {
            return MessageBox.Show(this, text, "WinMeter", buttons, icon, fallback);
        }
        finally
        {
            _dialogs--;

            // Deactivation is ignored while a dialog is open. If another app took over meanwhile,
            // hide now, once activation has settled.
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                if (_dialogs == 0 && IsVisible && !IsActive)
                {
                    Dismiss();
                }
            }));
        }
    }

    private void RefreshChrome()
    {
        if (DataContext is not DashboardViewModel model)
        {
            return;
        }

        RangeMinuteButton.IsChecked = model.RangeSeconds == 60;
        RangeTenButton.IsChecked = model.RangeSeconds == 600;
        RangeHourButton.IsChecked = model.RangeSeconds == 3600;
        RangeDayButton.IsChecked = model.RangeSeconds == 86400;
        var theme = StripTheme.Saved();
        ThemeSystemButton.IsChecked = theme == ThemeChoice.System;
        ThemeLightButton.IsChecked = theme == ThemeChoice.Light;
        ThemeDarkButton.IsChecked = theme == ThemeChoice.Dark;
        StartupBox.IsChecked = AutoStart.IsEnabled();
        StartMenuBox.IsChecked = AppLinks.InStartMenu;
        DesktopBox.IsChecked = AppLinks.OnDesktop;

        // A build from source would point the shortcuts at an exe that needs the .NET runtime installed.
        if (!AppLinks.TryGetPublishedExe(out _))
        {
            StartMenuBox.IsEnabled = DesktopBox.IsEnabled = false;
            StartMenuBox.ToolTip = DesktopBox.ToolTip = "Only the published WinMeter.exe makes shortcuts. This build runs from source.";
        }
        HeatAlertBox.IsChecked = AlertPreferences.WarnWhenHot;
    }

    // A size change keeps x, so the window does not move sideways under the pointer when a list
    // grows or shrinks. The bottom edge stays above the taskbar, as PlaceNearCursor puts it.
    private void KeepAboveTaskbar()
    {
        var scale = Scale();
        var area = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(this).Handle).WorkingArea;
        var top = area.Top / scale.Y;
        var bottom = area.Bottom / scale.Y;
        Top = Math.Max(top + 8, bottom - ActualHeight - 8);
    }

    private void PlaceNearCursor()
    {
        if (_byTray && PlaceByTray())
        {
            return;
        }

        UpdateLayout();
        var scale = Scale();
        var cursor = System.Windows.Forms.Cursor.Position;
        var area = System.Windows.Forms.Screen.FromPoint(cursor).WorkingArea;
        FitHome(area.Height / scale.Y);
        var width = ActualWidth > 1 ? ActualWidth : Width;
        var height = ActualHeight > 1 ? ActualHeight : 420;
        var x = cursor.X / scale.X - width + 28;
        var y = area.Bottom / scale.Y - height - 8;
        var left = area.Left / scale.X;
        var top = area.Top / scale.Y;
        var right = area.Right / scale.X;
        var bottom = area.Bottom / scale.Y;

        if (y < top)
        {
            y = cursor.Y / scale.Y + 12;
        }

        if (x < left + 8)
        {
            x = left + 8;
        }

        if (x + width > right - 8)
        {
            x = right - width - 8;
        }

        if (y + height > bottom - 8)
        {
            y = Math.Max(top + 8, bottom - height - 8);
        }

        Left = x;
        Top = y;
    }

    // The home screen's list is at most 520 high, and less on a short work area, such as
    // 1920 x 1080 at 150%: it scrolls, and the footer stays above the taskbar.
    private void FitHome(double areaHeight)
    {
        if (HomeScroll.Visibility != Visibility.Visible || ActualHeight <= 1)
        {
            return;
        }

        var rest = ActualHeight - HomeScroll.ActualHeight;
        var fit = Math.Clamp(Math.Floor(areaHeight - 16 - rest), SmallestHomeList, LargestHomeList);
        if (Math.Abs(fit - HomeScroll.MaxHeight) >= 1)
        {
            HomeScroll.MaxHeight = fit;
            UpdateLayout();
        }
    }

    private (double X, double Y) Scale()
    {
        var source = PresentationSource.FromVisual(this);
        if (source?.CompositionTarget != null)
        {
            var transform = source.CompositionTarget.TransformToDevice;
            return (transform.M11, transform.M22);
        }

        using var graphics = System.Drawing.Graphics.FromHwnd(IntPtr.Zero);
        return (graphics.DpiX / 96d, graphics.DpiY / 96d);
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

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(NativePoint point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr window, uint flags);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr handle, int attribute, ref int value, int size);

    [StructLayout(LayoutKind.Sequential)]
    private struct NativePoint
    {
        public int X;
        public int Y;

        public NativePoint(int x, int y)
        {
            X = x;
            Y = y;
        }
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
    private static extern int GetWindowLong32(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
    private static extern int SetWindowLong32(IntPtr handle, int index, int value);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern IntPtr GetWindowLongPtr64(IntPtr handle, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern IntPtr SetWindowLongPtr64(IntPtr handle, int index, IntPtr value);
}
