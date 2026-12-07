using System;
using System.Collections.Generic;

namespace WinMeter.Metrics;

// One GPU engine counter's reading: Percent of one engine of one adapter, used by one process.
internal readonly record struct GpuEngineSample(int Pid, string Adapter, string Type, double Percent);

/// <summary>
/// The parts of the GPU engine counters that need no PDH: reading a counter path whose instance
/// is like pid_1234_luid_0x…_phys_0_eng_0_engtype_3D, deciding which counters a refresh of the
/// instance list adds and removes, and ranking processes by their load.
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

    // The pid an instance starts with, found in a full counter path or a bare instance name;
    // 0 when it names no process. The instance is found by its "pid_<digits>_" start, not by
    // parentheses, which a translated object or counter name may also contain.
    public static int Pid(string path)
    {
        const string marker = "pid_";
        var index = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        while (index >= 0)
        {
            var start = index + marker.Length;
            var end = start;
            while (end < path.Length && char.IsDigit(path[end]))
            {
                end++;
            }

            var opens = index == 0 || path[index - 1] == '(';
            if (opens && end > start && end < path.Length && path[end] == '_'
                && int.TryParse(path.AsSpan(start, end - start), out var pid))
            {
                return pid;
            }

            index = path.IndexOf(marker, index + 1, StringComparison.OrdinalIgnoreCase);
        }

        return 0;
    }

    // What a refresh of the instance list changes: the current paths that are no longer listed,
    // and the listed paths that are new and of a useful engine type, in listed order. Paths
    // listed both times keep their counter, so their next reading needs no fresh second sample.
    public static (HashSet<string> Gone, List<string> Added) Changes(IEnumerable<string> current, IEnumerable<string> listed)
    {
        var have = new HashSet<string>(current, StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var added = new List<string>();
        foreach (var path in listed)
        {
            if (seen.Add(path) && !have.Contains(path) && UsefulType(path) != null)
            {
                added.Add(path);
            }
        }

        have.ExceptWith(seen);
        return (have, added);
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
