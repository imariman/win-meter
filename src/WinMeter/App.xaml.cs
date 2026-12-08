using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using WinMeter.Metrics;
using WinMeter.Tray;
using WinMeter.Ui;

namespace WinMeter;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private bool _ownsMutex;
    private SystemSampler? _sampler;
    private TrayController? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (IsOnce(e.Args))
        {
            Shutdown(SampleOnce());
            return;
        }

        SaveTheme(e.Args);
        try
        {
            _instanceMutex = new Mutex(true, @"Local\WinMeter.SingleInstance", out var created);
            _ownsMutex = created;
            if (!created)
            {
                Shutdown();
                return;
            }
        }
        catch (AbandonedMutexException)
        {
            _ownsMutex = true;
        }

        _sampler = new SystemSampler();
        _tray = new TrayController(_sampler);
        _tray.Start();

        // The published WinMeter.exe adds itself to the Start menu on its first start, and keeps its
        // shortcuts and "Start with Windows" pointing at wherever the file is now. Off the UI thread,
        // so a slow or offline desktop folder never holds up the strip.
        if (AppLinks.TryGetPublishedExe(out var exe))
        {
            Task.Run(() =>
            {
                AppLinks.Refresh(exe);
                AutoStart.Follow(exe);
            });
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _tray?.Dispose();
        _sampler?.Dispose();
        if (_ownsMutex)
        {
            try
            {
                _instanceMutex?.ReleaseMutex();
            }
            catch (ApplicationException)
            {
            }
        }

        _instanceMutex?.Dispose();
        base.OnExit(e);
    }

    private static bool IsOnce(string[] args)
    {
        foreach (var arg in args)
        {
            if (string.Equals(arg, "--once", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    // --theme light|dark|system is the theme choice of the home screen, saved
    // with the other strip choices. It is saved before the single-instance
    // check, so running it while WinMeter is open changes the strip of the copy
    // already running, and its dashboard the next time that opens.
    private static void SaveTheme(string[] args)
    {
        var choice = ThemeChoices.FromArguments(args, out var invalid);
        if (invalid != null)
        {
            Report("winmeter: unknown theme '" + invalid + "'. Use light, dark or system.");
        }
        else if (choice is { } value && !StripTheme.Save(value))
        {
            Report("winmeter: could not save the theme.");
        }
    }

    private static int SampleOnce()
    {
        using var sampler = new SystemSampler();
        sampler.Start();
        var started = DateTime.UtcNow;
        var deadline = started.AddSeconds(4);
        Snapshot? sample = null;
        while (DateTime.UtcNow < deadline)
        {
            sample = sampler.Latest;
            if (DateTime.UtcNow - started > TimeSpan.FromSeconds(2.2)
                && sample is { HasDelta: true, RamTotalBytes: > 0 })
            {
                break;
            }

            Thread.Sleep(150);
        }

        if (sample == null || sample.RamTotalBytes <= 0)
        {
            WriteLine("winmeter: no reading");
            return 1;
        }

        WriteLine(
            "cpu=" + sample.CpuPercent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
            + " ram=" + sample.RamPercent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
            + " disk=" + sample.DiskUsedPercent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
            + " read=" + sample.DiskReadBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            + " write=" + sample.DiskWriteBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            + " down=" + sample.NetDownBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            + " up=" + sample.NetUpBps.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            + " iface=" + sample.NetName
            + " net=" + sample.NetStatus
            + " volume=" + sample.DiskName
            + " cores=" + sample.CorePercents.Length
            + " gpu=" + sample.GpuPercent.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
            + " gpuReady=" + sample.GpuReady
            + " mhz=" + sample.CpuMhz.ToString("0", System.Globalization.CultureInfo.InvariantCulture)
            + " bat=" + (sample.BatteryPresent ? sample.BatteryPercent.ToString("0", System.Globalization.CultureInfo.InvariantCulture) : "none")
            + " temp=" + (sample.TempReady ? sample.TempCelsius.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "none")
            + " zones=" + sample.Zones.Length
            + " gpus=" + sample.Adapters.Length
            + " wifi=" + sample.WifiSignal
            + " volumes=" + sample.Volumes.Length
            + " top=" + (sample.TopCpu.Length == 0 ? "-" : sample.TopCpu[0].Name)
            + " topGpu=" + (sample.TopGpu.Length == 0 ? "-" : sample.TopGpu[0].Name));
        return 0;
    }

    private static void WriteLine(string text)
    {
        if (!TryWriteOut(text))
        {
            File.WriteAllText(Path.Combine(Path.GetTempPath(), "winmeter-once.txt"), text + Environment.NewLine);
        }
    }

    // Writes to the console when there is one, and to the debug output when not.
    private static void Report(string text)
    {
        if (!TryWriteOut(text))
        {
            System.Diagnostics.Debug.WriteLine(text);
        }
    }

    private static bool TryWriteOut(string text)
    {
        var handle = GetStdHandle(-11);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1))
        {
            return false;
        }

        using var stream = new FileStream(new Microsoft.Win32.SafeHandles.SafeFileHandle(handle, ownsHandle: false), FileAccess.Write);
        using var writer = new StreamWriter(stream) { AutoFlush = true };
        writer.WriteLine(text);
        return true;
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetStdHandle(int handle);
}
