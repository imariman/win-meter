using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace WinMeter.Ui;

public class SparklineControl : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values),
        typeof(IReadOnlyList<double>),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke),
        typeof(Brush),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RangeMaxProperty = DependencyProperty.Register(
        nameof(RangeMax),
        typeof(double),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CapacityProperty = DependencyProperty.Register(
        nameof(Capacity),
        typeof(int),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OriginProperty = DependencyProperty.Register(
        nameof(Origin),
        typeof(long),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(0L, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ProbesProperty = DependencyProperty.Register(
        nameof(Probes),
        typeof(bool),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    // The chart's own lines. The defaults are the dark dashboard's; the
    // dashboard sets them from its theme.
    public static readonly DependencyProperty GridBrushProperty = DependencyProperty.Register(
        nameof(GridBrush),
        typeof(Brush),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(Frozen(Color.FromArgb(40, 255, 255, 255)), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty GuideBrushProperty = DependencyProperty.Register(
        nameof(GuideBrush),
        typeof(Brush),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(Frozen(Color.FromArgb(22, 255, 255, 255)), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ProbeBrushProperty = DependencyProperty.Register(
        nameof(ProbeBrush),
        typeof(Brush),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(Frozen(Color.FromArgb(90, 255, 255, 255)), FrameworkPropertyMetadataOptions.AffectsRender));

    // Rings the probed point, so it stands out from the line: the fill behind the chart.
    public static readonly DependencyProperty RingBrushProperty = DependencyProperty.Register(
        nameof(RingBrush),
        typeof(Brush),
        typeof(SparklineControl),
        new FrameworkPropertyMetadata(Frozen(Color.FromRgb(0x17, 0x21, 0x36)), FrameworkPropertyMetadataOptions.AffectsRender));

    private static readonly DashStyle GuideDashes = FrozenDashes();

    private double _pointerX = double.NaN;
    private int _probe = -1;
    private double _probeX;
    private bool _reprobeQueued;

    public SparklineControl()
    {
        IsVisibleChanged += (_, _) =>
        {
            if (!IsVisible)
            {
                Leave();
            }
        };
    }

    // Raised with the index in Values of the sample under the pointer, or -1 when there is none.
    public event EventHandler<int>? Probed;

    // Follow the pointer: mark the sample under it and raise Probed.
    public bool Probes
    {
        get => (bool)GetValue(ProbesProperty);
        set => SetValue(ProbesProperty, value);
    }

    public Brush GridBrush
    {
        get => (Brush)GetValue(GridBrushProperty);
        set => SetValue(GridBrushProperty, value);
    }

    public Brush GuideBrush
    {
        get => (Brush)GetValue(GuideBrushProperty);
        set => SetValue(GuideBrushProperty, value);
    }

    public Brush ProbeBrush
    {
        get => (Brush)GetValue(ProbeBrushProperty);
        set => SetValue(ProbeBrushProperty, value);
    }

    public Brush RingBrush
    {
        get => (Brush)GetValue(RingBrushProperty);
        set => SetValue(RingBrushProperty, value);
    }

    public IReadOnlyList<double>? Values
    {
        get => (IReadOnlyList<double>?)GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public double RangeMax
    {
        get => (double)GetValue(RangeMaxProperty);
        set => SetValue(RangeMaxProperty, value);
    }

    // Number of samples the full width stands for. Fewer samples are drawn against the right edge.
    public int Capacity
    {
        get => (int)GetValue(CapacityProperty);
        set => SetValue(CapacityProperty, value);
    }

    // Running sample number of Values[0]; keeps thinned points steady while the chart scrolls.
    public long Origin
    {
        get => (long)GetValue(OriginProperty);
        set => SetValue(OriginProperty, value);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (Probes)
        {
            _pointerX = e.GetPosition(this).X;
            UpdateProbe(false);
        }
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        Leave();
    }

    protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_reprobeQueued || double.IsNaN(_pointerX) || (e.Property != ValuesProperty && e.Property != CapacityProperty && e.Property != OriginProperty))
        {
            return;
        }

        // New samples scroll the chart under a pointer that has not moved. Values, Capacity
        // and Origin arrive one binding at a time, so probe once after all of them, still
        // ahead of the next render.
        _reprobeQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(() =>
        {
            _reprobeQueued = false;
            UpdateProbe(true);
        }));
    }

    private void Leave()
    {
        if (double.IsNaN(_pointerX) && _probe < 0)
        {
            return;
        }

        _pointerX = double.NaN;
        UpdateProbe(false);
    }

    private void UpdateProbe(bool samplesChanged)
    {
        var index = -1;
        var x = 0d;
        var values = Values;
        if (Probes && !double.IsNaN(_pointerX) && values != null)
        {
            index = SparklinePlot.Nearest(values, Capacity, Origin, ActualWidth, _pointerX, out x);
        }

        if (!samplesChanged && index == _probe && x == _probeX)
        {
            return;
        }

        _probe = index;
        _probeX = x;
        InvalidateVisual();
        Probed?.Invoke(this, index);
    }

    protected override void OnRender(DrawingContext context)
    {
        base.OnRender(context);
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 1 || height <= 1)
        {
            return;
        }

        if (Probes)
        {
            // Lets the empty part of the chart take the pointer too.
            context.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, width, height));
        }

        context.DrawLine(new Pen(GridBrush, 1), new Point(0, height - 1), new Point(width, height - 1));
        context.DrawLine(new Pen(GuideBrush, 1) { DashStyle = GuideDashes }, new Point(0, Math.Round(height / 2) + 0.5), new Point(width, Math.Round(height / 2) + 0.5));

        var values = Values;
        if (values == null || values.Count == 0)
        {
            return;
        }

        var max = RangeMax > 0 ? RangeMax : 1;
        if (RangeMax <= 0)
        {
            for (var i = 0; i < values.Count; i++)
            {
                if (values[i] > max)
                {
                    max = values[i];
                }
            }
        }

        // A NaN point is a gap with no samples. Each run of real points is drawn on its own,
        // so the line does not join the two sides of a gap.
        var runs = new List<List<Point>>();
        List<Point>? run = null;
        foreach (var point in SparklinePlot.Points(values, Capacity, Origin, width))
        {
            if (double.IsNaN(point.Value))
            {
                run = null;
                continue;
            }

            if (run == null)
            {
                run = new List<Point>();
                runs.Add(run);
            }

            var clamped = Math.Clamp(point.Value, 0, max);
            run.Add(new Point(point.X, height - 1 - (clamped / max) * (height - 2)));
        }

        var halo = Stroke.Clone();
        halo.Opacity = 0.25;
        var linePen = new Pen(Stroke, 1.5)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        var fillBrush = FillBrush();
        foreach (var plotted in runs)
        {
            if (plotted.Count == 1)
            {
                context.DrawEllipse(Stroke, null, plotted[0], 1.25, 1.25);
                continue;
            }

            var line = new StreamGeometry();
            var fill = new StreamGeometry();
            using (var lineContext = line.Open())
            using (var fillContext = fill.Open())
            {
                lineContext.BeginFigure(plotted[0], false, false);
                fillContext.BeginFigure(new Point(plotted[0].X, height - 1), true, true);
                fillContext.LineTo(plotted[0], true, false);
                for (var i = 1; i < plotted.Count; i++)
                {
                    lineContext.LineTo(plotted[i], true, true);
                    fillContext.LineTo(plotted[i], true, false);
                }

                fillContext.LineTo(new Point(plotted[^1].X, height - 1), true, false);
            }

            line.Freeze();
            fill.Freeze();
            context.DrawGeometry(fillBrush, null, fill);
            context.DrawGeometry(null, linePen, line);
        }

        if (runs.Count > 0)
        {
            var marker = runs[^1][^1];
            context.DrawEllipse(halo, null, marker, 5, 5);
            context.DrawEllipse(Stroke, null, marker, 2.5, 2.5);
        }

        if (_probe >= 0 && _probe < values.Count && !double.IsNaN(values[_probe]))
        {
            var x = Math.Round(Math.Clamp(_probeX, 0, width)) + 0.5;
            var y = height - 1 - (Math.Clamp(values[_probe], 0, max) / max) * (height - 2);
            context.DrawLine(new Pen(ProbeBrush, 1), new Point(x, 0), new Point(x, height - 1));
            context.DrawEllipse(halo, null, new Point(x, y), 5, 5);
            context.DrawEllipse(Stroke, new Pen(RingBrush, 1.5), new Point(x, y), 3, 3);
        }
    }

    // Fades the stroke color from the line down to nothing at the baseline.
    private Brush FillBrush()
    {
        if (Stroke is not SolidColorBrush solid)
        {
            var flat = Stroke.Clone();
            flat.Opacity = 0.18;
            return flat;
        }

        var color = solid.Color;
        var brush = new LinearGradientBrush(
            Color.FromArgb(80, color.R, color.G, color.B),
            Color.FromArgb(0, color.R, color.G, color.B),
            90);
        brush.Freeze();
        return brush;
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private static DashStyle FrozenDashes()
    {
        var dashes = new DashStyle(new[] { 2d, 3d }, 0);
        dashes.Freeze();
        return dashes;
    }
}
