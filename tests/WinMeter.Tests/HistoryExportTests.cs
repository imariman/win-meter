using System.Globalization;
using System.Text;
using WinMeter.Metrics;
using static WinMeter.Tests.Samples;

namespace WinMeter.Tests;

public class HistoryExportTests
{
    private const int Columns = 18;
    private const int Time = 0;
    private const int TimeLocal = 1;
    private const int Resolution = 2;
    private const int Cpu = 3;
    private const int Ram = 4;
    private const int Gpu = 5;
    private const int Battery = 10;
    private const int Temperature = 11;
    private const int TopCpu = 12;
    private const int TopMemory = 14;
    private const int TopGpu = 16;

    [Fact]
    public void HeaderListsTheColumnsInOrder()
    {
        Assert.Equal(
            "time,time_local,resolution,cpu_percent,ram_percent,gpu_percent,"
            + "disk_read_bytes_per_s,disk_write_bytes_per_s,download_bytes_per_s,upload_bytes_per_s,"
            + "battery_percent,temperature_c,"
            + "top_cpu_process,top_cpu_percent,top_memory_process,top_memory_bytes,top_gpu_process,top_gpu_percent",
            HistoryExport.Header);
        Assert.Equal(Columns, Parse(HistoryExport.Header + "\r\n")[0].Length);
    }

    [Theory]
    [InlineData("tr-TR")]
    [InlineData("de-DE")]
    [InlineData("fr-FR")]
    [InlineData("ar-SA")]
    [InlineData("en-US")]
    public void WritesNumbersInTheInvariantCulture(string culture)
    {
        var sample = At(Utc(10, 0, 5), 12.5, ("chrome", 7.891, 999), ("Code", 1, 1_234_567_890_123)).WithGpu(("game", 61.256)) with
        {
            RamPercent = 48.125,
            GpuPercent = 3.456,
            DiskReadBps = 1_234_567.8,
            DiskWriteBps = 40960,
            NetDownBps = 1024.4,
            NetUpBps = 512.5,
            BatteryPercent = 76,
            TempCelsius = 54.25
        };

        var row = WithCulture(culture, () => Single(Write(seconds: new[] { sample })));

        Assert.Equal(new[] { "second", "12.5", "48.13", "3.46", "1234568", "40960", "1024", "513", "76", "54.25" }, row[Resolution..TopCpu]);
        Assert.Equal(new[] { "chrome", "7.89", "Code", "1234567890123", "game", "61.26" }, row[TopCpu..]);
    }

    [Theory]
    [InlineData("a,b")]
    [InlineData("say \"hi\"")]
    [InlineData("two\nlines")]
    [InlineData("carriage\rreturn")]
    [InlineData("\"")]
    [InlineData(",")]
    [InlineData("İşlem ğüş")]
    public void QuotesProgramNamesThatNeedIt(string name)
    {
        var sample = At(Utc(10, 0), 30, (name, 20, 100), (name + ",mem", 1, 200)).WithGpu((name + ",gpu", 5));

        var row = Single(Write(seconds: new[] { sample }));

        Assert.Equal(name, row[TopCpu]);
        Assert.Equal(name + ",mem", row[TopMemory]);
        Assert.Equal(name + ",gpu", row[TopGpu]);
    }

    [Fact]
    public void DoublesQuotesAndLeavesPlainNamesBare()
    {
        var quoted = Write(seconds: new[] { At(Utc(10, 0), 30, ("say \"hi\", ok", 7.5, 1)) });
        var plain = Write(seconds: new[] { At(Utc(10, 0), 30, ("chrome", 7.5, 1)) });

        Assert.Contains(",\"say \"\"hi\"\", ok\",7.5,", quoted);
        Assert.Contains(",chrome,7.5,chrome,1,,\r\n", plain);
        Assert.DoesNotContain("\"", plain);
    }

    [Theory]
    [InlineData("=HYPERLINK(\"x\")", "'=HYPERLINK(\"x\")")]
    [InlineData("+cmd", "'+cmd")]
    [InlineData("-run", "'-run")]
    [InlineData("@SUM(A1)", "'@SUM(A1)")]
    [InlineData("\tTab", "'\tTab")]
    [InlineData("a=b", "a=b")]
    [InlineData("'quoted", "'quoted")]
    public void KeepsSpreadsheetsFromRunningNamesAsFormulas(string name, string written)
    {
        var sample = At(Utc(10, 0), 30, (name, 20, 100)).WithGpu((name, 5));

        var row = Single(Write(seconds: new[] { sample }));

        Assert.Equal(written, row[TopCpu]);
        Assert.Equal(written, row[TopMemory]);
        Assert.Equal(written, row[TopGpu]);
    }

