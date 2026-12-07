using WinMeter.Metrics;

namespace WinMeter.Tests;

public class GpuEnginesTests
{
    private const string Luid = "luid_0x00000000_0x00015b36";
    private const string OtherLuid = "luid_0x00000000_0x00015fe1";

    private static readonly Dictionary<int, string> Names = new()
    {
        [100] = "game",
        [200] = "chrome",
        [300] = "chrome",
        [400] = "dwm",
        [500] = "obs64"
    };

    [Theory]
    [InlineData(@"\GPU Engine(pid_1234_luid_0x00000000_0x00015b36_phys_0_eng_0_engtype_3D)\Utilization Percentage", 1234)]
    [InlineData("pid_1234_luid_0x00000000_0x00015b36_phys_0_eng_0_engtype_3D", 1234)]
    [InlineData(@"\GPU Engine(PID_7_luid_0x0_0x1_phys_0_eng_3_engtype_Copy)\Utilization Percentage", 7)]
    // Translated names may hold parentheses of their own, before and after the instance.
    [InlineData(@"\GPU-Engine (Grafik)(pid_42_luid_0x0_0x1_phys_0_eng_0_engtype_3D)\Auslastung (%)", 42)]
    [InlineData(@"\Moteur GPU(pid_9_luid_0x0_0x1_phys_0_eng_0_engtype_3D)\Utilisation (pid_1_x)", 9)]
    [InlineData(@"\GPU Engine(luid_0x00000000_0x00015b36_phys_0_eng_0_engtype_3D)\Utilization Percentage", 0)]
    [InlineData(@"\GPU Engine(pid__luid_0x0_0x1_phys_0_eng_0_engtype_3D)\Utilization Percentage", 0)]
    [InlineData(@"\GPU Engine(pid_12)\Utilization Percentage", 0)]
    [InlineData(@"\GPU Engine(rapid_5_luid_0x0_0x1_phys_0_eng_0_engtype_3D)\Utilization Percentage", 0)]
    public void PidIsReadFromTheStartOfTheInstance(string path, int pid)
    {
        Assert.Equal(pid, GpuEngines.Pid(path));
    }

    [Fact]
    public void ARefreshKeepsListedCountersAndChangesOnlyTheRest()
    {
        const string kept = @"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_0_engtype_3D)\Utilization Percentage";
        const string gone = @"\GPU Engine(pid_2_luid_0x0_0x1_phys_0_eng_0_engtype_3D)\Utilization Percentage";
        const string added = @"\GPU Engine(pid_3_luid_0x0_0x1_phys_0_eng_4_engtype_VideoDecode)\Utilization Percentage";
        const string unused = @"\GPU Engine(pid_3_luid_0x0_0x1_phys_0_eng_10_engtype_GDI)\Utilization Percentage";

        var changes = GpuEngines.Changes(new[] { kept, gone }, new[] { kept.ToUpperInvariant(), added, unused, added });

        Assert.Equal(new[] { gone }, changes.Gone);
        Assert.Equal(new[] { added }, changes.Added);
    }

    [Fact]
    public void TheFirstRefreshAddsEveryUsefulCounterAndAnEmptyListRemovesAll()
    {
        var paths = new[]
        {
            @"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_0_engtype_3D)\Utilization Percentage",
            @"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_2_engtype_Copy)\Utilization Percentage"
        };

        var first = GpuEngines.Changes(Array.Empty<string>(), paths);
        var none = GpuEngines.Changes(paths, Array.Empty<string>());

        Assert.Empty(first.Gone);
        Assert.Equal(paths, first.Added);
        Assert.Equal(paths.OrderBy(p => p), none.Gone.OrderBy(p => p));
        Assert.Empty(none.Added);
    }

    [Theory]
    [InlineData(@"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_0_engtype_3d)\Utilization Percentage", "3D")]
    [InlineData(@"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_4_engtype_videodecode)\Utilization Percentage", "VideoDecode")]
    [InlineData(@"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_9_engtype_VideoProcessing)\Utilization Percentage", "VideoProcessing")]
    [InlineData(@"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_10_engtype_gdi)\Utilization Percentage", null)]
    [InlineData(@"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_13_engtype_security_1)\Utilization Percentage", null)]
    [InlineData(@"\GPU Engine(pid_1_luid_0x0_0x1_phys_0_eng_0)\Utilization Percentage", null)]
    public void OnlyTheEngineTypesTheLoadCountsAreUseful(string path, string? type)
    {
        Assert.Equal(type, GpuEngines.UsefulType(path));
    }

    [Fact]
    public void AProcessIsAsBusyAsItsBusiestEngineType()
    {
        var engines = new[]
        {
            // The game's two 3D engines add up to 50%, more than its 30% copy engine.
            new GpuEngineSample(100, Luid, "3D", 20),
            new GpuEngineSample(100, Luid, "3D", 30),
            new GpuEngineSample(100, Luid, "Copy", 30),
            new GpuEngineSample(500, Luid, "VideoEncode", 12)
        };

        var ranked = GpuEngines.RankProcesses(engines, Names, 5);

        Assert.Equal(new[]
        {
            new GpuProcessLoad(100, "game", 50, "3D"),
            new GpuProcessLoad(500, "obs64", 12, "VideoEncode")
        }, ranked);
    }

    [Fact]
    public void AdaptersAreNotAddedTogether()
    {
        var engines = new[]
        {
            new GpuEngineSample(100, Luid, "3D", 40),
            new GpuEngineSample(100, OtherLuid, "3D", 25)
        };

        Assert.Equal(40, Assert.Single(GpuEngines.RankProcesses(engines, Names, 5)).Percent);
    }

    [Fact]
    public void AnEngineTypeStaysWithin100Percent()
    {
        var engines = new[]
        {
            new GpuEngineSample(100, Luid, "3D", 70),
            new GpuEngineSample(100, Luid, "3D", 60)
        };

        Assert.Equal(100, Assert.Single(GpuEngines.RankProcesses(engines, Names, 5)).Percent);
    }

    [Fact]
    public void SkipsIdleSystemAndUnknownProcesses()
    {
        var engines = new[]
        {
            new GpuEngineSample(0, Luid, "3D", 9),
            new GpuEngineSample(999, Luid, "3D", 80),
            new GpuEngineSample(400, Luid, "3D", 0.05),
            new GpuEngineSample(100, Luid, "3D", 0.2)
        };

        var ranked = GpuEngines.RankProcesses(engines, Names, 5);

        Assert.Equal("game", Assert.Single(ranked).Name);
    }

    [Fact]
    public void TellsSameNamedProcessesApartAndKeepsTheLimit()
    {
        var engines = new[]
        {
            new GpuEngineSample(200, Luid, "3D", 30),
            new GpuEngineSample(300, Luid, "VideoDecode", 20),
            new GpuEngineSample(100, Luid, "3D", 10),
            new GpuEngineSample(400, Luid, "3D", 5)
        };

        var ranked = GpuEngines.RankProcesses(engines, Names, 3);

        Assert.Equal(new[] { "chrome (200)", "chrome (300)", "game" }, ranked.Select(p => p.Name));
    }
}
