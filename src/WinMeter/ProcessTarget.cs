using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WinMeter;

/// <summary>
/// A process picked from a row on the CPU or RAM screen, for End task and Open file location.
/// Its start time is read when the menu opens, so a pid that Windows has since given to
/// another process is never ended. Needs no admin rights.
/// </summary>
internal sealed class ProcessTarget
{
    private const int SystemPid = 4;
    private const uint QueryLimitedInformation = 0x1000;
    private const int AccessDenied = 5;

    private readonly long? _created;

    private ProcessTarget(int pid, string name, string? imagePath, long? created)
    {
        Pid = pid;
        Name = name;
        ImagePath = imagePath;
        _created = created;
    }

    public int Pid { get; }

    public string Name { get; }

    public string? ImagePath { get; }

    public string Title => Name + " (pid " + Pid + ")";

    // Never Idle, System, or WinMeter itself.
    public bool CanEnd => Pid != 0 && Pid != SystemPid && Pid != Environment.ProcessId;

    public bool CanOpenLocation => ImagePath != null;

    // label is the row's name, which ends in " (pid)" when two rows share a name.
    public static ProcessTarget Read(int pid, string label)
    {
        var suffix = " (" + pid + ")";
        var name = label.EndsWith(suffix, StringComparison.Ordinal) ? label.Substring(0, label.Length - suffix.Length) : label;
        string? path = null;
        long? created = null;
        if (pid > 0)
        {
            using var handle = OpenProcess(QueryLimitedInformation, false, pid);
            if (!handle.IsInvalid)
            {
                path = ImagePathOf(handle);
                created = CreatedAt(handle);
            }
        }

        return new ProcessTarget(pid, name, path, created);
    }

    /// <summary>Ends the process. Returns null when it was ended, otherwise a message for the user.</summary>
    public string? End()
    {
        if (!CanEnd)
        {
            return "WinMeter does not end " + Title + ".";
        }

        var exited = Title + " has already exited.";
        try
        {
            using var process = Process.GetProcessById(Pid);
            if (!IsSame(process))
            {
                return exited;
            }

            process.Kill();
            return null;
        }
        catch (ArgumentException)
        {
            return exited;
        }
        catch (InvalidOperationException)
        {
            return exited;
        }
        catch (Win32Exception error) when (error.NativeErrorCode == AccessDenied)
        {
            return "Windows denied access, so WinMeter could not end " + Title + "."
                + Environment.NewLine + Environment.NewLine
                + "It runs as administrator or is protected by Windows. WinMeter runs without administrator rights.";
        }
        catch (Win32Exception error)
        {
            return "WinMeter could not end " + Title + "." + Environment.NewLine + Environment.NewLine + error.Message;
        }
    }

    public void OpenLocation()
    {
        if (ImagePath == null)
        {
            return;
        }

        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer, "/select,\"" + ImagePath + "\"") { UseShellExecute = false })?.Dispose();
    }

    private bool IsSame(Process process)
    {
        if (_created == null)
        {
            // The process could not be opened when the menu opened, so only its name can be checked.
            return string.Equals(process.ProcessName, Name, StringComparison.OrdinalIgnoreCase);
        }

        using var handle = OpenProcess(QueryLimitedInformation, false, Pid);
        return !handle.IsInvalid && CreatedAt(handle) == _created;
    }

    private static string? ImagePathOf(SafeProcessHandle handle)
    {
        var buffer = new char[32768];
        var size = buffer.Length;
        if (!QueryFullProcessImageName(handle, 0, buffer, ref size) || size <= 0)
        {
            return null;
        }

        var path = new string(buffer, 0, size);
        return File.Exists(path) ? path : null;
    }

    private static long? CreatedAt(SafeProcessHandle handle)
    {
        return GetProcessTimes(handle, out var created, out _, out _, out _) ? created : null;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, [Out] char[] name, ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);
}