    [Fact]
    public void LeavesMissingReadingsEmpty()
    {
        var sample = At(Utc(10, 0), 5) with
        {
            GpuReady = false,
            GpuPercent = 99,
            BatteryPresent = false,
            BatteryPercent = 100,
            TempReady = false,
            TempCelsius = 40
        };

        var row = Single(Write(seconds: new[] { sample }));

        Assert.Equal("5", row[Cpu]);
        Assert.Equal("", row[Gpu]);
        Assert.Equal("", row[Battery]);
        Assert.Equal("", row[Temperature]);
        Assert.Equal(new[] { "", "", "", "", "", "" }, row[TopCpu..]);
    }

    [Fact]
    public void WritesNaNAndInfinityAsEmptyCellsAndNeverMinusZero()
    {
        var sample = At(Utc(10, 0), double.NaN) with
        {
            RamPercent = double.PositiveInfinity,
            NetDownBps = -0.2,
            NetUpBps = -0.0,
            TempCelsius = -0.001
        };

        var row = Single(Write(seconds: new[] { sample }));

        Assert.Equal("", row[Cpu]);
        Assert.Equal("", row[Ram]);
        Assert.Equal("0", row[8]);
        Assert.Equal("0", row[9]);
        Assert.Equal("0", row[Temperature]);
    }

    [Fact]
    public void GapMinutesKeepOnlyTheirTime()
    {
        // No samples from 10:01 to 10:03, as while the PC sleeps.
        var history = new MinuteHistory();
        history.Add(At(Utc(10, 0, 30), 40, ("chrome", 20, 100)).WithGpu(("game", 30)));
        history.Add(At(Utc(10, 4, 10), 60, ("chrome", 30, 100)).WithGpu(("game", 50)));
        var minutes = history.Copy(out _);

        var rows = Parse(Write(minutes: minutes));

        Assert.Equal(1 + 5, rows.Count);
        Assert.Equal(new[] { Utc(10, 0), Utc(10, 1), Utc(10, 2), Utc(10, 3), Utc(10, 4) }, rows.Skip(1).Select(r => Instant(r[Time])));
        Assert.All(rows.Skip(1), r => Assert.Equal("minute", r[Resolution]));
        foreach (var gap in rows.Skip(2).Take(3))
        {
            Assert.NotEqual("", gap[TimeLocal]);
            Assert.All(gap[Cpu..], cell => Assert.Equal("", cell));
        }

        Assert.Equal("40", rows[1][Cpu]);
        Assert.Equal("60", rows[5][Cpu]);
        Assert.Equal("chrome", rows[5][TopCpu]);
        Assert.Equal("game", rows[5][TopGpu]);
        Assert.Equal("50", rows[5][TopGpu + 1]);
    }

