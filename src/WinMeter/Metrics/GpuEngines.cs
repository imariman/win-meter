using System;
using System.Collections.Generic;

namespace WinMeter.Metrics;

// One GPU engine counter's reading: Percent of one engine of one adapter, used by one process.
internal readonly record struct GpuEngineSample(int Pid, string Adapter, string Type, double Percent);

/// <summary>
/// The parts of the GPU engine counters that need no PDH: reading an instance name such as
/// pid_1234_luid_0x…_phys_0_eng_0_engtype_3D, and ranking processes by their load.
/// <see cref="GpuUsage"/> owns the query.
/// </summary>
internal static class GpuEngines
{
    private static readonly string[] UsefulTypes = { "3D", "Compute", "Copy", "VideoDecode", "VideoEncode", "VideoProcessing" };

    // The engine type in its canonical spelling, or null for types the load ignores.
    public static string? UsefulType(string path)
    {
        const string marker = "engtype_";
        var index = path.LastIndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return null;
        }

        var start = index + marker.Length;
        var end = start;
        while (end < path.Length && char.IsLetterOrDigit(path[end]))
        {
            end++;
        }

        var type = path.AsSpan(start, end - start);
        foreach (var useful in UsefulTypes)
        {
            if (type.Equals(useful, StringComparison.OrdinalIgnoreCase))
            {
                return useful;
            }
        }

        return null;
    }

    // The pid an instance name starts with; 0 when it names no process.
    public static int Pid(string instance)
    {
        const string marker = "pid_";
        if (!instance.StartsWith(marker, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        var start = marker.Length;
        var end = start;
        while (end < instance.Length && char.IsDigit(instance[end]))
        {
            end++;
        }

        return int.TryParse(instance.AsSpan(start, end - start), out var pid) ? pid : 0;
    }

    // The adapter rule, per process: its engines summed per adapter and engine type, capped at
    // 100%, then the busiest of those. names maps a pid to its process name; a pid not in it is
    // skipped, because it exited or started after the process list was read. Same-named
    // processes in the result are told apart as "name (pid)", as in ProcessList.
    public static GpuProcessLoad[] RankProcesses(IReadOnlyList<GpuEngineSample> engines, IReadOnlyDictionary<int, string> names, int limit)
    {
        var byEngine = new Dictionary<(int Pid, string Adapter, string Type), double>();
        foreach (var engine in engines)
        {
            if (engine.Percent <= 0 || engine.Pid <= 0)
            {
                continue;
            }

            var key = (engine.Pid, engine.Adapter, engine.Type);
            byEngine[key] = byEngine.GetValueOrDefault(key) + engine.Percent;
        }

        var busiest = new Dictionary<int, (double Percent, string Type)>();
        foreach (var (key, sum) in byEngine)
        {
            var total = Math.Min(sum, 100);
            if (!busiest.TryGetValue(key.Pid, out var current) || total > current.Percent)
            {
                busiest[key.Pid] = (total, key.Type);
            }
        }

        var ranked = new List<GpuProcessLoad>(busiest.Count);
        foreach (var (pid, load) in busiest)
        {
            if (load.Percent >= 0.1 && names.TryGetValue(pid, out var name) && name.Length > 0)
            {
                ranked.Add(new GpuProcessLoad(pid, name, load.Percent, load.Type));
            }
        }

        ranked.Sort(static (left, right) => right.Percent != left.Percent ? right.Percent.CompareTo(left.Percent) : left.Pid.CompareTo(right.Pid));
        var count = Math.Min(limit, ranked.Count);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var duplicate = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < count; i++)
        {
            if (!seen.Add(ranked[i].Name))
            {
                duplicate.Add(ranked[i].Name);
            }
        }

        var result = new GpuProcessLoad[count];
        for (var i = 0; i < count; i++)
        {
            var item = ranked[i];
            result[i] = duplicate.Contains(item.Name) ? item with { Name = item.Name + " (" + item.Pid + ")" } : item;
        }

        return result;
    }
}
