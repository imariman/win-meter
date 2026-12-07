using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using WinMeter.Metrics;

namespace WinMeter;

/// <summary>
/// Writes the recorded history as one CSV file: the one-minute averages of the last day,
/// then the per-second samples of the last hour. The resolution column tells them apart.
/// Numbers use the invariant culture; a cell is empty where there is no reading, which
/// includes the NaN values of a gap minute. No WPF here, so the tests can compile it.
/// </summary>
internal static class HistoryExport
{
    public const string Header =
        "time,resolution,cpu_percent,ram_percent,gpu_percent,disk_read_bps,disk_write_bps,"
        + "download_bps,upload_bps,battery_percent,temperature_c,"
        + "top_cpu_process,top_cpu_percent,top_memory_process,top_memory_bytes";

    private const string LineEnd = "\r\n";

    public static string DefaultFileName(DateTime now)
    {
        return "winmeter-" + now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture) + ".csv";
    }

    // Returns the number of rows written, not counting the header.
    public static int Save(string path, IReadOnlyList<Snapshot> seconds, IReadOnlyList<Snapshot> minutes)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        return Write(writer, seconds, minutes);
    }

    public static int Write(TextWriter writer, IReadOnlyList<Snapshot> seconds, IReadOnlyList<Snapshot> minutes)
    {
        writer.Write(Header);
        writer.Write(LineEnd);
        var line = new StringBuilder(192);
        foreach (var sample in minutes)
        {
            WriteRow(writer, line, sample, "minute");
        }

        foreach (var sample in seconds)
        {
            WriteRow(writer, line, sample, "second");
        }

        return minutes.Count + seconds.Count;
    }

    private static void WriteRow(TextWriter writer, StringBuilder line, Snapshot sample, string resolution)
    {
        line.Clear();
        line.Append(Time(sample.Time)).Append(',').Append(resolution);
        AppendNumber(line, sample.CpuPercent, 2);
        AppendNumber(line, sample.RamPercent, 2);
        AppendNumber(line, sample.GpuReady ? sample.GpuPercent : double.NaN, 2);
        AppendNumber(line, sample.DiskReadBps, 0);
        AppendNumber(line, sample.DiskWriteBps, 0);
        AppendNumber(line, sample.NetDownBps, 0);
        AppendNumber(line, sample.NetUpBps, 0);
        AppendNumber(line, sample.BatteryPresent ? sample.BatteryPercent : double.NaN, 2);
        AppendNumber(line, sample.TempReady ? sample.TempCelsius : double.NaN, 2);

        // Archived samples keep only the busiest program of each kind. In a minute row the
        // CPU leader carries its average CPU and the memory leader its average bytes.
        var cpu = Busiest(sample.TopCpu);
        AppendText(line, cpu?.Name);
        AppendNumber(line, cpu?.CpuPercent ?? double.NaN, 2);
        var memory = Busiest(sample.TopMemory);
        AppendText(line, memory?.Name);
        AppendNumber(line, memory?.MemoryBytes ?? double.NaN, 0);

        line.Append(LineEnd);
        writer.Write(line);
    }

    private static ProcessLoad? Busiest(ProcessLoad[]? ranked)
    {
        return ranked is { Length: > 0 } && !string.IsNullOrEmpty(ranked[0].Name) ? ranked[0] : null;
    }

    // Snapshot.Time is UTC. Write local time with its UTC offset, so the rows stay
    // unambiguous across a daylight saving change.
    private static string Time(DateTime time)
    {
        if (time == default)
        {
            return string.Empty;
        }

        var local = time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time;
        return new DateTimeOffset(local).ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
    }

    private static void AppendNumber(StringBuilder line, double value, int decimals)
    {
        line.Append(',');
        if (double.IsNaN(value) || double.IsInfinity(value))
        {
            return;
        }

        var rounded = Math.Round(value, decimals, MidpointRounding.AwayFromZero);
        if (rounded == 0)
        {
            rounded = 0; // no "-0"
        }

        line.Append(rounded.ToString(decimals == 0 ? "0" : "0.##", CultureInfo.InvariantCulture));
    }

    // RFC 4180: quote a field that holds a comma, a quote, or a line break, and double its quotes.
    private static void AppendText(StringBuilder line, string? text)
    {
        line.Append(',');
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (text.AsSpan().IndexOfAny(",\"\r\n") < 0)
        {
            line.Append(text);
            return;
        }

        line.Append('"').Append(text.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
    }
}
