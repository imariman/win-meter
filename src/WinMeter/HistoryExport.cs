using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using WinMeter.Metrics;

namespace WinMeter;

/// <summary>
/// Writes the recorded history as one CSV file: the one-minute averages of the last day,
/// then the per-second samples the sampler keeps. The resolution column tells them apart.
/// Numbers use the invariant culture; a cell is empty where there is no reading, which
/// includes the NaN values of a gap minute. No WPF here, so the tests can compile it.
/// </summary>
internal static class HistoryExport
{
    public const string Header =
        "time,time_local,resolution,cpu_percent,ram_percent,gpu_percent,"
        + "disk_read_bytes_per_s,disk_write_bytes_per_s,download_bytes_per_s,upload_bytes_per_s,"
        + "battery_percent,temperature_c,"
        + "top_cpu_process,top_cpu_percent,top_memory_process,top_memory_bytes,top_gpu_process,top_gpu_percent";

    private const string LineEnd = "\r\n";

    public static string DefaultFileName(DateTime now)
    {
        return "winmeter-" + now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture) + ".csv";
    }

    // Returns the number of rows written, not counting the header. The file is written next
    // to the target and then moved over it, so a failed write leaves the old file as it was.
    public static int Save(string path, IReadOnlyList<Snapshot> seconds, IReadOnlyList<Snapshot> minutes)
    {
        var full = Path.GetFullPath(path);

        // A file another program holds open, such as the last export still open in Excel,
        // fails here with "being used by another process". File.Move would only say
        // "access denied".
        if (File.Exists(full))
        {
            using (new FileStream(full, FileMode.Open, FileAccess.Write, FileShare.None))
            {
            }
        }

        var temp = Path.Combine(
            Path.GetDirectoryName(full) ?? string.Empty,
            Path.GetFileName(full) + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".tmp");
        try
        {
            int rows;
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)))
            {
                rows = Write(writer, seconds, minutes);
                writer.Flush();
                stream.Flush(flushToDisk: true);
            }

            File.Move(temp, full, overwrite: true);
            return rows;
        }
        catch
        {
            try
            {
                File.Delete(temp);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }

            throw;
        }
    }

    public static int Write(TextWriter writer, IReadOnlyList<Snapshot> seconds, IReadOnlyList<Snapshot> minutes)
    {
        writer.Write(Header);
        writer.Write(LineEnd);
        var line = new StringBuilder(256);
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
        AppendTime(line, sample.Time);
        line.Append(',').Append(resolution);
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
        // CPU leader carries its average CPU, the memory leader its average bytes, and the
        // GPU leader its average load.
        var cpu = Busiest(sample.TopCpu);
        AppendText(line, cpu?.Name);
        AppendNumber(line, cpu?.CpuPercent ?? double.NaN, 2);
        var memory = Busiest(sample.TopMemory);
        AppendText(line, memory?.Name);
        AppendNumber(line, memory?.MemoryBytes ?? double.NaN, 0);
        var gpu = Busiest(sample.TopGpu);
        AppendText(line, gpu?.Name);
        AppendNumber(line, gpu?.Percent ?? double.NaN, 2);

        line.Append(LineEnd);
        writer.Write(line);
    }

    private static ProcessLoad? Busiest(ProcessLoad[]? ranked)
    {
        return ranked is { Length: > 0 } && !string.IsNullOrEmpty(ranked[0].Name) ? ranked[0] : null;
    }

    private static GpuProcessLoad? Busiest(GpuProcessLoad[]? ranked)
    {
        return ranked is { Length: > 0 } && !string.IsNullOrEmpty(ranked[0].Name) ? ranked[0] : null;
    }

    // Snapshot.Time is UTC. time is local time in ISO 8601 with its UTC offset, so the rows
    // stay unambiguous across a daylight saving change. Excel reads that as text, so
    // time_local repeats it without the T and the offset, a form Excel reads as a date.
    private static void AppendTime(StringBuilder line, DateTime time)
    {
        if (time == default)
        {
            line.Append(',');
            return;
        }

        var local = new DateTimeOffset(time.Kind == DateTimeKind.Utc ? time.ToLocalTime() : time);
        line.Append(local.ToString("yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture))
            .Append(',')
            .Append(local.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture));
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

    // A name that starts like a formula gets a leading apostrophe, so a spreadsheet shows it
    // as text instead of running it. Then RFC 4180: quote a field that holds a comma, a quote
    // or a line break, and double its quotes.
    private static void AppendText(StringBuilder line, string? text)
    {
        line.Append(',');
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (text[0] is '=' or '+' or '-' or '@' or '\t' or '\r')
        {
            text = "'" + text;
        }

        if (text.AsSpan().IndexOfAny(",\"\r\n") < 0)
        {
            line.Append(text);
            return;
        }

        line.Append('"').Append(text.Replace("\"", "\"\"", StringComparison.Ordinal)).Append('"');
    }
}
