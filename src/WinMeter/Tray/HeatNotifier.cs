using System;
using System.Drawing;
using System.Windows.Forms;
using WinMeter.Metrics;
using WinMeter.Ui;

namespace WinMeter.Tray;

/// <summary>
/// Shows the <see cref="HeatAlert"/> as a Windows notification. A notification
/// needs a notification-area icon, so one appears with the warning and goes
/// away once it is clicked or the machine has cooled down.
/// </summary>
internal sealed class HeatNotifier : IDisposable
{
    private readonly HeatAlert _rule = new();
    private readonly NotifyIcon _icon;

    public HeatNotifier()
    {
        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Warning,
            Text = "WinMeter: running hot",
            Visible = false,
        };
        _icon.BalloonTipClicked += (_, _) => Open();
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                Open();
            }
        };
    }

    /// <summary>Raised when the notification or its icon is clicked.</summary>
    public event EventHandler? Clicked;

    public void Observe(Snapshot snapshot)
    {
        if (!AlertPreferences.WarnWhenHot)
        {
            _rule.Reset();
            _icon.Visible = false;
            return;
        }

        if (_rule.Observe(snapshot, DateTime.UtcNow))
        {
            Show(snapshot.TempName, snapshot.TempCelsius);
        }
        else if (_rule.Armed)
        {
            _icon.Visible = false;
        }
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }

    private void Show(string sensor, double celsius)
    {
        var name = string.IsNullOrWhiteSpace(sensor) ? "A sensor" : sensor.Trim();
        var text = name + " has been at " + Format.Celsius(HeatAlert.AlertCelsius) + " or above for "
            + HeatAlert.Hold.TotalMinutes.ToString("0", System.Globalization.CultureInfo.CurrentCulture)
            + " minutes. It reads " + Format.Celsius(celsius) + " now.";
        _icon.Visible = true;
        _icon.ShowBalloonTip(10000, "Running hot", text, ToolTipIcon.Warning);
    }

    private void Open()
    {
        _icon.Visible = false;
        Clicked?.Invoke(this, EventArgs.Empty);
    }
}
