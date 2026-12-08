using System.Runtime.Versioning;

namespace WinMeter.Tests;

// Writes real .lnk files through the shell's ShellLink object, in a folder of the test's own.
[SupportedOSPlatform("windows")]
public sealed class ShellLinkTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("winmeter-links-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void ReadsBackTheProgramItWasSavedWith()
    {
        var link = Path.Combine(_folder, "WinMeter.lnk");
        var target = Path.Combine(_folder, "Apps", "WinMeter.exe");

        ShellLink.Save(link, target, "Windows tray system monitor");

        Assert.True(File.Exists(link));
        Assert.True(LinkRules.SamePath(target, ShellLink.TargetOf(link)!));
    }

    [Fact]
    public void SavingAgainPointsTheSameFileElsewhere()
    {
        var link = Path.Combine(_folder, "WinMeter.lnk");
        var moved = Path.Combine(_folder, "Moved", "WinMeter (1).exe");
        ShellLink.Save(link, Path.Combine(_folder, "WinMeter.exe"), "first");

        ShellLink.Save(link, moved, "second");

        Assert.True(LinkRules.SamePath(moved, ShellLink.TargetOf(link)!));
    }

    [Fact]
    public void ReadingAFileThatIsNoShortcutThrowsInsteadOfGuessing()
    {
        var notALink = Path.Combine(_folder, "WinMeter.lnk");
        File.WriteAllText(notALink, "not a shortcut");

        Assert.ThrowsAny<Exception>(() => ShellLink.TargetOf(notALink));
    }
}
