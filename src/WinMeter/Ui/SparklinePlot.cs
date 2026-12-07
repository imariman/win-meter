using System;
using System.Collections.Generic;

namespace WinMeter.Ui;

// Value is NaN for a bucket with no samples: the line breaks there.
internal readonly record struct PlotPoint(double X, double Value);

// Lays samples out on a time axis and thins them to about one point per two pixels.
// A NaN sample is a gap with no reading, such as a minute while the PC was asleep.
internal static class SparklinePlot
{
    // capacity: how many samples the full width stands for (0 = exactly the samples given).
    // origin: running sample number of values[0]. Buckets are aligned to it, so they do not
    // shift and flicker as new samples arrive.
    public static List<PlotPoint> Points(IReadOnlyList<double> values, int capacity, long origin, double width)
    {
        var points = new List<PlotPoint>();
        var count = values.Count;
        if (count == 0 || width <= 0)
        {
            return points;
        }

        var layout = new Layout(count, capacity, origin, width);
        var peak = double.NaN;
        for (var i = 0; i < count; i++)
        {
            var sequence = origin + i;
            var value = values[i];
            if (!double.IsNaN(value) && (double.IsNaN(peak) || value > peak))
            {
                peak = value;
            }

            if (sequence != layout.Closing(sequence))
            {
                continue;
            }

            points.Add(new PlotPoint(layout.X(sequence), peak));
            peak = double.NaN;
        }

        return points;
    }

    // The sample behind the point Points draws at x: the peak of that bucket, so pointing
    // at a spike finds the spike. Returns its index in values, or -1 left of the first
    // sample or over a gap. pointX is where that point is drawn.
    public static int Nearest(IReadOnlyList<double> values, int capacity, long origin, double width, double x, out double pointX)
    {
        pointX = 0;
        var count = values.Count;
        if (count == 0 || width <= 0)
        {
            return -1;
        }

        var layout = new Layout(count, capacity, origin, width);
        var sequence = layout.Sequence(x);
        if (sequence < origin)
        {
            return -1;
        }

        var last = layout.Closing(sequence);
        var best = -1;
        var peak = double.MinValue;
        for (var s = layout.Opening(sequence); s <= last; s++)
        {
            var index = (int)(s - origin);
            if (!double.IsNaN(values[index]) && values[index] > peak)
            {
                peak = values[index];
                best = index;
            }
        }

        pointX = layout.X(last);
        return best;
    }

    // Where samples sit on the time axis and which bucket each one falls in. Points and
    // Nearest share it, so the point drawn and the sample named under the pointer agree.
    private readonly struct Layout
    {
        private readonly long _span;
        private readonly long _windowStart;
        private readonly long _origin;
        private readonly long _newest;
        private readonly long _bucket;
        private readonly double _width;

        public Layout(int count, int capacity, long origin, double width)
        {
            var slots = Math.Max(capacity, count);
            _span = slots - 1;
            _origin = origin;
            _newest = origin + count - 1;
            _windowStart = _newest - _span;
            _width = width;
            var target = Math.Max(2, (int)(width / 2));
            _bucket = Math.Max(1, (int)Math.Ceiling(slots / (double)target));
        }

        public double X(long sequence)
        {
            return _span == 0 ? _width : (sequence - _windowStart) * _width / _span;
        }

        // The sample number at x, clamped to the newest sample. Below origin when x is
        // left of the first sample.
        public long Sequence(double x)
        {
            var sequence = _span == 0 ? _newest : _windowStart + (long)Math.Round(Math.Clamp(x, 0, _width) * _span / _width);
            return Math.Min(sequence, _newest);
        }

        // Sample numbers are never negative, so integer division finds the bucket.
        public long Opening(long sequence)
        {
            return Math.Max(_origin, sequence / _bucket * _bucket);
        }

        // The last sample of the bucket, where its point is drawn.
        public long Closing(long sequence)
        {
            return Math.Min(_newest, sequence / _bucket * _bucket + _bucket - 1);
        }
    }
}
