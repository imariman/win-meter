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
            new ProcessLoad("MsMpEng", 8, 300),
            new ProcessLoad("chrome (4120)", 7, 900),
            new ProcessLoad("chrome (7788)", 6, 800)
        };

        var cpu = Assert.Single(ProcessGroups.Busiest(ranked, byCpu: true));
        var memory = Assert.Single(ProcessGroups.Busiest(ranked, byCpu: false));

        Assert.Equal("chrome", cpu.Name);
        Assert.Equal(13, cpu.CpuPercent, 6);
        Assert.Equal("chrome", memory.Name);
        Assert.Equal(1700, memory.MemoryBytes);
    }

    [Fact]
    public void BusiestKeepsTheFirstRankedOnATie()
    {
        var ranked = new[] { new ProcessLoad("a", 5, 0), new ProcessLoad("b", 5, 0) };

        Assert.Equal("a", ProcessGroups.Busiest(ranked, byCpu: true)[0].Name);
    }

    [Fact]
    public void BusiestOfNothingIsEmpty()
    {
        Assert.Empty(ProcessGroups.Busiest(Array.Empty<ProcessLoad>(), byCpu: true));
    }
}
