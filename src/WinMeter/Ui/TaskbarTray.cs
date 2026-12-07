using System;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Threading;

namespace WinMeter.Ui;

/// <summary>
/// Finds where one taskbar's notification area or clock starts, so the strip
/// can sit just left of it. The main taskbar keeps a window there. On Windows 11
/// a taskbar on an extra display draws its clock without one, so this asks UI
/// Automation instead, off the UI thread, and keeps the answer as a distance
/// from the taskbar's right edge.
/// </summary>
internal sealed class TaskbarTray
{
    // Every item of the Windows 11 tray (clock, notification bell, Show desktop)
    // carries this automation id and a class name with this prefix.
    private const string TrayItemId = "SystemTrayIcon";
    private const string TrayItemClass = "SystemTray.";

    // The clock grows and shrinks with the time it shows, so ask again now and then.
    private static readonly TimeSpan Fresh = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan Retry = TimeSpan.FromSeconds(5);

    private readonly IntPtr _taskbar;
    private readonly Dispatcher _dispatcher;
    private readonly Action _changed;
    private int? _inset;
    private DateTime _due = DateTime.MinValue;
    private bool _asking;

    /// <param name="changed">Called on the UI thread when an answer moves the edge.</param>
    public TaskbarTray(IntPtr taskbar, Dispatcher dispatcher, Action changed)
    {
        _taskbar = taskbar;
        _dispatcher = dispatcher;
        _changed = changed;
    }

    /// <summary>
    /// Left edge of the notification area or clock, in physical pixels. It is
    /// the taskbar's right edge when the taskbar has neither, and null until UI
    /// Automation has answered for the first time.
    /// </summary>
    public int? Left(System.Drawing.Rectangle bar)
    {
        var window = Taskbars.TrayWindowLeft(_taskbar);
        if (window != null)
        {
            return window;
        }

        if (!_asking && DateTime.UtcNow >= _due)
        {
            Ask();
        }

        return _inset == null ? null : bar.Right - _inset.Value;
    }

    /// <summary>Asks again at the next placement: a display or the shell changed.</summary>
    public void Forget()
    {
        _due = DateTime.MinValue;
    }

    private void Ask()
    {
        _asking = true;
        var taskbar = _taskbar;
        Task.Run(() => Measure(taskbar)).ContinueWith(
            measured => _dispatcher.BeginInvoke(new Action(() => Answer(measured.Result))),
            TaskScheduler.Default);
    }

    private void Answer(int? inset)
    {
        _asking = false;

        // Without an answer keep the last one, or use the end of the taskbar
        // rather than leave the strip hidden, and ask again soon.
        _due = DateTime.UtcNow + (inset == null ? Retry : Fresh);
        var next = inset ?? _inset ?? 0;
        if (next != _inset)
        {
            _inset = next;
            _changed();
        }
    }

    // Distance from the taskbar's right edge to its leftmost tray item, 0 when it
    // has none, or null when UI Automation could not tell.
    private static int? Measure(IntPtr taskbar)
    {
        try
        {
            if (!Taskbars.TryGetBounds(taskbar, out var bar))
            {
                return null;
            }

            var request = new CacheRequest();
            request.Add(AutomationElement.BoundingRectangleProperty);
            request.Add(AutomationElement.AutomationIdProperty);
            request.Add(AutomationElement.ClassNameProperty);
            using (request.Activate())
            {
                var items = AutomationElement.FromHandle(taskbar).FindAll(TreeScope.Descendants, Condition.TrueCondition);
                var left = (double)bar.Right;
                foreach (AutomationElement item in items)
                {
                    var bounds = item.Cached.BoundingRectangle;
                    var tray = item.Cached.AutomationId == TrayItemId
                        || item.Cached.ClassName.StartsWith(TrayItemClass, StringComparison.Ordinal);

                    // The tray sits in the right half of the bar.
                    if (tray && !bounds.IsEmpty && bounds.Width >= 1
                        && bounds.Left >= bar.Left + bar.Width / 2 && bounds.Left < left
                        && bounds.Top < bar.Bottom && bounds.Bottom > bar.Top)
                    {
                        left = bounds.Left;
                    }
                }

                return bar.Right - (int)Math.Floor(left);
            }
        }
        catch (Exception)
        {
            // Explorer's UI can change or restart under the query; any failure
            // here only means "ask again later".
            return null;
        }
    }
}
