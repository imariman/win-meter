using System;
using System.Collections.Generic;

namespace WinMeter.Metrics;

/// <summary>
/// Adds up the processes of one program. <see cref="ProcessList"/> tells same-named
/// processes in its top five apart as "name (pid)", so a program with many processes,
/// such as a browser, would otherwise lose to a single smaller one.
/// </summary>
internal static class ProcessGroups
{
    // "chrome (4120)" -> "chrome". Other names are returned as they are.
    public static string Program(string name)
    {
        if (name.Length < 5 || name[^1] != ')')
        {
            return name;
        }

        var open = name.LastIndexOf(" (", StringComparison.Ordinal);
        if (open <= 0 || open + 2 >= name.Length - 1)
        {
            return name;
        }

        for (var i = open + 2; i < name.Length - 1; i++)
        {
            if (name[i] < '0' || name[i] > '9')
            {
                return name;
            }
        }

        return name.Substring(0, open);
    }

    // The program with the most CPU (byCpu) or memory among the ranked processes, with the
    // CPU and memory of its processes added up. Empty when there are none.
    public static ProcessLoad[] Busiest(ProcessLoad[] ranked, bool byCpu)
    {
        if (ranked.Length == 0)
        {
            return Array.Empty<ProcessLoad>();
        }

        var totals = new Dictionary<string, (double Cpu, long Memory)>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>(ranked.Length);
        foreach (var process in ranked)
        {
            var program = Program(process.Name);
            if (!totals.TryGetValue(program, out var total))
            {
                order.Add(program);
            }

            totals[program] = (total.Cpu + process.CpuPercent, total.Memory + process.MemoryBytes);
        }

        // Ties go to the program ranked first.
        var best = order[0];
        foreach (var program in order)
        {
            var candidate = totals[program];
            var leader = totals[best];
            if (byCpu ? candidate.Cpu > leader.Cpu : candidate.Memory > leader.Memory)
            {
                best = program;
            }
        }

        // A program can be several processes, so it carries no single pid.
        var sum = totals[best];
        return new[] { new ProcessLoad(0, best, sum.Cpu, sum.Memory) };
    }

    // The program of the busiest GPU process, with that process's load. Unlike CPU and memory,
    // a program's GPU load is its busiest process, not the sum: processes on different engine
    // types or adapters do not add up on the chart either. It also means the five-process
    // limit cannot change the leader. The result names the program, not a pid. Ties go to
    // the process ranked first. Empty when there are none.
    public static GpuProcessLoad[] Busiest(GpuProcessLoad[] ranked)
    {
        if (ranked.Length == 0)
        {
            return Array.Empty<GpuProcessLoad>();
        }

        var best = ranked[0];
        foreach (var process in ranked)
        {
            if (process.Percent > best.Percent)
            {
                best = process;
            }
        }

        return new[] { best with { Pid = 0, Name = Program(best.Name) } };
    }
}
