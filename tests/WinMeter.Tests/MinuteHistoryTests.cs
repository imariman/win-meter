using WinMeter.Metrics;
using static WinMeter.Tests.Samples;

namespace WinMeter.Tests;

public class MinuteHistoryTests
{
    [Fact]
    public void AveragesEachMinuteAndKeepsTheMinuteInProgressLast()
    {
        var history = new MinuteHistory();
        var start = Utc(10, 0, 30);
        for (var s = 0; s < 150; s++)
        {
            var time = start.AddSeconds(s);
            var cpu = time.Minute switch
            {
                0 => 10,
                1 => s % 2 == 0 ? 90 : 30,
                _ => 50
            };
            history.Add(At(time, cpu));
        }

        var minutes = history.Copy(out var first);

        Assert.Equal(0, first);
        Assert.Equal(new[] { Utc(10, 0), Utc(10, 1), Utc(10, 2) }, minutes.Select(m => m.Time));
        Assert.Equal(new[] { 10d, 60d, 50d }, minutes.Select(m => m.CpuPercent));
        Assert.All(minutes, m => Assert.Empty(m.CorePercents));
        Assert.All(minutes, m => Assert.Empty(m.Zones));
        Assert.Equal(3, history.Copy(out _).Length);
    }

    [Fact]
    public void NamesTheProgramWithTheHighestAverage()
    {
        var history = new MinuteHistory();
        for (var s = 0; s < 60; s++)
        {
            // Three Chrome processes add up to 21% and beat a steady 8% process,
            // even though each of them alone is below it.
            history.Add(At(Utc(10, 0, s), 40,
                ("MsMpEng", 8, 300),
                ("chrome (4120)", 7, 900),
                ("chrome (7788)", 7, 800),
                ("chrome (9001)", 7, 700)));
        }

        var minute = Assert.Single(history.Copy(out _));

        Assert.Equal("chrome", minute.TopCpu[0].Name);
        Assert.Equal(21, minute.TopCpu[0].CpuPercent, 6);
        Assert.Equal("chrome", minute.TopMemory[0].Name);
        Assert.Equal(2400, minute.TopMemory[0].MemoryBytes);

        // A minute's leader is a program, not one process, so it gets no End task menu.
        Assert.Equal(0, minute.TopCpu[0].Pid);
        Assert.Equal(0, minute.TopMemory[0].Pid);
    }

    [Fact]
    public void NamesTheGpuProgramWithTheHighestAverage()
    {
        var history = new MinuteHistory();
        for (var s = 0; s < 60; s++)
        {
            // The game is busier while it runs, but only for 15 seconds. Chrome counts as its
            // busiest process each second, 30%, not 30% + 15%.
            var sample = At(Utc(10, 0, s), 10);
            history.Add(s < 15
                ? sample.WithGpu(("game", 60))
                : sample.WithGpu(("chrome (4120)", 30), ("chrome (7788)", 15)));
        }

        var minute = Assert.Single(history.Copy(out _));

        var leader = Assert.Single(minute.TopGpu);
        Assert.Equal("chrome", leader.Name);
        Assert.Equal(22.5, leader.Percent, 6);
        Assert.Equal(0, leader.Pid);
    }

    [Fact]
    public void AveragesTheGpuProgramOverTheSamplesWhereTheGpuWasReady()
    {
        var history = new MinuteHistory();
        for (var s = 0; s < 60; s++)
        {
            // Half the minute the GPU reading is unavailable, but a process list came along.
            var sample = At(Utc(10, 0, s), 10).WithGpu(("game", 40)) with { GpuPercent = 40 };
            history.Add(s < 30 ? sample with { GpuReady = false, GpuPercent = 0 } : sample);
        }

        var minute = Assert.Single(history.Copy(out _));

        Assert.Equal(40, minute.GpuPercent);
        Assert.Equal(40, minute.TopGpu[0].Percent, 6);
    }

    [Fact]
    public void AGapNamesNoGpuProgram()
    {
        var history = new MinuteHistory();
        history.Add(At(Utc(10, 0, 30), 10).WithGpu(("game", 50)));
        history.Add(At(Utc(10, 2, 10), 10).WithGpu(("game", 50)));

        var minutes = history.Copy(out _);

        Assert.Equal("game", minutes[0].TopGpu[0].Name);
        Assert.Empty(minutes[1].TopGpu);
    }

