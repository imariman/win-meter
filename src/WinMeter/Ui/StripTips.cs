using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Shapes;
using WinMeter.Metrics;

namespace WinMeter.Ui;

/// <summary>
/// The strip's hover cards. A card is filled from the latest sample as it opens
/// and again with every sample while it stays open. What it says is in TipRows,
/// its look in StripTips.xaml; its colors are the strip's palette resources, so
/// it follows the strip's theme.
/// </summary>
internal sealed class StripTips
{
    // Narrowest card, in DIPs. A card grows to fit its longest value, up to MaxWidth.
    private const double CardWidth = 184;

    private static readonly ResourceDictionary Look = new() { Source = new Uri("/WinMeter;component/Ui/StripTips.xaml", UriKind.Relative) };

    // Names the adapters when a sample has none, as on the detail screen. Read once, when a GPU card first opens.
    private static readonly Lazy<string> Graphics = new(() => MachineProfile.Read().Graphics);

    private readonly List<Card> _cards = new();
    private Snapshot? _latest;
    private double _above;
    private double _below;

    public StripTips(FrameworkElement strip)
    {
        // Merged so that plain text tooltips on the strip, like the logo's, get the same card.
        strip.Resources.MergedDictionaries.Add(Look);
    }

    /// <summary>
    /// The room between the strip and its taskbar's edges, in DIPs: from the top of
    /// the taskbar down to the top of the strip, and from the bottom of the strip
    /// down to the bottom of the taskbar.
    /// </summary>
    public void Fit(double above, double below)
    {
        _above = above;
        _below = below;
    }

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
                card.Fill(snapshot, opening: false);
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
        // WPF hands over these sizes in device pixels; TipPlacement scales the DIP distances to match.
        var scale = target.ActualWidth > 0 ? size.Width / target.ActualWidth : 1;
        var top = 0d;
        var bottom = 0d;
        if (Window.GetWindow(target) is { } window)
        {
            top = target.TranslatePoint(new Point(0, 0), window).Y;
            bottom = window.ActualHeight - top - target.ActualHeight;
        }

        var (x, above, below) = TipPlacement.Offsets(popup.Width, popup.Height, size.Width, size.Height, scale, _above + top, _below + bottom);
        return new[]
        {
            new CustomPopupPlacement(new Point(x, above), PopupPrimaryAxis.Horizontal),
            new CustomPopupPlacement(new Point(x, below), PopupPrimaryAxis.Horizontal)
        };
    }

    private sealed class Card
    {
        private readonly StripTips _owner;
        private readonly MeterKind _kind;
        private readonly string _title;
        private readonly ToolTip _tip;
        private readonly Grid _grid = new() { MinWidth = CardWidth, MaxWidth = 320 };
        private readonly List<(TextBlock Label, TextBlock Value)> _cells = new();
        private readonly List<TipRow> _rows = new();

        public Card(StripTips owner, FrameworkElement segment, MeterKind kind)
        {
            _owner = owner;
            _kind = kind;
            _title = TipRows.Title(kind);
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // The card is centered on its reading, so a change in width moves it. While it
            // is open it keeps its widest size, so a shorter value does not pull it back.
            _grid.SizeChanged += (_, e) => _grid.MinWidth = Math.Max(_grid.MinWidth, e.NewSize.Width);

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
                _grid.MinWidth = CardWidth;
                if (_owner._latest is { } latest)
                {
                    Fill(latest, opening: true);
                }
            };
        }

        public bool IsOpen => _tip.IsOpen;

        public void Fill(Snapshot latest, bool opening)
        {
            TipRows.Fill(_kind, latest, _kind == MeterKind.Gpu ? Graphics.Value : "", _rows);
            while (_cells.Count < _rows.Count)
            {
                AddCells();
            }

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
            }

            // A screen reader reads the name as the card opens. It is not changed while the
            // card stays open, or the name-changed event every second could have the whole
            // card read again each time.
            if (opening)
            {
                AutomationProperties.SetName(_tip, TipRows.Spoken(_title, _rows));
            }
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
