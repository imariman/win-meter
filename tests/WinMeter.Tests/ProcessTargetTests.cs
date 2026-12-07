using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.AccessControl;
using WinMeter.Metrics;

namespace WinMeter.Tests;

// End() is only ever called on the test's own child processes, or on targets it refuses.
[SupportedOSPlatform("windows")]
public class ProcessTargetTests
{
    [Theory]
    [InlineData(0, "Idle")]
    [InlineData(4, "System")]
    public void NeverOffersIdleOrSystemAndOpensNoMenuForThem(int pid, string name)
    {
        var target = ProcessTarget.Read(pid, name, 1);

        Assert.False(target.CanEnd);
        Assert.False(target.HasActions);
        Assert.Contains("does not end", target.End());
    }

    [Fact]
    public void NeverOffersToEndItself()
    {
        var target = ProcessTarget.Read(Environment.ProcessId, "testhost", SampledStart(Environment.ProcessId));

        Assert.False(target.CanEnd);
        Assert.Contains("does not end", target.End());
        Assert.True(target.CanOpenLocation);
        Assert.True(target.HasActions);
    }

    [Fact]
    public void DropsThePidSuffixOfADuplicateName()
    {
        var pid = Environment.ProcessId;

        var target = ProcessTarget.Read(pid, "chrome (" + pid + ")", 0);

        Assert.Equal("chrome", target.Name);
        Assert.Equal("chrome (pid " + pid + ")", target.Title);
    }

    [Fact]
    public void KeepsAParenthesisThatIsNotThePid()
    {
        Assert.Equal("App (Preview)", ProcessTarget.Read(0, "App (Preview)", 0).Name);
    }

    [Fact]
    public void EndsTheProcessTheRowWasSampledFrom()
    {
        using var child = StartChild();
        try
        {
            // The start time comes from the process list, as for a dashboard row.
            var target = ProcessTarget.Read(child.Id, "PING", SampledStart(child.Id));

            Assert.True(target.CanEnd);
            Assert.True(target.MayEnd);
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
    public void NeverActsOnAPidThatNowBelongsToAnotherProcess()
    {
        using var child = StartChild();
        try
        {
            // The row was sampled from an earlier process that had this pid.
            var target = ProcessTarget.Read(child.Id, "PING", SampledStart(child.Id) - 10_000_000);

            Assert.False(target.CanEnd);
            Assert.False(target.HasActions);
            Assert.NotNull(target.End());
            Assert.False(child.HasExited);
        }
        finally
        {
            Stop(child);
        }
    }

    [Fact]
    public void GreysOutAndExplainsAProcessWindowsWillNotLetItEnd()
    {
        using var child = StartChild();
        try
        {
            DenyTerminate(child);
            var target = ProcessTarget.Read(child.Id, "PING", SampledStart(child.Id));

            Assert.True(target.CanEnd);
            Assert.False(target.MayEnd);
            Assert.Contains("did not let WinMeter end PING (pid " + child.Id + ")", target.End());
            Assert.False(child.HasExited);
        }
        finally
        {
            Stop(child); // The test's own handle still has every right.
        }
    }

    [Fact]
    public void ReportsAProcessThatHasAlreadyExited()
    {
        using var child = StartChild();
        try
        {
            var target = ProcessTarget.Read(child.Id, "PING", SampledStart(child.Id));
            Stop(child);

            Assert.Contains("already exited", target.End());
        }
        finally
        {
            Stop(child);
        }
    }

    private static long SampledStart(int pid)
    {
        using var list = new ProcessList();
        list.Sample(1, Environment.ProcessorCount);
        return list.Created[pid];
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

    // Denies PROCESS_TERMINATE to everyone on a new handle, the way a protected process does.
    private static void DenyTerminate(Process child)
    {
        var descriptor = new RawSecurityDescriptor("D:(D;;0x0001;;;WD)(A;;0x1FFFFF;;;WD)");
        var bytes = new byte[descriptor.BinaryLength];
        descriptor.GetBinaryForm(bytes, 0);
        Assert.True(SetKernelObjectSecurity(child.Handle, 4, bytes));
    }

    [DllImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetKernelObjectSecurity(IntPtr handle, int information, byte[] descriptor);
}
