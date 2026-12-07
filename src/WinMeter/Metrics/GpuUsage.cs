using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace WinMeter.Metrics;

/// <summary>
/// GPU 3D/compute/copy/video load from English PDH names, translated for the installed Windows language.
/// Windows keeps one counter instance per process and engine, so the same read also names the
/// processes that use the GPU. No admin rights.
/// </summary>
internal sealed class GpuUsage : IDisposable
{
    // Collects in a row that may fail before the query is closed and opened again.
    private const int FailureLimit = 3;
    private IntPtr _query;
    private readonly List<Engine> _engines = new();
    private readonly List<GpuEngineSample> _samples = new();
    private DateTime _builtAt = DateTime.MinValue;
    private bool _primed;
    private int _failures;

    public bool HasEngines => _engines.Count > 0;

    public void Collect()
    {
        // Also when there is no query: a machine without usable counters retries every 10 s.
        if (DateTime.UtcNow - _builtAt > TimeSpan.FromSeconds(10))
        {
            Refresh();
        }

        if (_query == IntPtr.Zero)
        {
            return;
        }

        var status = PdhCollectQueryData(_query);
        var primed = _primed;
        _primed = true;
        _samples.Clear();
        var read = 0;
        foreach (var engine in _engines)
        {
            if (!PdhNames.TryValue(engine.Counter, out var value))
            {
                continue;
            }

            read++;
            if (value > 0)
            {
                _samples.Add(new GpuEngineSample(engine.Pid, engine.Adapter, engine.Type, value));
            }
        }

        // A process that exits leaves only its own counters without data until the next
        // refresh, and the collect still succeeds. A failed collect, or one where no counter
        // reads at all, means the query went bad, as after a driver reset. Close it, and the
        // next refresh, at most 10 seconds later, opens a new one.
        var failed = status != 0 || (primed && read == 0);
        _failures = failed ? _failures + 1 : 0;
        if (_failures >= FailureLimit)
        {
            Close();
        }
    }

    public double Read()
    {
        var adapters = ReadAdapters();
        var busiest = 0d;
        for (var i = 0; i < adapters.Length; i++)
        {
            if (adapters[i].Percent > busiest)
            {
                busiest = adapters[i].Percent;
            }
        }

        return busiest;
    }

    // Per adapter: each engine type sums its engines across processes, and the adapter's
    // load is its busiest engine type.
    public GpuEngineLoad[] ReadAdapters()
    {
        if (!_primed || _engines.Count == 0)
        {
            return Array.Empty<GpuEngineLoad>();
        }

        var byEngine = new Dictionary<(string Adapter, string Type), double>();
        foreach (var sample in _samples)
        {
            var key = (sample.Adapter, sample.Type);
            byEngine[key] = byEngine.GetValueOrDefault(key) + sample.Percent;
        }

        var seen = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in byEngine)
        {
            var adapter = pair.Key.Adapter;
            var total = Math.Min(pair.Value, 100);
            seen[adapter] = seen.TryGetValue(adapter, out var current) ? Math.Max(current, total) : total;
        }

        var result = new GpuEngineLoad[seen.Count];
        var index = 0;
        foreach (var pair in seen)
        {
            result[index++] = new GpuEngineLoad(pair.Key, Math.Clamp(pair.Value, 0, 100));
        }

        return result;
    }

    // The busiest processes from the last Collect, by the same rule as ReadAdapters.
    public GpuProcessLoad[] ReadProcesses(IReadOnlyDictionary<int, string> names, int limit)
    {
        if (!_primed || _engines.Count == 0)
        {
            return Array.Empty<GpuProcessLoad>();
        }

        return GpuEngines.RankProcesses(_samples, names, limit);
    }

    public void Dispose()
    {
        Close();
    }

    // Processes come and go, so the instances are listed again every 10 seconds. Counters that
    // still exist are kept: a rate needs two samples, and a fresh query would read 0 for a second.
    private void Refresh()
    {
        _builtAt = DateTime.UtcNow;
        if (_query == IntPtr.Zero)
        {
            if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0)
            {
                _query = IntPtr.Zero;
                return;
            }

            _primed = false;
        }

        var current = new List<string>(_engines.Count);
        foreach (var engine in _engines)
        {
            current.Add(engine.Path);
        }

        var (gone, added) = GpuEngines.Changes(current, PdhNames.Expand(CounterPath()));
        for (var i = _engines.Count - 1; i >= 0; i--)
        {
            if (gone.Contains(_engines[i].Path))
            {
                PdhRemoveCounter(_engines[i].Counter);
                _engines.RemoveAt(i);
            }
        }

        foreach (var path in added)
        {
            if (PdhAddCounter(_query, path, IntPtr.Zero, out var counter) != 0)
            {
                continue;
            }

            var luid = PdhNames.Luid(path);
            _engines.Add(new Engine(path, counter, GpuEngines.Pid(path), luid.Length > 0 ? luid : AdapterKey(path), GpuEngines.UsefulType(path)!));
        }

        if (_engines.Count == 0)
        {
            Close();
        }
    }

    private void Close()
    {
        if (_query != IntPtr.Zero)
        {
            PdhCloseQuery(_query);
            _query = IntPtr.Zero;
        }

        _engines.Clear();
        _samples.Clear();
        _primed = false;
        _failures = 0;
    }

    private static string CounterPath()
    {
        var engine = PdhNames.Translate("GPU Engine");
        var counter = PdhNames.Translate("Utilization Percentage");
        return "\\" + engine + "(*)\\" + counter;
    }

    private static string AdapterKey(string path)
    {
        const string marker = "_phys_";
        var index = path.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (index < 0)
        {
            return "0";
        }

        var start = index + marker.Length;
        var end = start;
        while (end < path.Length && char.IsDigit(path[end]))
        {
            end++;
        }

        return path.Substring(start, end - start);
    }

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhOpenQuery(string? dataSource, IntPtr userData, out IntPtr query);

    [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
    private static extern uint PdhAddCounter(IntPtr query, string fullCounterPath, IntPtr userData, out IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhRemoveCounter(IntPtr counter);

    [DllImport("pdh.dll")]
    private static extern uint PdhCollectQueryData(IntPtr query);

    [DllImport("pdh.dll")]
    private static extern uint PdhCloseQuery(IntPtr query);

    private readonly record struct Engine(string Path, IntPtr Counter, int Pid, string Adapter, string Type);
}
