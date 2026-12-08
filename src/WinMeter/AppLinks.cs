using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using Microsoft.Win32;

namespace WinMeter;

/// <summary>
/// WinMeter's shortcuts in the Start menu and on the desktop, so Windows search finds it like an installed app.
/// Both are the user's own (%APPDATA%\Microsoft\Windows\Start Menu\Programs and the desktop) and need no elevation.
/// </summary>
internal static class AppLinks
{
    private const string FileName = "WinMeter.lnk";
    private const string Description = "Windows tray system monitor";
    private const string KeyPath = @"Software\WinMeter";
    private const string StartMenuAddedValue = "StartMenuAdded";

    public static string StartMenuPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), FileName);

    public static string DesktopPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), FileName);

    public static bool InStartMenu => File.Exists(StartMenuPath);

    public static bool OnDesktop => File.Exists(DesktopPath);

    /// <summary>
    /// The published WinMeter.exe: the single file a release ships. A build from source runs WinMeter.dll
    /// next to its exe instead, so running from a clone or a worktree leaves the user's shortcuts alone.
    /// </summary>
    public static bool TryGetPublishedExe(out string exe)
    {
#pragma warning disable IL3000 // An empty Location is how a single-file app is told apart.
        var singleFile = typeof(AppLinks).Assembly.Location.Length == 0;
#pragma warning restore IL3000
        exe = Environment.ProcessPath ?? string.Empty;
        return singleFile && exe.Length > 0;
    }

    /// <summary>
    /// The first start adds WinMeter to the Start menu. Every start points the Start menu and desktop
    /// shortcuts at <paramref name="exe"/> when they open a WinMeter.exe that has moved or been replaced.
    /// A Start menu shortcut the user deleted is not added again.
    /// </summary>
    public static void Refresh(string exe)
    {
        var first = !WasStartMenuAdded();
        if (Follow(StartMenuPath, exe, create: first) && first)
        {
            MarkStartMenuAdded();
        }

        Follow(DesktopPath, exe, create: false);
    }

    /// <returns>False when Windows refused; the shortcut is then as it was.</returns>
    public static bool SetStartMenu(bool on)
    {
        // The user has chosen, so the first start no longer adds it.
        MarkStartMenuAdded();
        return Set(StartMenuPath, on);
    }

    /// <returns>False when Windows refused; the shortcut is then as it was.</returns>
    public static bool SetDesktop(bool on)
    {
        return Set(DesktopPath, on);
    }

    private static bool Set(string linkPath, bool on)
    {
        try
        {
            if (!on)
            {
                File.Delete(linkPath);
                return true;
            }

            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe))
            {
                return false;
            }

            ShellLink.Save(linkPath, exe, Description);
            return true;
        }
        catch (Exception error) when (IsRefusal(error))
        {
            return false;
        }
    }

    /// <returns>False when Windows refused to read or write the shortcut.</returns>
    private static bool Follow(string linkPath, string exe, bool create)
    {
        try
        {
            var exists = File.Exists(linkPath);
            var target = exists ? ShellLink.TargetOf(linkPath) : null;
            if (LinkRules.Plan(exists, target, exe, create) != LinkStep.Keep)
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
