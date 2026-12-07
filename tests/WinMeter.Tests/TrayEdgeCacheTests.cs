using WinMeter.Ui;

namespace WinMeter.Tests;

public class TrayEdgeCacheTests
{
    private static readonly DateTime Start = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static int Begin(TrayEdgeCache cache, DateTime now)
    {
        Assert.True(cache.TryBegin(now, out var id));
        return id;
    }

    [Fact]
    public void KeepsTheStripHiddenUntilAnAnswer()
    {
        var cache = new TrayEdgeCache();

        Begin(cache, Start);

        Assert.Null(cache.Inset);
        Assert.False(cache.TryBegin(Start.AddSeconds(1), out _));
    }

    [Fact]
    public void AFailedFirstQueryKeepsTheStripHiddenAndAsksSoon()
    {
        var cache = new TrayEdgeCache();
        var id = Begin(cache, Start);

        Assert.False(cache.Complete(id, null, Start));

        Assert.Null(cache.Inset);
        Assert.False(cache.TryBegin(Start + TrayEdgeCache.Retry - TimeSpan.FromMilliseconds(1), out _));
        Assert.True(cache.TryBegin(Start + TrayEdgeCache.Retry, out _));
    }

    [Fact]
    public void ChecksTheFirstAnswerSoonAndLaterOnesNowAndThen()
    {
        var cache = new TrayEdgeCache();

        Assert.True(cache.Complete(Begin(cache, Start), 180, Start));
        Assert.Equal(180, cache.Inset);
        var second = Start + TrayEdgeCache.Retry;
        Assert.False(cache.Complete(Begin(cache, second), 180, second));

        Assert.False(cache.TryBegin(second + TrayEdgeCache.Fresh - TimeSpan.FromMilliseconds(1), out _));
        Assert.True(cache.TryBegin(second + TrayEdgeCache.Fresh, out _));
    }

    [Fact]
    public void AFailureKeepsTheLastGoodInset()
    {
        var cache = new TrayEdgeCache();
        cache.Complete(Begin(cache, Start), 180, Start);
        var later = Start + TrayEdgeCache.Retry;

        Assert.False(cache.Complete(Begin(cache, later), null, later));

        Assert.Equal(180, cache.Inset);
        Assert.True(cache.TryBegin(later + TrayEdgeCache.Retry, out _));
    }

    [Fact]
    public void OneEmptyAnswerKeepsTheLastGoodInset()
    {
        var cache = new TrayEdgeCache();
        cache.Complete(Begin(cache, Start), 180, Start);
        var later = Start + TrayEdgeCache.Retry;

        Assert.False(cache.Complete(Begin(cache, later), 0, later));

        Assert.Equal(180, cache.Inset);
        Assert.True(cache.TryBegin(later + TrayEdgeCache.Retry, out _));
    }

    [Fact]
    public void TwoEmptyAnswersInARowMeanNoTray()
    {
        var cache = new TrayEdgeCache();
        cache.Complete(Begin(cache, Start), 0, Start);
        Assert.Null(cache.Inset);
        var later = Start + TrayEdgeCache.Retry;

        Assert.True(cache.Complete(Begin(cache, later), 0, later));

        Assert.Equal(0, cache.Inset);
        Assert.False(cache.TryBegin(later + TrayEdgeCache.Fresh - TimeSpan.FromMilliseconds(1), out _));
    }

    [Fact]
    public void AFoundTrayBetweenEmptyAnswersStartsTheCountAgain()
    {
        var cache = new TrayEdgeCache();
        var now = Start;
        foreach (var answer in new int?[] { 0, 180, 0 })
        {
            cache.Complete(Begin(cache, now), answer, now);
            now += TrayEdgeCache.Fresh;
        }

        Assert.Equal(180, cache.Inset);
    }

    [Fact]
    public void ForgetDropsTheAnswerOfAQueryStillOut()
    {
        var cache = new TrayEdgeCache();
        cache.Complete(Begin(cache, Start), 180, Start);
        var later = Start + TrayEdgeCache.Retry;
        var old = Begin(cache, later);

        cache.Forget();
        var fresh = Begin(cache, later);

        Assert.False(cache.Complete(old, 240, later));
        Assert.Equal(180, cache.Inset);
        Assert.True(cache.Complete(fresh, 210, later));
        Assert.Equal(210, cache.Inset);
    }

    [Fact]
    public void ChecksTheFirstAnswerAfterForgetSoon()
    {
        var cache = new TrayEdgeCache();
        cache.Complete(Begin(cache, Start), 180, Start);
        var second = Start + TrayEdgeCache.Retry;
        cache.Complete(Begin(cache, second), 180, second);

        cache.Forget();
        var third = second + TimeSpan.FromSeconds(1);
        cache.Complete(Begin(cache, third), 200, third);

        Assert.True(cache.TryBegin(third + TrayEdgeCache.Retry, out _));
    }

    [Fact]
    public void ForgetStartsTheEmptyCountAgain()
    {
        var cache = new TrayEdgeCache();
        cache.Complete(Begin(cache, Start), 180, Start);
        var later = Start + TrayEdgeCache.Retry;
        cache.Complete(Begin(cache, later), 0, later);

        cache.Forget();
        cache.Complete(Begin(cache, later), 0, later);

        Assert.Equal(180, cache.Inset);
    }

    [Fact]
    public void AQueryThatHangsCountsAsFailedAndItsLateAnswerIsDropped()
    {
        var cache = new TrayEdgeCache();
        var stuck = Begin(cache, Start);

        Assert.False(cache.TryBegin(Start + TrayEdgeCache.Timeout - TimeSpan.FromMilliseconds(1), out _));
        var timedOut = Start + TrayEdgeCache.Timeout;
        Assert.False(cache.TryBegin(timedOut, out _));
        var next = Begin(cache, timedOut + TrayEdgeCache.Retry);

        Assert.False(cache.Complete(stuck, 0, timedOut + TrayEdgeCache.Retry));
        Assert.True(cache.Complete(next, 180, timedOut + TrayEdgeCache.Retry));
        Assert.Equal(180, cache.Inset);
    }

    [Fact]
    public void LimitsHowManyQueriesAreOutAtOnce()
    {
        var cache = new TrayEdgeCache();
        var first = Begin(cache, Start);
        var now = Start + TrayEdgeCache.Timeout;
        cache.TryBegin(now, out _);
        now += TrayEdgeCache.Retry;
        Begin(cache, now);
        now += TrayEdgeCache.Timeout;
        cache.TryBegin(now, out _);
        now += TrayEdgeCache.Retry;

        Assert.False(cache.TryBegin(now, out _));

        cache.Complete(first, null, now);
        Assert.True(cache.TryBegin(now, out _));
    }
}
