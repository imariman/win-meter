using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace WinMeter;

/// <summary>
/// A process picked from a row on the CPU, RAM or GPU screen, for End task and Open file location.
/// The row carries the start time that was read in the same sample as its pid. End task checks it
/// on the handle it ends the process with, so a pid that Windows has since given to another
/// process is never ended. Needs no admin rights.
/// </summary>
internal sealed class ProcessTarget
{
    private const int SystemPid = 4;
    private const uint Terminate = 0x0001;
    private const uint QueryLimitedInformation = 0x1000;
    private const int AccessDenied = 5;
    private const int StillActive = 259;

    private ProcessTarget(int pid, string name, long created, string? imagePath, bool canEnd, bool mayEnd)
    {
        Pid = pid;
        Name = name;
        Created = created;
        ImagePath = imagePath;
        CanEnd = canEnd;
        MayEnd = mayEnd;
    }

    public int Pid { get; }

    public string Name { get; }

    // When the process started, as a FILETIME, from the sample the row came from.
    public long Created { get; }

    public string? ImagePath { get; }

    public string Title => Name + " (pid " + Pid + ")";

    // Offered at all: never Idle, System, WinMeter itself, or a process Windows marks as critical.
    public bool CanEnd { get; }

    // Windows lets this user end it. Checked when the menu opens; End task is greyed out otherwise.
    public bool MayEnd { get; }

    public bool CanOpenLocation => ImagePath != null;

    // False when the menu would have nothing to click.
    public bool HasActions => (CanEnd && MayEnd) || CanOpenLocation;

    // label is the row's name, which ends in " (pid)" when two rows share a name. created is the
    // start time sampled with the pid; End task is not offered when it is 0 (unknown).
    public static ProcessTarget Read(int pid, string label, long created)
    {
        var suffix = " (" + pid + ")";
        var name = label.EndsWith(suffix, StringComparison.Ordinal) ? label.Substring(0, label.Length - suffix.Length) : label;
        string? path = null;
        var critical = false;
        var mayEnd = false;
        if (pid > 0)
        {
            using (var query = OpenProcess(QueryLimitedInformation, false, pid))
            {
                if (!query.IsInvalid)
                {
                    if (created != 0 && CreatedAt(query) != created)
                    {
                        // The row's process has exited and Windows gave its pid to another one.
                        return new ProcessTarget(pid, name, created, null, false, false);
                    }

                    path = ImagePathOf(query);
                    critical = IsCritical(query);
                }
            }

            using var terminate = OpenProcess(Terminate, false, pid);
            mayEnd = !terminate.IsInvalid;
        }

        var canEnd = pid > 0 && pid != SystemPid && pid != Environment.ProcessId && created != 0 && !critical;
        return new ProcessTarget(pid, name, created, path, canEnd, mayEnd);
    }

    /// <summary>Ends the process. Returns null when it was ended, otherwise a message for the user.</summary>
    public string? End()
    {
        if (!CanEnd)
        {
            return "WinMeter does not end " + Title + ".";
        }

        var exited = Title + " has already exited.";

        // One handle for the identity check and the kill, so both reach the same process.
        using var handle = OpenProcess(Terminate | QueryLimitedInformation, false, Pid);
        if (handle.IsInvalid)
        {
            return Marshal.GetLastWin32Error() == AccessDenied ? Denied() : exited;
        }

        if (CreatedAt(handle) != Created || !IsRunning(handle))
        {
            return exited;
        }

        if (TerminateProcess(handle, 1))
        {
            return null;
        }

        var error = Marshal.GetLastWin32Error();
        if (!IsRunning(handle))
        {
            return exited;
        }

        return error == AccessDenied
            ? Denied()
            : "WinMeter could not end " + Title + "." + Environment.NewLine + Environment.NewLine + new Win32Exception(error).Message;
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

    private string Denied()
    {
        return "Windows did not let WinMeter end " + Title + "."
            + Environment.NewLine + Environment.NewLine
            + "It may run as administrator or be protected by Windows.";
    }

    // No file system access: this runs on the UI thread, and the image may sit on a share that is gone.
    private static string? ImagePathOf(SafeProcessHandle handle)
    {
        var buffer = new char[32768];
        var size = buffer.Length;
        if (!QueryFullProcessImageName(handle, 0, buffer, ref size) || size <= 0)
        {
            return null;
        }

        var path = new string(buffer, 0, size);
        return Path.IsPathFullyQualified(path) ? path : null;
    }

    private static long? CreatedAt(SafeProcessHandle handle)
    {
        return GetProcessTimes(handle, out var created, out _, out _, out _) ? created : null;
    }

    private static bool IsRunning(SafeProcessHandle handle)
    {
        return GetExitCodeProcess(handle, out var code) && code == StillActive;
    }

    private static bool IsCritical(SafeProcessHandle handle)
    {
        return IsProcessCritical(handle, out var critical) && critical;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern SafeProcessHandle OpenProcess(uint access, bool inheritHandle, int processId);

    [DllImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, [Out] char[] name, ref int size);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetExitCodeProcess(SafeProcessHandle process, out int exitCode);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsProcessCritical(SafeProcessHandle process, [MarshalAs(UnmanagedType.Bool)] out bool critical);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);
}