    [Fact]
    public void WritesMinutesFirstThenSeconds()
    {
        var minutes = new[] { At(Utc(9, 58), 1), At(Utc(9, 59), 2) };
        var seconds = new[] { At(Utc(9, 59, 58), 3), At(Utc(9, 59, 59), 4), At(Utc(10, 0), 5) };
        var writer = new StringWriter();

        var count = HistoryExport.Write(writer, seconds, minutes);
        var rows = Parse(writer.ToString());

        Assert.Equal(5, count);
        Assert.Equal(new[] { "minute", "minute", "second", "second", "second" }, rows.Skip(1).Select(r => r[Resolution]));
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, rows.Skip(1).Select(r => r[Cpu]));
        Assert.All(rows, r => Assert.Equal(Columns, r.Length));
    }

    [Fact]
    public void WritesLocalTimeWithItsOffsetAndAgainForExcel()
    {
        var utc = new DateTime(2026, 7, 1, 12, 30, 45, 600, DateTimeKind.Utc);

        var row = Single(Write(seconds: new[] { At(utc, 1) }));

        var parsed = DateTimeOffset.ParseExact(row[Time], "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(utc), parsed.Offset);
        Assert.Equal(utc.AddMilliseconds(-600), parsed.UtcDateTime);
        var local = DateTime.ParseExact(row[TimeLocal], "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        Assert.Equal(parsed.DateTime, local);
    }

    [Fact]
    public void WritesOnlyTheHeaderWhenThereIsNoHistory()
    {
        Assert.Equal(HistoryExport.Header + "\r\n", Write());
    }

    [Fact]
    public void DefaultFileNameUsesTheGivenTime()
    {
        var name = WithCulture("ar-SA", () => HistoryExport.DefaultFileName(new DateTime(2026, 12, 7, 20, 1, 59)));

        Assert.Equal("winmeter-2026-12-07-2001.csv", name);
    }

    [Fact]
    public void SaveWritesUtf8WithBomAndReplacesTheFile()
    {
        var folder = NewFolder();
        try
        {
            var path = Path.Combine(folder, "history.csv");
            File.WriteAllText(path, new string('x', 100_000));
            var seconds = new[] { At(Utc(10, 0), 1, ("İşlem", 1, 1)) };

            var count = HistoryExport.Save(path, seconds, Array.Empty<Snapshot>());

            var bytes = File.ReadAllBytes(path);
            Assert.Equal(1, count);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
            Assert.Equal(Write(seconds: seconds), Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
            Assert.Equal(new[] { "history.csv" }, Directory.GetFiles(folder).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void SaveKeepsTheOldFileAndLeavesNoTempFileWhenTheWriteFails()
    {
        var folder = NewFolder();
        try
        {
            var path = Path.Combine(folder, "history.csv");
            File.WriteAllText(path, "old");

            // Fails after the first row, as a full disk or a dropped share would.
            var error = Assert.Throws<IOException>(() => HistoryExport.Save(path, new FailingRows(At(Utc(10, 0), 1)), Array.Empty<Snapshot>()));

            Assert.Equal("disk full", error.Message);
            Assert.Equal("old", File.ReadAllText(path));
            Assert.Equal(new[] { "history.csv" }, Directory.GetFiles(folder).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void SaveKeepsTheOldFileWhenAnotherProgramHasItOpen()
    {
        var folder = NewFolder();
        try
        {
            var path = Path.Combine(folder, "history.csv");
            File.WriteAllText(path, "old");
            using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.ThrowsAny<IOException>(() => HistoryExport.Save(path, new[] { At(Utc(10, 0), 1) }, Array.Empty<Snapshot>()));
            }

            Assert.Equal("old", File.ReadAllText(path));
            Assert.Equal(new[] { "history.csv" }, Directory.GetFiles(folder).Select(Path.GetFileName));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class FailingRows : IReadOnlyList<Snapshot>
    {
        private readonly Snapshot _first;

        public FailingRows(Snapshot first)
        {
            _first = first;
        }

        public int Count => 2;

        public Snapshot this[int index] => index == 0 ? _first : throw new IOException("disk full");

        public IEnumerator<Snapshot> GetEnumerator()
        {
            yield return _first;
            throw new IOException("disk full");
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    [Fact]
    public void SaveThrowsAnIOExceptionWhenTheFileIsInUse()
    {
        var folder = NewFolder();
        try
        {
            var path = Path.Combine(folder, "history.csv");
            using var held = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

            Assert.ThrowsAny<IOException>(() => HistoryExport.Save(path, new[] { At(Utc(10, 0), 1) }, Array.Empty<Snapshot>()));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static string NewFolder()
    {
        var folder = Path.Combine(Path.GetTempPath(), "winmeter-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    private static string Write(Snapshot[]? seconds = null, Snapshot[]? minutes = null)
    {
        var writer = new StringWriter(CultureInfo.CurrentCulture);
        HistoryExport.Write(writer, seconds ?? Array.Empty<Snapshot>(), minutes ?? Array.Empty<Snapshot>());
        return writer.ToString();
    }

    private static string[] Single(string csv)
    {
        var rows = Parse(csv);
        Assert.Equal(2, rows.Count);
        Assert.Equal(Columns, rows[1].Length);
        return rows[1];
    }

    private static DateTime Instant(string cell)
    {
        return DateTimeOffset.ParseExact(cell, "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture).UtcDateTime;
    }

    private static T WithCulture<T>(string name, Func<T> action)
    {
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo(name);
        try
        {
            return action();
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    // A strict RFC 4180 reader: CRLF rows, quoted fields with doubled quotes.
    private static List<string[]> Parse(string text)
    {
        var rows = new List<string[]>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"')
                {
                    field.Append(c);
                }
                else if (i + 1 < text.Length && text[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else
                {
                    quoted = false;
                    Assert.True(i + 1 == text.Length || text[i + 1] is ',' or '\r', "text after a closing quote");
                }
            }
            else if (c == '"')
            {
                Assert.True(field.Length == 0, "quote inside a bare field");
                quoted = true;
            }
            else if (c == ',')
            {
                row.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r')
            {
                Assert.True(i + 1 < text.Length && text[i + 1] == '\n', "CR without LF");
                row.Add(field.ToString());
                field.Clear();
                rows.Add(row.ToArray());
                row.Clear();
                i++;
            }
            else
            {
                Assert.True(c != '\n', "LF without CR");
                field.Append(c);
            }
        }

        Assert.False(quoted, "unterminated quote");
        Assert.True(row.Count == 0 && field.Length == 0, "last row without CRLF");
        return rows;
    }
}
