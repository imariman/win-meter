using WinMeter.Metrics;

namespace WinMeter.Tests;

public class ProcessGroupsTests
{
    [Theory]
    [InlineData("chrome (4120)", "chrome")]
    [InlineData("chrome", "chrome")]
    [InlineData("Memory Compression", "Memory Compression")]
    [InlineData("App (Preview)", "App (Preview)")]
    [InlineData("tool ()", "tool ()")]
    [InlineData("(12)", "(12)")]
    public void ProgramDropsOnlyAPidSuffix(string name, string program)
    {
        Assert.Equal(program, ProcessGroups.Program(name));
    }

    [Fact]
    public void BusiestAddsUpTheProcessesOfAProgram()
    {
        var ranked = new[]
        {
            new ProcessLoad(3100, "MsMpEng", 8, 300),
            new ProcessLoad(4120, "chrome (4120)", 7, 900),
            new ProcessLoad(7788, "chrome (7788)", 6, 800)
        };

        var cpu = Assert.Single(ProcessGroups.Busiest(ranked, byCpu: true));
        var memory = Assert.Single(ProcessGroups.Busiest(ranked, byCpu: false));

        Assert.Equal("chrome", cpu.Name);
        Assert.Equal(0, cpu.Pid);
        Assert.Equal(13, cpu.CpuPercent, 6);
        Assert.Equal("chrome", memory.Name);
        Assert.Equal(1700, memory.MemoryBytes);
    }

    [Fact]
    public void BusiestKeepsTheFirstRankedOnATie()
    {
        var ranked = new[] { new ProcessLoad(1, "a", 5, 0), new ProcessLoad(2, "b", 5, 0) };

        Assert.Equal("a", ProcessGroups.Busiest(ranked, byCpu: true)[0].Name);
    }

    [Fact]
    public void BusiestOfNothingIsEmpty()
    {
        Assert.Empty(ProcessGroups.Busiest(Array.Empty<ProcessLoad>(), byCpu: true));
        Assert.Empty(ProcessGroups.Busiest(Array.Empty<GpuProcessLoad>()));
    }

    [Fact]
    public void BusiestGpuProgramIsThatOfTheBusiestProcess()
    {
        // Chrome's processes would add up to 70%, but on different engine types the chart
        // never shows them added, so the game at 40% leads.
        var ranked = new[]
        {
            new GpuProcessLoad(300, "game", 40, "3D"),
            new GpuProcessLoad(4120, "chrome (4120)", 35, "3D"),
            new GpuProcessLoad(7788, "chrome (7788)", 35, "VideoDecode")
        };

        var busiest = Assert.Single(ProcessGroups.Busiest(ranked));

        Assert.Equal(new GpuProcessLoad(0, "game", 40, "3D"), busiest);
    }

    [Fact]
    public void BusiestGpuProgramDropsThePidAndKeepsTheFirstRankedOnATie()
    {
        var ranked = new[] { new GpuProcessLoad(4120, "chrome (4120)", 25, "3D"), new GpuProcessLoad(5, "obs64", 25, "VideoEncode") };

        Assert.Equal(new GpuProcessLoad(0, "chrome", 25, "3D"), ProcessGroups.Busiest(ranked)[0]);
    }
}
