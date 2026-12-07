using System;
using WinMeter.Metrics;
using WinMeter.Ui;

namespace WinMeter.Tray;

internal sealed class TrayController : IDisposable
{
    private readonly SystemSampler _sampler;
    private readonly DashboardViewModel _model = new();
    private readonly DashboardWindow _dashboard = new();
    private readonly TaskbarStrips _strips = new();
    private readonly GlobalHotkey _hotkey = new();
    private readonly HeatNotifier _heat = new();
    private bool _disposed;

    public TrayController(SystemSampler sampler)
    {
        _sampler = sampler;
        _dashboard.DataContext = _model;
        _dashboard.HistorySource = _sampler.CopyBoth;

        _strips.OpenRequested += (_, _) =>
        {
            _strips.Highlight(null);
            _dashboard.ShowFromMenu();
        };
        _strips.MeterRequested += (_, kind) => _strips.Highlight(_dashboard.ShowMeter(kind) ? kind : null);
        _strips.MenuRequested += (_, _) =>
        {
            _strips.Highlight(null);
            _dashboard.ShowFromMenu();
        };
        _dashboard.Dismissed += (_, _) => _strips.Highlight(null);
        _dashboard.ThemeChanged += (_, _) => _strips.ApplyTheme();
        _hotkey.Pressed += (_, _) => _dashboard.ToggleFromHotkey();
        _dashboard.ShortcutCard.Hotkey = _hotkey;
        _heat.Clicked += (_, _) => ShowTemperature();
        StripPreferences.Changed += OnStripChanged;
    }

    public void Start()
    {
        _hotkey.Start();
        _strips.ApplyVisibility();
        _sampler.Updated += OnSample;
        _sampler.Start();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _sampler.Updated -= OnSample;
        StripPreferences.Changed -= OnStripChanged;
        _hotkey.Dispose();
        _heat.Dispose();
        _strips.Dispose();
        _dashboard.Close();
    }

    private void OnStripChanged(object? sender, EventArgs e)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            return;
        }

        dispatcher.BeginInvoke(new Action(() =>
        {
            if (!_disposed)
            {
                _strips.ApplyVisibility();
            }
        }));
    }

    private void OnSample(object? sender, Snapshot snapshot)
    {
        var dispatcher = System.Windows.Application.Current?.Dispatcher;
        if (dispatcher == null)
        {
            return;
        }

        dispatcher.BeginInvoke(new Action(() =>
        {
            if (_disposed)
            {
                return;
            }

            var history = _sampler.CopyHistory(out var firstSequence);
            var minutes = _sampler.CopyMinutes(out var firstMinute);
            _model.Apply(snapshot, history, firstSequence, minutes, firstMinute);
            _strips.Apply(snapshot);
            _heat.Observe(snapshot);
        }));
    }

    private void ShowTemperature()
    {
        if (_disposed)
        {
            return;
        }

        if (_dashboard.IsVisible && _model.Focus == MeterKind.Temperature)
        {
            _dashboard.Activate();
            return;
        }

        _strips.Highlight(_dashboard.ShowMeter(MeterKind.Temperature) ? MeterKind.Temperature : null);
    }
}
