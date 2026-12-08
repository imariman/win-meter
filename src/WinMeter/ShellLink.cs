using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Runtime.Versioning;
using System.Text;

namespace WinMeter;

/// <summary>Writes and reads Windows shortcut (.lnk) files through the shell's own ShellLink object.</summary>
[SupportedOSPlatform("windows")]
internal static class ShellLink
{
    private const int PathCapacity = 32768;
    private const int ReadOnly = 0; // STGM_READ

    /// <summary>Writes <paramref name="linkPath"/>, replacing it if it exists, to open <paramref name="target"/> with that file's own icon.</summary>
    public static void Save(string linkPath, string target, string description, string arguments = "")
    {
        var link = (IShellLinkW)new ShellLinkObject();
        try
        {
            link.SetPath(target);
            link.SetWorkingDirectory(Path.GetDirectoryName(target) ?? string.Empty);
            link.SetDescription(description);
            link.SetIconLocation(target, 0);
            if (arguments.Length > 0)
            {
                link.SetArguments(arguments);
            }

            ((IPersistFile)link).Save(linkPath, true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    /// <summary>
    /// Points <paramref name="linkPath"/> at <paramref name="target"/> and keeps the rest: arguments, shortcut key,
    /// window state, and an icon or working folder of the user's own. Those that named the old program's file or folder follow it.
    /// </summary>
    public static void Retarget(string linkPath, string target)
    {
        var link = (IShellLinkW)new ShellLinkObject();
        try
        {
            ((IPersistFile)link).Load(linkPath, ReadOnly);
            var old = PathOf(link);
            var folder = new StringBuilder(PathCapacity);
            link.GetWorkingDirectory(folder, folder.Capacity);
            var icon = new StringBuilder(PathCapacity);
            link.GetIconLocation(icon, icon.Capacity, out _);

            link.SetPath(target);
            if (folder.Length == 0 || (old != null && LinkRules.SamePath(folder.ToString(), Path.GetDirectoryName(old) ?? string.Empty)))
            {
                link.SetWorkingDirectory(Path.GetDirectoryName(target) ?? string.Empty);
            }

            if (icon.Length == 0 || (old != null && LinkRules.SamePath(icon.ToString(), old)))
            {
                link.SetIconLocation(target, 0);
            }

            ((IPersistFile)link).Save(linkPath, true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    /// <summary>The program <paramref name="linkPath"/> opens, or null when it names none.</summary>
    public static string? TargetOf(string linkPath)
    {
        return Read(linkPath).Target;
    }

    /// <summary>The program a shortcut opens (null when none), its arguments, and the file its icon comes from.</summary>
    public static (string? Target, string Arguments, string Icon) Read(string linkPath)
    {
        var link = (IShellLinkW)new ShellLinkObject();
        try
        {
            ((IPersistFile)link).Load(linkPath, ReadOnly);
            var arguments = new StringBuilder(PathCapacity);
            link.GetArguments(arguments, arguments.Capacity);
            var icon = new StringBuilder(PathCapacity);
            link.GetIconLocation(icon, icon.Capacity, out _);
            return (PathOf(link), arguments.ToString(), icon.ToString());
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }
    }

    private static string? PathOf(IShellLinkW link)
    {
        var target = new StringBuilder(PathCapacity);
        link.GetPath(target, target.Capacity, IntPtr.Zero, 0);
        return target.Length > 0 ? target.ToString() : null;
    }

    [ComImport]
    [Guid("00021401-0000-0000-C000-000000000046")] // CLSID_ShellLink
    private class ShellLinkObject
    {
    }

    // The methods are in vtable order, so every one is declared even where unused.
    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("000214F9-0000-0000-C000-000000000046")]
    private interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder file, int capacity, IntPtr findData, uint flags);

        void GetIDList(out IntPtr idList);

        void SetIDList(IntPtr idList);

        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder name, int capacity);

        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string name);

        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder directory, int capacity);

        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string directory);

        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder arguments, int capacity);

        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string arguments);

        void GetHotkey(out short hotkey);

        void SetHotkey(short hotkey);

        void GetShowCmd(out int showCommand);

        void SetShowCmd(int showCommand);

        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder iconPath, int capacity, out int iconIndex);

        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string iconPath, int iconIndex);

        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string relativePath, uint reserved);

        void Resolve(IntPtr window, uint flags);

        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string file);
    }
}
