using System;
using System.Collections.Generic;

namespace WinMeter.Metrics;

/// <summary>
/// One-minute averages of the per-second samples for the last 24 hours of clock time.
/// Each minute also names the program that used the most CPU, the one that used the most
/// GPU and the one that held the most memory on average. Minutes with no samples, such as
/// while the PC sleeps, are kept as gaps: their chart values are NaN and HasDelta is false.
/// Not thread-safe: the sampler calls it under its own lock.
/// </summary>
internal sealed class MinuteHistory
{
    public const int Limit = 24 * 60;

    private readonly List<Snapshot> _closed = new();
    private readonly Dictionary<string, double> _cpuByProgram = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _memoryByProgram = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _gpuByProgram = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, double> _gpuSecond = new(StringComparer.OrdinalIgnoreCase);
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
    private Mean _gpu;
    private Mean _battery;
    private Mean _temp;

    // sample.Time is UTC, so minutes stay in order across daylight saving changes.
    public void Add(Snapshot sample)
    {
        var minute = Minute(sample.Time);
        if (_count > 0 && minute != _minute)
        {
            Close();
            var missing = (minute - _minute).Ticks / TimeSpan.TicksPerMinute - 1;
            for (var back = Math.Min(missing, Limit); back >= 1; back--)
            {
                Append(Gap(minute.AddMinutes(-back)));
            }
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

        // Samples where a reading is unavailable carry a placeholder zero. Leave them out,
        // or a sensor that drops out for a few seconds would pull the minute down.
        if (sample.GpuReady)
        {
            _gpu.Add(sample.GpuPercent);
        }

        if (sample.BatteryPresent)
        {
            _battery.Add(sample.BatteryPercent);
        }

        if (sample.TempReady)
        {
            _temp.Add(sample.TempCelsius);
        }

        // Only the top five of each second are known. A process outside them counts as zero
        // for that second, which matters little for the program that leads the minute.
        foreach (var process in sample.TopCpu)
        {
            var program = ProcessGroups.Program(process.Name);
            _cpuByProgram[program] = _cpuByProgram.GetValueOrDefault(program) + process.CpuPercent;
        }

        foreach (var process in sample.TopMemory)
        {
            var program = ProcessGroups.Program(process.Name);
            _memoryByProgram[program] = _memoryByProgram.GetValueOrDefault(program) + process.MemoryBytes;
        }

        // Only samples that count toward GpuPercent, so the leader's average has the same
        // divisor. Each second a program counts as its busiest process, as in ProcessGroups.
        if (sample.GpuReady)
        {
            _gpuSecond.Clear();
            foreach (var process in sample.TopGpu)
            {
                var program = ProcessGroups.Program(process.Name);
                _gpuSecond[program] = Math.Max(_gpuSecond.GetValueOrDefault(program), process.Percent);
            }

            foreach (var (program, percent) in _gpuSecond)
            {
                _gpuByProgram[program] = _gpuByProgram.GetValueOrDefault(program) + percent;
            }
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

    private static DateTime Minute(DateTime time)
    {
        return new DateTime(time.Ticks - time.Ticks % TimeSpan.TicksPerMinute, time.Kind);
    }

    private void Close()
    {
        Append(Current());
        _count = 0;
        _cpu = _ram = _diskRead = _diskWrite = _down = _up = 0;
        _gpu = default;
        _battery = default;
        _temp = default;
        _cpuByProgram.Clear();
        _memoryByProgram.Clear();
        _gpuByProgram.Clear();
    }

    // Gaps fill every missing minute, so keeping the newest Limit entries keeps the last
    // 24 hours of clock time.
    private void Append(Snapshot minute)
    {
        _closed.Add(minute);
        _closedCount++;
        if (_closed.Count > Limit)
        {
            _closed.RemoveAt(0);
        }
    }

    private Snapshot Gap(DateTime time)
    {
        return Trim(_last!) with
        {
            HasDelta = false,
            CpuPercent = double.NaN,
            RamPercent = double.NaN,
            DiskReadBps = double.NaN,
            DiskWriteBps = double.NaN,
            NetDownBps = double.NaN,
            NetUpBps = double.NaN,
            GpuReady = false,
            GpuPercent = double.NaN,
            BatteryPresent = false,
            BatteryPercent = double.NaN,
            TempReady = false,
            TempCelsius = double.NaN,
            TopCpu = Array.Empty<ProcessLoad>(),
            TopMemory = Array.Empty<ProcessLoad>(),
            TopGpu = Array.Empty<GpuProcessLoad>(),
            Time = time
        };
    }

    private Snapshot Current()
    {
        double count = _count;
        var cpu = Leader(_cpuByProgram, out var cpuTotal);
        var memory = Leader(_memoryByProgram, out var memoryTotal);
        var gpu = Leader(_gpuByProgram, out var gpuTotal);
        return Trim(_last!) with
        {
            CpuPercent = _cpu / count,
            RamPercent = _ram / count,
            DiskReadBps = _diskRead / count,
            DiskWriteBps = _diskWrite / count,
            NetDownBps = _down / count,
            NetUpBps = _up / count,
            GpuReady = _gpu.Count > 0,
            GpuPercent = _gpu.Value,
            // Averaged over the same samples as GpuPercent: Add counts a leader only when the
            // GPU was ready. A minute mixes engine types, so it names none.
            TopGpu = gpu == null ? Array.Empty<GpuProcessLoad>() : new[] { new GpuProcessLoad(0, gpu, gpuTotal / _gpu.Count, "") },
            BatteryPresent = _battery.Count > 0,
            BatteryPercent = _battery.Value,
            TempReady = _temp.Count > 0,
            TempCelsius = _temp.Value,
            // The minute adds up processes by name, so its leader carries no single pid.
            TopCpu = cpu == null ? Array.Empty<ProcessLoad>() : new[] { new ProcessLoad(0, cpu, cpuTotal / count, 0) },
            TopMemory = memory == null ? Array.Empty<ProcessLoad>() : new[] { new ProcessLoad(0, memory, 0, (long)(memoryTotal / count)) },
            Time = _minute
        };
    }

    // Minute entries keep no per-core, sensor, adapter or volume detail.
    private static Snapshot Trim(Snapshot sample)
    {
        return sample with
        {
            CorePercents = Array.Empty<double>(),
            Zones = Array.Empty<ThermalZone>(),
            Adapters = Array.Empty<GpuAdapter>(),
            Volumes = Array.Empty<DiskVolume>()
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

    // Average of the samples where a reading was available; NaN when there were none.
    private struct Mean
    {
        private double _sum;

        public int Count { get; private set; }

        public double Value => Count > 0 ? _sum / Count : double.NaN;

        public void Add(double value)
        {
            _sum += value;
            Count++;
        }
    }
}
