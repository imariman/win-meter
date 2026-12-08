namespace WinMeter.Tests;

public class LinkRulesTests
{
    private const string Exe = @"C:\Users\me\Apps\WinMeter.exe";

    [Fact]
    public void FirstStartMakesTheMissingShortcut()
    {
        Assert.Equal(LinkStep.Create, LinkRules.Plan(exists: false, target: null, Exe, create: true));
    }

    [Fact]
    public void LaterStartsLeaveADeletedShortcutDeleted()
    {
        Assert.Equal(LinkStep.Keep, LinkRules.Plan(exists: false, target: null, Exe, create: false));
    }

    [Theory]
    [InlineData(@"C:\Users\me\Apps\WinMeter.exe")]
    [InlineData(@"c:\users\ME\apps\winmeter.EXE")]
    [InlineData(@"C:\Users\me\Apps\..\Apps\WinMeter.exe")]
    public void KeepsAShortcutThatAlreadyOpensThisExe(string target)
    {
        Assert.Equal(LinkStep.Keep, LinkRules.Plan(exists: true, target, Exe, create: true));
    }

    [Theory]
    [InlineData(@"C:\Users\me\Downloads\WinMeter.exe")]
    [InlineData(@"C:\Users\me\Downloads\WinMeter (1).exe")]
    [InlineData(@"D:\Tools\winmeter-0.3.1.exe")]
    public void PointsAShortcutToAMovedWinMeterHere(string target)
    {
        Assert.Equal(LinkStep.Retarget, LinkRules.Plan(exists: true, target, Exe, create: false));
    }

    [Theory]
    [InlineData(@"C:\Tools\SomethingElse.exe")]
    [InlineData(@"C:\Tools\WinMeter.bat")]
    [InlineData(@"C:\Tools\WinMeter\Monitor.exe")]
    public void LeavesTheUsersOwnShortcutOfTheSameNameAlone(string target)
    {
        Assert.Equal(LinkStep.Keep, LinkRules.Plan(exists: true, target, Exe, create: true));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void LeavesAShortcutItCannotReadAlone(string? target)
    {
        Assert.Equal(LinkStep.Keep, LinkRules.Plan(exists: true, target, Exe, create: true));
    }

    [Theory]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    [InlineData(true, true, false)]
    [InlineData(true, false, false)]
    public void RecordsTheStartMenuShortcutOnlyAfterTheFirstStartWrites(bool alreadyAdded, bool succeeded, bool marks)
    {
        Assert.Equal(marks, LinkRules.MarksStartMenuAdded(alreadyAdded, succeeded));
    }

    [Theory]
    [InlineData("\"C:\\Apps\\WinMeter.exe\"", @"C:\Apps\WinMeter.exe", "")]
    [InlineData("\"C:\\My Apps\\WinMeter.exe\" --theme dark", @"C:\My Apps\WinMeter.exe", " --theme dark")]
    [InlineData("  \"C:\\Apps\\WinMeter.exe\"  ", @"C:\Apps\WinMeter.exe", "")]
    [InlineData(@"C:\My Apps\WinMeter.exe --theme light", @"C:\My Apps\WinMeter.exe", " --theme light")]
    [InlineData(@"C:\Apps\WinMeter.exe", @"C:\Apps\WinMeter.exe", "")]
    [InlineData("\"C:\\Apps\\WinMeter.exe", @"C:\Apps\WinMeter.exe", "")]
    public void SplitsTheRunCommandIntoProgramAndArguments(string command, string program, string rest)
    {
        Assert.Equal((program, rest), LinkRules.SplitCommand(command));
    }

    [Fact]
    public void PathsWithCharactersWindowsRejectsAreNeverTheSame()
    {
        Assert.False(LinkRules.SamePath("C:\\a\0b.exe", Exe));
    }
}
