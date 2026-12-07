using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using WinMeter.Metrics;
using WinMeter.Ui;

namespace WinMeter.Tray;

/// <summary>
/// Shows the <see cref="HeatAlert"/> as a Windows notification. A notification
/// needs a notification-area icon, so one appears with the warning and goes
/// away once it is clicked, dismissed, or the machine has cooled down.
/// </summary>
internal sealed class HeatNotifier : IDisposable
{
    private readonly HeatAlert _rule = new();
    private readonly NotifyIcon _icon;
    private readonly ContextMenuStrip _menu;

    public HeatNotifier()
    {
        _icon = new NotifyIcon
        {
            Icon = SystemIcons.Warning,
            Text = "WinMeter: running hot",
            Visible = false,
        };

        // Dismiss hides the icon only: the rule stays quiet until the machine cools down.
        _menu = new ContextMenuStrip();
        var open = new ToolStripMenuItem("Open temperature") { Font = new Font(_menu.Font, FontStyle.Bold) };
        open.Click += (_, _) => Open();
        var dismiss = new ToolStripMenuItem("Dismiss");
        dismiss.Click += (_, _) => _icon.Visible = false;
        _menu.Items.Add(open);
        _menu.Items.Add(dismiss);
        _icon.ContextMenuStrip = _menu;

        _icon.BalloonTipClicked += (_, _) => Open();
        _icon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                Open();
            }
        };
    }

    /// <summary>Raised when the notification, its icon or "Open temperature" is clicked.</summary>
    public event EventHandler? Clicked;

    /// <summary>What the alert does, for the switch's tooltip.</summary>
    public static string RuleText =>
        "Notify when the temperature stays at " + Format.Celsius(HeatAlert.AlertCelsius)
        + " or above for " + Duration(HeatAlert.Hold);

    public void Observe(Snapshot snapshot)
    {
        if (!AlertPreferences.WarnWhenHot)
        {
            _rule.Reset();
            _icon.Visible = false;
            return;
        }

        if (_rule.Observe(snapshot))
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
        _menu.Dispose();
    }

    // The hottest sensor can change during the 2 minutes, so the message only
    // claims the run for the temperature and names the sensor that leads now.
    private void Show(string sensor, double celsius)
    {
        var name = string.IsNullOrWhiteSpace(sensor) ? "an unnamed sensor" : sensor.Trim();
        var text = "The temperature has been at " + Format.Celsius(HeatAlert.AlertCelsius) + " or above for "
            + Duration(HeatAlert.Hold) + ". Hottest now: " + name + " at " + Format.Celsius(celsius) + ".";
        _icon.Visible = true;
        _icon.ShowBalloonTip(10000, "Running hot", text, ToolTipIcon.Warning);
    }

    private void Open()
    {
        _icon.Visible = false;
        Clicked?.Invoke(this, EventArgs.Empty);
    }

    private static string Duration(TimeSpan span)
    {
        if (span.TotalMinutes >= 1 && span.Seconds == 0)
        {
            var minutes = (int)span.TotalMinutes;
            return minutes.ToString(CultureInfo.CurrentCulture) + (minutes == 1 ? " minute" : " minutes");
        }

        var seconds = (int)span.TotalSeconds;
        return seconds.ToString(CultureInfo.CurrentCulture) + (seconds == 1 ? " second" : " seconds");
    }
}
