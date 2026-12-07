using System;
using System.Collections.Generic;

namespace WinMeter.Metrics;

/// <summary>
/// One-minute averages of the per-second samples for the last day. Each minute also
/// names the process that used the most CPU and the most memory on average.
/// Not thread-safe: the sampler calls it under its own lock.
/// </summary>
internal sealed class MinuteHistory
{
    public const int Limit = 24 * 60;

    private readonly List<Snapshot> _closed = new();
    private readonly Dictionary<string, double> _cpuByProcess = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _memoryByProcess = new(StringComparer.OrdinalIgnoreCase);
    private long _closedCount;
    private DateTime _minute;
    private Snapshot? _last;
    private int _count;
    private double _cpu;
    private double _ram;
    private double _diskRead;
    private double _diskWrite;
    private double _down;
    private double _up;
    private double _gpu;
    private double _battery;
    private double _temp;

    public void Add(Snapshot sample)
    {
        var minute = new DateTime(sample.Time.Year, sample.Time.Month, sample.Time.Day, sample.Time.Hour, sample.Time.Minute, 0, sample.Time.Kind);
        if (_count > 0 && minute != _minute)
        {
            Close();
        }

        _minute = minute;
        _last = sample;
        _count++;
        _cpu += sample.CpuPercent;
        _ram += sample.RamPercent;
        _diskRead += sample.DiskReadBps;
        _diskWrite += sample.DiskWriteBps;
        _down += sample.NetDownBps;
        _up += sample.NetUpBps;
        _gpu += sample.GpuPercent;
        _battery += sample.BatteryPercent;
        _temp += sample.TempCelsius;

        // Only the top five of each second are known. A process outside them counts as zero
        // for that second, which matters little for the one that leads the minute.
        foreach (var process in sample.TopCpu)
        {
            _cpuByProcess[process.Name] = _cpuByProcess.GetValueOrDefault(process.Name) + process.CpuPercent;
        }

        foreach (var process in sample.TopMemory)
        {
            _memoryByProcess[process.Name] = _memoryByProcess.GetValueOrDefault(process.Name) + process.MemoryBytes;
        }
    }

    // firstSequence is the running minute number of the first entry. The last entry is
    // the minute in progress, so the chart moves before the minute is over.
    public Snapshot[] Copy(out long firstSequence)
    {
        firstSequence = _closedCount - _closed.Count;
        if (_count == 0)
        {
            return _closed.ToArray();
        }

        var result = new Snapshot[_closed.Count + 1];
        _closed.CopyTo(result);
        result[^1] = Current();
        return result;
    }

    private void Close()
    {
        _closed.Add(Current());
        _closedCount++;
        if (_closed.Count > Limit)
        {
            _closed.RemoveAt(0);
        }

        _count = 0;
        _cpu = _ram = _diskRead = _diskWrite = _down = _up = _gpu = _battery = _temp = 0;
        _cpuByProcess.Clear();
        _memoryByProcess.Clear();
    }

    private Snapshot Current()
    {
        var last = _last!;
        double count = _count;
        var cpu = Leader(_cpuByProcess, out var cpuTotal);
        var memory = Leader(_memoryByProcess, out var memoryTotal);
        return last with
        {
            CpuPercent = _cpu / count,
            RamPercent = _ram / count,
            DiskReadBps = _diskRead / count,
            DiskWriteBps = _diskWrite / count,
            NetDownBps = _down / count,
            NetUpBps = _up / count,
            GpuPercent = _gpu / count,
            BatteryPercent = _battery / count,
            TempCelsius = _temp / count,
            CorePercents = Array.Empty<double>(),
            Zones = Array.Empty<ThermalZone>(),
            Adapters = Array.Empty<GpuAdapter>(),
            Volumes = Array.Empty<DiskVolume>(),
            TopCpu = cpu == null ? Array.Empty<ProcessLoad>() : new[] { new ProcessLoad(cpu, cpuTotal / count, 0) },
            TopMemory = memory == null ? Array.Empty<ProcessLoad>() : new[] { new ProcessLoad(memory, 0, (long)(memoryTotal / count)) },
            Time = _minute
        };
    }

    private static string? Leader(Dictionary<string, double> totals, out double total)
    {
        string? leader = null;
        total = 0;
        foreach (var (name, value) in totals)
        {
            if (value > total)
            {
                leader = name;
                total = value;
            }
        }

        return leader;
    }
}
