using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using WinMeter.Metrics;

namespace WinMeter.Ui;

/// <summary>
/// The strip's hover cards. A card is filled from the latest sample as it opens
/// and again with every sample while it stays open. Its look is in StripTips.xaml;
/// its colors are the strip's palette resources, so it follows the strip's theme.
/// </summary>
internal sealed class StripTips
{
    // Room between the top of the taskbar and the card.
    private const double Gap = 8;

    // Transparent margin around the card in StripTips.xaml, kept for the shadow.
    private const double ShadowRoom = 10;

    private static readonly ResourceDictionary Look = new() { Source = new Uri("/WinMeter;component/Ui/StripTips.xaml", UriKind.Relative) };

    private readonly List<Card> _cards = new();
    private Snapshot? _latest;

    public StripTips(FrameworkElement strip)
    {
        // Merged so that plain text tooltips on the strip, like the logo's, get the same card.
        strip.Resources.MergedDictionaries.Add(Look);
    }

    /// <summary>Distance from the top of the taskbar down to the top of the strip, in DIPs.</summary>
    public double Clearance { get; set; }

    public void Attach(FrameworkElement segment, MeterKind kind)
    {
        _cards.Add(new Card(this, segment, kind));
    }

    /// <summary>Places an element's plain text tooltip, like the logo's, where the cards go.</summary>
    public void Attach(FrameworkElement element)
    {
        if (element.ToolTip is not null and not ToolTip)
        {
            element.ToolTip = Placed(element, element.ToolTip);
        }
    }

    public void Apply(Snapshot snapshot)
    {
        _latest = snapshot;
        foreach (var card in _cards)
        {
            if (card.IsOpen)
            {
                card.Fill(snapshot);
            }
        }
    }

    // Above the taskbar, centered on the element. Below it only when there is no room above.
    private ToolTip Placed(FrameworkElement target, object content)
    {
        return new ToolTip
        {
            Style = (Style)Look[typeof(ToolTip)],
            Content = content,
            PlacementTarget = target,
            Placement = PlacementMode.Custom,
            CustomPopupPlacementCallback = (popup, size, _) => Place(target, popup, size)
        };
    }

    private CustomPopupPlacement[] Place(FrameworkElement target, Size popup, Size size)
    {
        // WPF hands over these sizes in device pixels; scale the DIP distances to match.
        var scale = target.ActualWidth > 0 ? size.Width / target.ActualWidth : 1;
        var top = 0d;
        if (Window.GetWindow(target) is { } window)
        {
            top = target.TranslatePoint(new Point(0, 0), window).Y;
        }

        var x = (size.Width - popup.Width) / 2;
        var above = -popup.Height - (Clearance + top + Gap - ShadowRoom) * scale;
        var below = size.Height + (Gap - ShadowRoom) * scale;
        return new[]
        {
            new CustomPopupPlacement(new Point(x, above), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(x, below), PopupPrimaryAxis.Horizontal)
        };
    }

    private static string Title(MeterKind kind)
    {
        return kind switch
        {
            MeterKind.Cpu => "CPU",
            MeterKind.Memory => "Memory",
            MeterKind.Gpu => "GPU",
            MeterKind.Disk => "Disk",
            MeterKind.Network => "Network",
            MeterKind.Battery => "Battery",
            _ => "Temperature"
        };
    }

