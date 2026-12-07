using System.Diagnostics;

namespace WinMeter.Tests;

// End() is only ever called on the test's own child processes, or on targets it refuses.
public class ProcessTargetTests
{
    [Theory]
    [InlineData(0, "Idle")]
    [InlineData(4, "System")]
    public void NeverOffersToEndIdleOrSystem(int pid, string name)
    {
        var target = ProcessTarget.Read(pid, name);

        Assert.False(target.CanEnd);
        Assert.Contains("does not end", target.End());
    }

    [Fact]
    public void NeverOffersToEndItself()
    {
        var target = ProcessTarget.Read(Environment.ProcessId, "testhost");

        Assert.False(target.CanEnd);
        Assert.Contains("does not end", target.End());
        Assert.True(target.CanOpenLocation);
        Assert.True(File.Exists(target.ImagePath));
    }

    [Fact]
    public void DropsThePidSuffixOfADuplicateName()
    {
        var pid = Environment.ProcessId;

        var target = ProcessTarget.Read(pid, "chrome (" + pid + ")");

        Assert.Equal("chrome", target.Name);
        Assert.Equal("chrome (pid " + pid + ")", target.Title);
    }

    [Fact]
    public void KeepsAParenthesisThatIsNotThePid()
    {
        Assert.Equal("App (Preview)", ProcessTarget.Read(0, "App (Preview)").Name);
    }

    [Fact]
    public void EndsAProcess()
    {
        using var child = StartChild();
        try
        {
            var target = ProcessTarget.Read(child.Id, "PING");

            Assert.True(target.CanEnd);
            Assert.EndsWith("ping.exe", target.ImagePath, StringComparison.OrdinalIgnoreCase);
            Assert.Null(target.End());
            Assert.True(child.WaitForExit(5000));
        }
        finally
        {
            Stop(child);
        }
    }

    [Fact]
    public void ReportsAProcessThatHasAlreadyExited()
    {
        using var child = StartChild();
        var target = ProcessTarget.Read(child.Id, "PING");
        Stop(child);

        Assert.Contains("already exited", target.End());
    }

    private static Process StartChild()
    {
        var start = new ProcessStartInfo("ping.exe", "-n 60 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        };
        return Process.Start(start)!;
    }

    private static void Stop(Process child)
    {
        if (!child.HasExited)
        {
            child.Kill();
        }

        child.WaitForExit();
    }
}
