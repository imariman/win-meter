using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace WinMeter;

/// <summary>
/// WinMeter's shortcuts in the Start menu and on the desktop, so Windows search finds it like an installed app.
/// Both are the user's own (%APPDATA%\Microsoft\Windows\Start Menu\Programs and the desktop) and need no elevation.
/// A WinMeter.lnk that opens another program is the user's, and is never replaced, repointed or deleted.
/// </summary>
internal static class AppLinks
{
    private const string FileName = "WinMeter.lnk";
    private const string Description = "Windows tray system monitor";
    private const string KeyPath = @"Software\WinMeter";
    private const string StartMenuAddedValue = "StartMenuAdded";

    /// <summary>Null when Windows has no Start menu folder for the user.</summary>
    public static string? StartMenuPath => LinkIn(Environment.SpecialFolder.Programs);

    /// <summary>Null when the user's desktop folder is missing, for example a redirected one that is offline.</summary>
    public static string? DesktopPath => LinkIn(Environment.SpecialFolder.DesktopDirectory);

    public static bool InStartMenu => IsWinMeters(StartMenuPath);

    public static bool OnDesktop => IsWinMeters(DesktopPath);

    /// <summary>
    /// The published WinMeter.exe: the single file a release ships. A build from source runs WinMeter.dll
    /// next to its exe instead, so running from a clone or a worktree leaves the user's shortcuts alone.
    /// A copy renamed to something that does not start with WinMeter is left out too, because a later
    /// WinMeter.exe would not know the shortcuts pointing at it as its own.
    /// </summary>
    public static bool TryGetPublishedExe(out string exe)
    {
#pragma warning disable IL3000 // An empty Location is how a single-file app is told apart.
        var singleFile = typeof(AppLinks).Assembly.Location.Length == 0;
#pragma warning restore IL3000
        exe = Environment.ProcessPath ?? string.Empty;
        return singleFile && exe.Length > 0 && LinkRules.IsWinMeter(exe);
    }

    /// <summary>
    /// The first start adds WinMeter to the Start menu. Every start points the Start menu and desktop
    /// shortcuts at <paramref name="exe"/> when they open a WinMeter.exe that has moved or been replaced.
    /// A Start menu shortcut the user deleted is not added again.
    /// </summary>
    public static void Refresh(string exe)
    {
        var added = WasStartMenuAdded();
        var succeeded = Follow(StartMenuPath, exe, create: !added);
        if (LinkRules.MarksStartMenuAdded(added, succeeded))
        {
            MarkStartMenuAdded();
        }

        Follow(DesktopPath, exe, create: false);
    }

    /// <returns>False when the change was not made: Windows refused, or a WinMeter.lnk there opens another program.</returns>
    public static bool SetStartMenu(bool on)
    {
        // The user has chosen, so the first start no longer adds it.
        MarkStartMenuAdded();
        return Set(StartMenuPath, on);
    }

    /// <returns>False when the change was not made: Windows refused, or a WinMeter.lnk there opens another program.</returns>
    public static bool SetDesktop(bool on)
    {
        return Set(DesktopPath, on);
    }

    private static string? LinkIn(Environment.SpecialFolder folder)
    {
        var path = Environment.GetFolderPath(folder);
        return path.Length == 0 ? null : Path.Combine(path, FileName);
    }

    private static bool Set(string? linkPath, bool on)
    {
        if (linkPath == null || !TryGetPublishedExe(out var exe))
        {
            return false;
        }

        try
        {
            var exists = File.Exists(linkPath);
            if (exists && !IsWinMeters(linkPath))
            {
                return false;
            }

            if (!on)
            {
                File.Delete(linkPath);
            }
            else if (!exists)
            {
                ShellLink.Save(linkPath, exe, Description);
            }

            return true;
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return false;
        }
    }

    /// <returns>False when there is no folder for it, or Windows refused to read or write the shortcut.</returns>
    private static bool Follow(string? linkPath, string exe, bool create)
    {
        if (linkPath == null)
        {
            return false;
        }

        try
        {
            var exists = File.Exists(linkPath);
            var target = exists ? ShellLink.TargetOf(linkPath) : null;
            switch (LinkRules.Plan(exists, target, exe, create))
            {
                case LinkStep.Create:
                    ShellLink.Save(linkPath, exe, Description);
                    break;
                case LinkStep.Retarget:
                    ShellLink.Retarget(linkPath, exe);
                    break;
            }

            return true;
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return false;
        }
    }

    /// <summary>Whether <paramref name="linkPath"/> is there and opens a WinMeter executable.</summary>
    private static bool IsWinMeters(string? linkPath)
    {
        if (linkPath == null || !File.Exists(linkPath))
        {
            return false;
        }

        try
        {
            return ShellLink.TargetOf(linkPath) is { } target && LinkRules.IsWinMeter(target);
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return false;
        }
    }

    private static bool WasStartMenuAdded()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: false);
            return key?.GetValue(StartMenuAddedValue) is int added && added != 0;
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
            // Unreadable counts as added, so WinMeter never adds the shortcut over and over.
            return true;
        }
    }

    private static void MarkStartMenuAdded()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(KeyPath, writable: true);
            key.SetValue(StartMenuAddedValue, 1, RegistryValueKind.DWord);
        }
        catch (Exception error) when (error is SecurityException or UnauthorizedAccessException or IOException)
        {
        }
    }

    private static bool IsRefusal(Exception error)
    {
        return error is COMException or IOException or UnauthorizedAccessException or SecurityException
            or ArgumentException or NotSupportedException or InvalidCastException;
    }
}
