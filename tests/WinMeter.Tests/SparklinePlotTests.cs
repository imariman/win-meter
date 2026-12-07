using WinMeter.Ui;

namespace WinMeter.Tests;

public class SparklinePlotTests
{
    private const double Width = 400;

    [Fact]
    public void PointsDrawOnePeakPerBucket()
    {
        // 3600 samples on 400 px: 200 points, 18 samples per bucket.
        var values = new double[3600];
        values[1000] = 95;

        var points = SparklinePlot.Points(values, 3600, 0, Width);

        Assert.Equal(200, points.Count);
        Assert.Single(points, p => p.Value == 95);
        Assert.Equal(Width, points[^1].X, 6);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(7L)]
    [InlineData(12345L)]
    public void NearestNamesTheSampleBehindEveryDrawnPoint(long origin)
    {
        var random = new Random(1);
        var values = Enumerable.Range(0, 3600).Select(_ => random.NextDouble() * 100).ToArray();

        foreach (var point in SparklinePlot.Points(values, 3600, origin, Width))
        {
            var index = SparklinePlot.Nearest(values, 3600, origin, Width, point.X, out var x);

            Assert.Equal(point.X, x, 6);
            Assert.Equal(point.Value, values[index]);
        }
    }

    [Fact]
    public void NearestFindsASpikeWhenPointingAtIt()
    {
        var values = new double[3600];
        values[1000] = 95;
        var spike = SparklinePlot.Points(values, 3600, 7, Width).Single(p => p.Value == 95);

        var index = SparklinePlot.Nearest(values, 3600, 7, Width, spike.X - 0.5, out var x);

        Assert.Equal(1000, index);
        Assert.Equal(spike.X, x, 6);
    }

    [Fact]
    public void APartlyFilledWindowSitsAtTheRightEdge()
    {
        var values = Enumerable.Repeat(10d, 100).ToArray();

        var points = SparklinePlot.Points(values, 3600, 0, Width);

        Assert.All(points, p => Assert.True(p.X > Width * 0.95));
        Assert.Equal(-1, SparklinePlot.Nearest(values, 3600, 0, Width, 10, out _));
        var newest = SparklinePlot.Nearest(values, 3600, 0, Width, Width, out var x);
        Assert.InRange(newest, 0, 99);
        Assert.Equal(Width, x, 6);
    }

    [Fact]
    public void EveryPointerPositionMapsToAValidSample()
    {
        var values = Enumerable.Range(0, 1441).Select(i => (double)(i % 50)).ToArray();

        for (double px = 0; px <= Width; px += 0.25)
        {
            var index = SparklinePlot.Nearest(values, 1440, 42, Width, px, out _);
            Assert.InRange(index, 0, values.Length - 1);
        }
    }

    [Fact]
    public void AnEmptyBucketIsAGap()
    {
        // Minutes 100 to 299 have no samples.
        var values = Enumerable.Range(0, 1440).Select(i => i is >= 100 and < 300 ? double.NaN : 30).ToArray();

        var points = SparklinePlot.Points(values, 1440, 0, Width);
        var gaps = points.Where(p => double.IsNaN(p.Value)).ToList();

        Assert.NotEmpty(gaps);
        Assert.All(points.Where(p => !double.IsNaN(p.Value)), p => Assert.Equal(30, p.Value));
        Assert.Equal(-1, SparklinePlot.Nearest(values, 1440, 0, Width, gaps[gaps.Count / 2].X, out _));
    }

    [Fact]
    public void ABucketWithSomeSamplesIgnoresTheGap()
    {
        // Two buckets of two samples, each with one gap.
        var values = new[] { double.NaN, 12, 8, double.NaN };

        var points = SparklinePlot.Points(values, 0, 0, 3);

        Assert.Equal(new[] { 12d, 8d }, points.Select(p => p.Value));
        Assert.Equal(1, SparklinePlot.Nearest(values, 0, 0, 3, points[0].X, out _));
        Assert.Equal(2, SparklinePlot.Nearest(values, 0, 0, 3, points[1].X, out _));
    }
}
