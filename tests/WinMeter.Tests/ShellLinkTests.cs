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
    public void RepointingKeepsTheArgumentsAndMovesAnIconThatCameFromTheOldExe()
    {
        var link = Path.Combine(_folder, "WinMeter.lnk");
        var old = Path.Combine(_folder, "Downloads", "WinMeter.exe");
        var moved = Path.Combine(_folder, "Apps", "WinMeter.exe");
        ShellLink.Save(link, old, "Windows tray system monitor", "--theme light");

        ShellLink.Retarget(link, moved);

        var (target, arguments, icon) = ShellLink.Read(link);
        Assert.True(LinkRules.SamePath(moved, target!));
        Assert.Equal("--theme light", arguments);
        Assert.True(LinkRules.SamePath(moved, icon));
    }

    [Fact]
    public void RepointingKeepsAnIconOfTheUsersOwn()
    {
        var link = Path.Combine(_folder, "WinMeter.lnk");
        var own = Path.Combine(_folder, "Icons", "meter.ico");
        ShellLink.Save(link, Path.Combine(_folder, "WinMeter.exe"), "first");
        SetIcon(link, own);

        ShellLink.Retarget(link, Path.Combine(_folder, "Apps", "WinMeter.exe"));

        Assert.True(LinkRules.SamePath(own, ShellLink.Read(link).Icon));
    }

    [Fact]
    public void ReadingAFileThatIsNoShortcutThrowsInsteadOfGuessing()
    {
        var notALink = Path.Combine(_folder, "WinMeter.lnk");
        File.WriteAllText(notALink, "not a shortcut");

        Assert.ThrowsAny<Exception>(() => ShellLink.TargetOf(notALink));
    }

    // Changes the icon the way a user does in the shortcut's Properties, through the shell's own scripting object.
    private static void SetIcon(string link, string icon)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        var shortcut = shell.CreateShortcut(link);
        shortcut.IconLocation = icon + ",0";
        shortcut.Save();
    }
}
