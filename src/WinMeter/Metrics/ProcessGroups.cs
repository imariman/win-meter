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

        var sum = totals[best];
        return new[] { new ProcessLoad(best, sum.Cpu, sum.Memory) };
    }

    // The program with the most GPU load among the ranked processes, its processes added up
    // and capped at 100%. A program can span processes and engine types, so the result names
    // neither a pid nor an engine. Empty when there are none.
    public static GpuProcessLoad[] Busiest(GpuProcessLoad[] ranked)
    {
        if (ranked.Length == 0)
        {
            return Array.Empty<GpuProcessLoad>();
        }

        var totals = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        var order = new List<string>(ranked.Length);
        foreach (var process in ranked)
        {
            var program = Program(process.Name);
            if (!totals.TryGetValue(program, out var total))
            {
                order.Add(program);
            }

            totals[program] = total + process.Percent;
        }

        // Ties go to the program ranked first.
        var best = order[0];
        foreach (var program in order)
        {
            if (totals[program] > totals[best])
            {
                best = program;
            }
        }

        return new[] { new GpuProcessLoad(0, best, Math.Min(totals[best], 100), "") };
    }
}
