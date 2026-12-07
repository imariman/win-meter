using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Automation;
using System.Windows.Threading;

namespace WinMeter.Ui;

/// <summary>
/// Finds where one taskbar's notification area or clock starts, so the strip
/// can sit just left of it. The main taskbar keeps a window there. On Windows 11
/// a taskbar on an extra display draws its clock without one, so this asks UI
/// Automation instead, off the UI thread. <see cref="TrayEdgeCache"/> decides
/// when to ask and which answers to trust.
/// </summary>
internal sealed class TaskbarTray
{
    // Every item of the Windows 11 tray (clock, notification bell, Show desktop)
    // carries this automation id and a class name with this prefix.
    private const string TrayItemId = "SystemTrayIcon";
    private const string TrayItemClass = "SystemTray.";

    private readonly IntPtr _taskbar;
    private readonly Dispatcher _dispatcher;
    private readonly Action _changed;
    private readonly TrayEdgeCache _cache = new();

    /// <param name="changed">Called on the UI thread when an answer moves the edge.</param>
    public TaskbarTray(IntPtr taskbar, Dispatcher dispatcher, Action changed)
    {
        _taskbar = taskbar;
        _dispatcher = dispatcher;
        _changed = changed;
    }

    /// <summary>
    /// Left edge of the notification area or clock, in physical pixels; the
    /// taskbar's right edge when UI Automation agrees twice that it has neither;
    /// null, so the strip stays hidden rather than cover the clock, until UI
    /// Automation has given a trustworthy answer.
    /// </summary>
    public int? Left(System.Drawing.Rectangle bar)
    {
        var window = Taskbars.TrayWindowLeft(_taskbar);
        if (window != null)
        {
            return window;
        }

        if (_cache.TryBegin(DateTime.UtcNow, out var id))
        {
            Ask(id);
        }

        return _cache.Inset is int inset ? bar.Right - inset : null;
    }

    /// <summary>Asks again at the next placement: a display or the shell changed.</summary>
    public void Forget()
    {
        _cache.Forget();
    }

    private void Ask(int id)
    {
        var taskbar = _taskbar;
        Task.Run(() => Measure(taskbar)).ContinueWith(
            measured => _dispatcher.BeginInvoke(new Action(() =>
            {
                if (_cache.Complete(id, measured.Result, DateTime.UtcNow))
                {
                    _changed();
                }
            })),
            TaskScheduler.Default);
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
                var items = new List<RectangleF>();
                foreach (AutomationElement item in AutomationElement.FromHandle(taskbar).FindAll(TreeScope.Descendants, Condition.TrueCondition))
                {
                    var bounds = item.Cached.BoundingRectangle;
                    var tray = item.Cached.AutomationId == TrayItemId
                        || item.Cached.ClassName.StartsWith(TrayItemClass, StringComparison.Ordinal);
                    if (tray && !bounds.IsEmpty)
                    {
                        items.Add(new RectangleF((float)bounds.X, (float)bounds.Y, (float)bounds.Width, (float)bounds.Height));
                    }
                }

                return StripLayout.TrayInset(bar, items);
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
