using WinMeter.Metrics;

namespace WinMeter.Tests;

internal static class Samples
{
    // A sample with the given CPU load and top processes. Memory ranking uses the same processes.
    public static Snapshot At(DateTime utc, double cpu, params (string Name, double Cpu, long Memory)[] processes)
    {
        var byCpu = processes.Select((p, i) => new ProcessLoad(100 + i, p.Name, p.Cpu, p.Memory)).OrderByDescending(p => p.CpuPercent).ToArray();
        var byMemory = processes.Select((p, i) => new ProcessLoad(100 + i, p.Name, 0, p.Memory)).OrderByDescending(p => p.MemoryBytes).ToArray();
        return new Snapshot(
            CpuPercent: cpu,
            RamPercent: 50,
            RamUsedBytes: 8,
            RamTotalBytes: 16,
            LogicalProcessors: 8,
            DiskUsedPercent: 40,
            DiskName: "C:",
            DiskFreeBytes: 100,
            DiskReadBps: 100,
            DiskWriteBps: 300,
            NetDownBps: 1000,
            NetUpBps: 10,
            NetName: "Ethernet",
            NetStatus: NetStatus.Connected,
            HasDelta: true,
            CorePercents: new double[8],
            CommitUsedBytes: 1,
            CommitLimitBytes: 2,
            DiskTotalBytes: 200,
            GpuReady: true,
            GpuPercent: 20,
            CpuMhz: 3000,
            BatteryPresent: true,
            BatteryPercent: 80,
            BatteryCharging: false,
            BatteryOnAc: true,
            BatterySeconds: -1,
            TempReady: true,
            TempCelsius: 60,
            TempName: "CPU",
            Zones: new[] { new ThermalZone("CPU", 60) },
            Adapters: Array.Empty<GpuAdapter>(),
            Volumes: Array.Empty<DiskVolume>(),
            WifiSignal: -1,
            WifiSsid: "",
            TopCpu: byCpu,
            TopMemory: byMemory,
            TopGpu: Array.Empty<GpuProcessLoad>(),
            Time: utc);
    }

    // The same sample with the given top GPU processes, busiest first.
    public static Snapshot WithGpu(this Snapshot sample, params (string Name, double Percent)[] processes)
    {
        var ranked = processes.Select(p => new GpuProcessLoad(1, p.Name, p.Percent, "3D")).OrderByDescending(p => p.Percent).ToArray();
        return sample with { TopGpu = ranked };
    }

    public static DateTime Utc(int hour, int minute, int second = 0)
    {
        return new DateTime(2026, 12, 7, hour, minute, second, DateTimeKind.Utc);
    }
}