    [Fact]
    public void LeavesUnavailableReadingsOutOfTheAverage()
    {
        var history = new MinuteHistory();
        for (var s = 0; s < 60; s++)
        {
            var sample = At(Utc(10, 0, s), 10);
            if (s < 20)
            {
                // The sensor drops out for 20 seconds and reports a placeholder zero.
                sample = sample with { TempReady = false, TempCelsius = 0 };
            }

            history.Add(sample);
        }

        var minute = Assert.Single(history.Copy(out _));

        Assert.True(minute.TempReady);
        Assert.Equal(60, minute.TempCelsius);
    }

    [Fact]
    public void AMinuteWithNoReadingIsNaN()
    {
        var history = new MinuteHistory();
        history.Add(At(Utc(10, 0, 5), 10) with { BatteryPresent = false, BatteryPercent = 0 });

        var minute = Assert.Single(history.Copy(out _));

        Assert.False(minute.BatteryPresent);
        Assert.True(double.IsNaN(minute.BatteryPercent));
    }

    [Fact]
    public void FillsMinutesWithoutSamplesWithGaps()
    {
        var history = new MinuteHistory();
        history.Add(At(Utc(21, 59, 30), 30));
        history.Add(At(Utc(22, 3, 10), 40));

        var minutes = history.Copy(out _);

        Assert.Equal(new[] { Utc(21, 59), Utc(22, 0), Utc(22, 1), Utc(22, 2), Utc(22, 3) }, minutes.Select(m => m.Time));
        Assert.True(minutes[0].HasDelta);
        Assert.All(minutes[1..4], gap =>
        {
            Assert.False(gap.HasDelta);
            Assert.True(double.IsNaN(gap.CpuPercent));
            Assert.Empty(gap.TopCpu);
        });
        Assert.Equal(40, minutes[4].CpuPercent);
    }

    [Fact]
    public void KeepsTheLast24HoursOfClockTimeAcrossALongSleep()
    {
        var history = new MinuteHistory();
        var start = Utc(0, 0);
        for (var m = 0; m < 600; m++)
        {
            history.Add(At(start.AddMinutes(m), 10));
        }

        // Asleep for 20 hours, then awake for an hour.
        var wake = start.AddMinutes(600 + 20 * 60);
        for (var m = 0; m < 60; m++)
        {
            history.Add(At(wake.AddMinutes(m), 20));
        }

        var minutes = history.Copy(out var first);
        var newest = wake.AddMinutes(59);

        Assert.Equal(MinuteHistory.Limit + 1, minutes.Length);
        Assert.Equal(newest, minutes[^1].Time);
        Assert.Equal(newest.AddMinutes(-MinuteHistory.Limit), minutes[0].Time);
        for (var i = 1; i < minutes.Length; i++)
        {
            Assert.Equal(TimeSpan.FromMinutes(1), minutes[i].Time - minutes[i - 1].Time);
        }

        Assert.Equal(600 + 20 * 60 + 59 - MinuteHistory.Limit, first);
        Assert.Equal(20 * 60, minutes.Count(m => !m.HasDelta));
    }

    [Fact]
    public void AGapLongerThanADayKeepsOnlyADayOfGaps()
    {
        var history = new MinuteHistory();
        history.Add(At(Utc(10, 0), 10));
        history.Add(At(Utc(10, 0).AddDays(3), 20));

        var minutes = history.Copy(out _);

        Assert.Equal(MinuteHistory.Limit + 1, minutes.Length);
        Assert.All(minutes[..^1], gap => Assert.False(gap.HasDelta));
        Assert.Equal(Utc(10, 0).AddDays(3), minutes[^1].Time);
    }

    [Fact]
    public void AClockThatGoesBackStartsANewMinuteWithoutGaps()
    {
        var history = new MinuteHistory();
        history.Add(At(Utc(3, 0, 10), 10));
        history.Add(At(Utc(2, 0, 11), 20));

        Assert.Equal(2, history.Copy(out _).Length);
    }
}
