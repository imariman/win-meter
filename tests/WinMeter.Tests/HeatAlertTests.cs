using WinMeter.Metrics;
using WinMeter.Tray;
using static WinMeter.Tests.Samples;

namespace WinMeter.Tests;

public class HeatAlertTests
{
    private static readonly DateTime Start = Utc(12, 0);

    private static Snapshot Hot(int second, double celsius = 92)
    {
        return At(Start.AddSeconds(second), 10) with { TempReady = true, TempCelsius = celsius, TempName = "TZ01" };
    }

    private static Snapshot Missing(int second, double celsius = 0)
    {
        return At(Start.AddSeconds(second), 10) with { TempReady = false, TempCelsius = celsius, TempName = "" };
    }

    // Feeds one sample per second for seconds [from, from + count) and returns the seconds that fired.
    private static List<int> Feed(HeatAlert rule, int from, int count, Func<int, Snapshot> at)
    {
        var fired = new List<int>();
        for (var second = from; second < from + count; second++)
        {
            if (rule.Observe(at(second)))
            {
                fired.Add(second);
            }
        }

        return fired;
    }

    [Fact]
    public void FiresOnceWhenTheHoldCompletes()
    {
        var rule = new HeatAlert();

        Assert.Equal(new[] { 120 }, Feed(rule, 0, 600, s => Hot(s)));
        Assert.False(rule.Armed);
    }

    [Fact]
    public void DoesNotFireOneSecondEarly()
    {
        Assert.Empty(Feed(new HeatAlert(), 0, 120, s => Hot(s)));
    }

    [Theory]
    [InlineData(90.0, true)]
    [InlineData(89.9, false)]
    public void TheCriticalMarkItselfCountsAsHot(double celsius, bool fires)
    {
        var fired = Feed(new HeatAlert(), 0, 300, s => Hot(s, celsius));

        Assert.Equal(fires, fired.Count == 1);
    }

    [Fact]
    public void ADipBelowTheMarkStartsTheHoldOver()
    {
        var fired = Feed(new HeatAlert(), 0, 400, s => Hot(s, s == 100 ? 89 : 93));

        Assert.Equal(new[] { 221 }, fired);
    }

    [Fact]
    public void ADipEveryMinuteNeverFires()
    {
        Assert.Empty(Feed(new HeatAlert(), 0, 1200, s => Hot(s, s % 60 == 59 ? 85 : 96)));
    }

    [Fact]
    public void AMissingReadingStartsTheHoldOver()
    {
        var fired = Feed(new HeatAlert(), 0, 400, s => s == 60 ? Missing(s) : Hot(s));

        Assert.Equal(new[] { 181 }, fired);
    }

    [Fact]
    public void AStaleHotValueWithoutAReadingNeverFires()
    {
        Assert.Empty(Feed(new HeatAlert(), 0, 400, s => Missing(s, 99)));
    }

    [Fact]
    public void AGapLongerThanMaxGapStartsTheHoldOver()
    {
        var rule = new HeatAlert();
        var fired = Feed(rule, 0, 60, s => Hot(s));
        var resume = 60 + (int)HeatAlert.MaxGap.TotalSeconds + 1;
        fired.AddRange(Feed(rule, resume, 200, s => Hot(s)));

        Assert.Equal(new[] { resume + 120 }, fired);
    }

    [Fact]
    public void ShortGapsKeepTheHoldGoing()
    {
        var rule = new HeatAlert();
        var fired = new List<int>();
        for (var second = 0; second <= 130; second += 3)
        {
            if (rule.Observe(Hot(second)))
            {
                fired.Add(second);
            }
        }

        Assert.Equal(new[] { 120 }, fired);
    }

    [Fact]
    public void AClockStepBackStartsTheHoldOver()
    {
        var rule = new HeatAlert();
        var fired = Feed(rule, 1000, 100, s => Hot(s));
        fired.AddRange(Feed(rule, 0, 200, s => Hot(s)));

        Assert.Equal(new[] { 120 }, fired);
    }

    [Fact]
    public void CoolingOnlyBelowTheMarkDoesNotRearm()
    {
        var rule = new HeatAlert();
        var fired = Feed(rule, 0, 1500, s => s < 130 ? Hot(s) : s < 730 ? Hot(s, 85) : Hot(s, 95));

        Assert.Equal(new[] { 120 }, fired);
        Assert.False(rule.Armed);
    }

    [Fact]
    public void AFullMinuteBelowTheClearMarkRearms()
    {
        // 130..188 at 75 (59 s), 189 at exactly 80 (not cool), then 190..250 at 75:
        // 60 s from the first to the last cool sample re-arms at 250. Hot again from 251.
        var rule = new HeatAlert();
        var fired = Feed(rule, 0, 500, s =>
            s < 130 ? Hot(s) :
            s < 189 ? Hot(s, 75) :
            s == 189 ? Hot(s, 80) :
            s <= 250 ? Hot(s, 75) :
            Hot(s, 93));

        Assert.Equal(new[] { 120, 371 }, fired);
    }

    [Fact]
    public void FiftyNineSecondsBelowTheClearMarkIsNotEnough()
    {
        var rule = new HeatAlert();
        Feed(rule, 0, 121, s => Hot(s));
        Feed(rule, 121, 60, s => Hot(s, 60));
        Assert.False(rule.Armed);

        Feed(rule, 181, 1, s => Hot(s, 60));
        Assert.True(rule.Armed);
    }

    [Fact]
    public void ALostSensorRearmsAfterTheCooldown()
    {
        var rule = new HeatAlert();
        Feed(rule, 0, 121, s => Hot(s));
        Feed(rule, 121, 60, s => Missing(s));
        Assert.False(rule.Armed);

        Feed(rule, 181, 1, s => Missing(s));
        Assert.True(rule.Armed);
    }

    [Fact]
    public void ResetRearmsAndStartsAFreshHold()
    {
        var rule = new HeatAlert();
        Feed(rule, 0, 121, s => Hot(s));
        rule.Reset();

        Assert.True(rule.Armed);
        Assert.Equal(new[] { 320 }, Feed(rule, 200, 121, s => Hot(s)));
    }
}