    private static void Rows(MeterKind kind, Snapshot latest, List<Row> rows)
    {
        switch (kind)
        {
            case MeterKind.Cpu:
                rows.Add(new Row("Load", Format.Percent(latest.CpuPercent), LoadLevel.For(latest.CpuPercent)));
                if (latest.CpuMhz > 0)
                {
                    rows.Add(new Row("Frequency", Format.Gigahertz(latest.CpuMhz)));
                }

                if (latest.TopCpu.Length > 0)
                {
                    var top = latest.TopCpu[0];
                    rows.Add(new Row("Busiest", top.Name + " · " + Format.PercentPrecise(top.CpuPercent)));
                }

                break;
            case MeterKind.Memory:
                rows.Add(new Row("Load", Format.Percent(latest.RamPercent), LoadLevel.For(latest.RamPercent)));
                rows.Add(new Row("Used", Format.Bytes(latest.RamUsedBytes) + " / " + Format.Bytes(latest.RamTotalBytes)));
                if (latest.TopMemory.Length > 0)
                {
                    var top = latest.TopMemory[0];
                    rows.Add(new Row("Busiest", top.Name + " · " + Format.Bytes(top.MemoryBytes)));
                }

                break;
            case MeterKind.Gpu:
                rows.Add(latest.GpuReady
                    ? new Row("Usage", Format.Percent(latest.GpuPercent), LoadLevel.For(latest.GpuPercent))
                    : new Row("Usage", "unavailable"));
                if (latest.Adapters.Length > 0)
                {
                    var main = latest.Adapters[0];
                    var memory = Dedicated(main);
                    if (memory.Length > 0)
                    {
                        rows.Add(new Row("Dedicated", memory));
                    }

                    if (main.Name.Length > 0)
                    {
                        rows.Add(new Row("Adapter", main.Name));
                    }
                }

                if (latest.TopGpu.Length > 0)
                {
                    var top = latest.TopGpu[0];
                    rows.Add(new Row("Busiest", top.Name + " · " + Format.PercentPrecise(top.Percent)));
                }

                break;
            case MeterKind.Disk:
                rows.Add(new Row("Used", Format.Percent(latest.DiskUsedPercent), LoadLevel.For(latest.DiskUsedPercent)));
                rows.Add(new Row("Free", latest.DiskTotalBytes > 0
                    ? Format.Bytes(latest.DiskFreeBytes) + " of " + Format.Bytes(latest.DiskTotalBytes)
                    : Format.Bytes(latest.DiskFreeBytes)));
                rows.Add(new Row("Read", Format.Rate(latest.DiskReadBps)));
                rows.Add(new Row("Write", Format.Rate(latest.DiskWriteBps)));
                if (latest.DiskName.Length > 0)
                {
                    rows.Add(new Row("Drive", latest.DiskName));
                }

                break;
            case MeterKind.Network:
                rows.Add(new Row("Download", Format.Rate(latest.NetDownBps)));
                rows.Add(new Row("Upload", Format.Rate(latest.NetUpBps)));
                if (latest.WifiSignal >= 0)
                {
                    rows.Add(new Row("Wi-Fi signal", Format.Percent(latest.WifiSignal)));
                }

                if (latest.NetName.Length > 0)
                {
                    rows.Add(new Row("Adapter", latest.NetName));
                }

                break;
            case MeterKind.Battery:
                if (!latest.BatteryPresent)
                {
                    rows.Add(new Row("Charge", "not present"));
                    break;
                }

                rows.Add(new Row("Charge", Format.Percent(latest.BatteryPercent), LoadLevel.ForBattery(latest.BatteryPercent, latest.BatteryCharging)));
                rows.Add(new Row("Power", latest.BatteryCharging ? "Charging" : latest.BatteryOnAc ? "Plugged in" : "On battery"));
                if (!latest.BatteryCharging && latest.BatterySeconds >= 0)
                {
                    rows.Add(new Row("Remaining", Format.Remaining(latest.BatterySeconds)));
                }

                break;
            default:
                if (!latest.TempReady)
                {
                    rows.Add(new Row("Hottest", "unavailable"));
                    break;
                }

                rows.Add(new Row("Hottest", Format.Celsius(latest.TempCelsius), LoadLevel.For(latest.TempCelsius)));
                if (latest.TempName.Length > 0)
                {
                    rows.Add(new Row("Sensor", latest.TempName));
                }

                break;
        }
    }

