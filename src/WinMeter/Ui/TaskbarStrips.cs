using System;
using System.Collections.Generic;
using System.Windows.Threading;
using WinMeter.Metrics;

namespace WinMeter.Ui;

/// <summary>
/// One strip per taskbar: the main one and, with "Show my taskbar on all
/// displays" on, one per extra display. Explorer makes and removes taskbars when
/// displays come and go, when that setting changes, and when it restarts, so the
/// set is checked on every sample and whenever a strip hears from the shell.
/// </summary>
internal sealed class TaskbarStrips : IDisposable
{
    private readonly Dictionary<IntPtr, TaskbarStrip> _strips = new();
    private Snapshot? _snapshot;
    private MeterKind? _highlight;
    private bool _refreshQueued;
    private bool _disposed;

    public event EventHandler? OpenRequested;

    public event EventHandler<MeterKind>? MeterRequested;

    public event EventHandler? MenuRequested;

    public void Apply(Snapshot snapshot)
    {
        _snapshot = snapshot;
        foreach (var strip in Strips())
        {
            strip.Apply(snapshot);
        }

        Refresh();
    }

    public void ApplyVisibility()
    {
        foreach (var strip in Strips())
        {
            strip.ApplyVisibility();
        }

        Refresh();
    }

    // Repaints now rather than at the next sample, after the theme choice changed.
    public void ApplyTheme()
    {
        foreach (var strip in Strips())
        {
            strip.ApplyTheme();
        }
    }

    public void Highlight(MeterKind? kind)
    {
        _highlight = kind;
        foreach (var strip in Strips())
        {
            strip.Highlight(kind);
        }
    }

    /// <summary>Closes the strips of taskbars that are gone and adds one for each new taskbar.</summary>
    public void Refresh()
    {
        if (_disposed)
        {
            return;
        }

        var taskbars = Taskbars.Find();
        foreach (var taskbar in new List<IntPtr>(_strips.Keys))
        {
            if (!taskbars.Contains(taskbar))
            {
                var strip = _strips[taskbar];
                _strips.Remove(taskbar);
                strip.Close();
            }
        }

        foreach (var taskbar in taskbars)
        {
            if (!_strips.ContainsKey(taskbar))
            {
                Add(taskbar);
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var strip in Strips())
        {
            strip.Close();
        }

        _strips.Clear();
    }

    private void Add(IntPtr taskbar)
    {
        var strip = new TaskbarStrip(taskbar);
        strip.OpenRequested += (_, e) => OpenRequested?.Invoke(this, e);
        strip.MeterRequested += (_, kind) => MeterRequested?.Invoke(this, kind);
        strip.MenuRequested += (_, e) => MenuRequested?.Invoke(this, e);
        strip.ShellChanged += OnShellChanged;
        _strips.Add(taskbar, strip);
        strip.Highlight(_highlight);
        if (_snapshot != null)
        {
            strip.Apply(_snapshot);
        }
        else
        {
            strip.ApplyVisibility();
        }
    }

    // Raised from a strip's window procedure, so close or add strips only once
    // the message has returned, and only once for a broadcast every strip hears.
    private void OnShellChanged(object? sender, EventArgs e)
    {
        if (_refreshQueued || _disposed)
        {
            return;
        }

        _refreshQueued = true;
        Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
        {
            _refreshQueued = false;
            Refresh();
            foreach (var strip in Strips())
            {
                strip.Settle();
            }
        }));
    }

    private List<TaskbarStrip> Strips()
    {
        return new List<TaskbarStrip>(_strips.Values);
    }
}