    private static string Dedicated(GpuAdapter adapter)
    {
        if (adapter.DedicatedBytes > 0 && adapter.DedicatedUsedBytes > 0)
        {
            return Format.Bytes(adapter.DedicatedUsedBytes) + " / " + Format.Bytes(adapter.DedicatedBytes);
        }

        if (adapter.DedicatedBytes > 0)
        {
            return Format.Bytes(adapter.DedicatedBytes);
        }

        return adapter.DedicatedUsedBytes > 0 ? Format.Bytes(adapter.DedicatedUsedBytes) : "";
    }

    private readonly record struct Row(string Label, string Value, string Level = LoadLevel.Normal);

    private sealed class Card
    {
        private readonly StripTips _owner;
        private readonly MeterKind _kind;
        private readonly string _title;
        private readonly ToolTip _tip;
        private readonly Grid _grid = new() { MinWidth = 184, MaxWidth = 320 };
        private readonly List<(TextBlock Label, TextBlock Value)> _cells = new();
        private readonly List<Row> _rows = new();

        public Card(StripTips owner, FrameworkElement segment, MeterKind kind)
        {
            _owner = owner;
            _kind = kind;
            _title = Title(kind);
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var dot = new Ellipse
            {
                Width = 8,
                Height = 8,
                Margin = new Thickness(0, 0, 8, 0),
                VerticalAlignment = VerticalAlignment.Center
            };
            dot.SetResourceReference(Shape.FillProperty, "Strip" + kind);
            var heading = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 2) };
            heading.Children.Add(dot);
            heading.Children.Add(new TextBlock { Text = _title, Style = (Style)Look["TipTitle"] });
            var content = new StackPanel();
            content.Children.Add(heading);
            content.Children.Add(_grid);

            _tip = owner.Placed(segment, content);
            AutomationProperties.SetName(_tip, _title);
            segment.ToolTip = _tip;

            // Stays up for as long as the pointer rests on the reading.
            ToolTipService.SetShowDuration(segment, int.MaxValue);
            segment.ToolTipOpening += (_, _) =>
            {
                if (_owner._latest is { } latest)
                {
                    Fill(latest);
                }
            };
        }

        public bool IsOpen => _tip.IsOpen;

        public void Fill(Snapshot latest)
        {
            _rows.Clear();
            Rows(_kind, latest, _rows);
            while (_cells.Count < _rows.Count)
            {
                AddCells();
            }

            var spoken = new StringBuilder(_title);
            for (var i = 0; i < _cells.Count; i++)
            {
                var (label, value) = _cells[i];
                if (i >= _rows.Count)
                {
                    label.Visibility = Visibility.Collapsed;
                    value.Visibility = Visibility.Collapsed;
                    continue;
                }

                var row = _rows[i];
                label.Text = row.Label;
                value.Text = row.Value;
                var color = row.Level switch
                {
                    LoadLevel.Critical => "StripCritical",
                    LoadLevel.High => "StripHigh",
                    _ => "StripText"
                };
                if (!Equals(value.Tag, color))
                {
                    value.Tag = color;
                    value.SetResourceReference(TextBlock.ForegroundProperty, color);
                }
                label.Visibility = Visibility.Visible;
                value.Visibility = Visibility.Visible;
                spoken.Append(i == 0 ? ": " : ", ").Append(row.Label).Append(' ').Append(row.Value);
            }

            AutomationProperties.SetName(_tip, spoken.ToString());
        }

        private void AddCells()
        {
            var index = _cells.Count;
            _grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var label = new TextBlock { Style = (Style)Look["TipLabel"] };
            var value = new TextBlock { Style = (Style)Look["TipValue"] };
            Grid.SetRow(label, index);
            Grid.SetRow(value, index);
            Grid.SetColumn(value, 1);
            _grid.Children.Add(label);
            _grid.Children.Add(value);
            _cells.Add((label, value));
        }
    }
}
