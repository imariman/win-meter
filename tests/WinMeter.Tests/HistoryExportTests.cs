using System.Globalization;
using System.Text;
using WinMeter.Metrics;
using static WinMeter.Tests.Samples;

namespace WinMeter.Tests;

public class HistoryExportTests
{
    private const int Columns = 15;

    [Fact]
    public void HeaderListsTheColumnsInOrder()
    {
        Assert.Equal(
            "time,resolution,cpu_percent,ram_percent,gpu_percent,disk_read_bps,disk_write_bps,download_bps,upload_bps,"
            + "battery_percent,temperature_c,top_cpu_process,top_cpu_percent,top_memory_process,top_memory_bytes",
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
        var sample = At(Utc(10, 0, 5), 12.5, ("chrome", 7.891, 999), ("Code", 1, 1_234_567_890_123)) with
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

        Assert.Equal(new[] { "second", "12.5", "48.13", "3.46", "1234568", "40960", "1024", "513", "76", "54.25" }, row[1..11]);
        Assert.Equal(new[] { "chrome", "7.89", "Code", "1234567890123" }, row[11..]);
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
        var sample = At(Utc(10, 0), 30, (name, 20, 100), (name + ",mem", 1, 200));

        var row = Single(Write(seconds: new[] { sample }));

        Assert.Equal(name, row[11]);
        Assert.Equal(name + ",mem", row[13]);
    }

    [Fact]
    public void DoublesQuotesAndLeavesPlainNamesBare()
    {
        var quoted = Write(seconds: new[] { At(Utc(10, 0), 30, ("say \"hi\", ok", 7.5, 1)) });
        var plain = Write(seconds: new[] { At(Utc(10, 0), 30, ("chrome", 7.5, 1)) });

        Assert.Contains(",\"say \"\"hi\"\", ok\",7.5,", quoted);
        Assert.Contains(",chrome,7.5,chrome,1\r\n", plain);
        Assert.DoesNotContain("\"", plain);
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

        Assert.Equal("5", row[2]);
        Assert.Equal("", row[4]);
        Assert.Equal("", row[9]);
        Assert.Equal("", row[10]);
        Assert.Equal(new[] { "", "", "", "" }, row[11..]);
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

        Assert.Equal("", row[2]);
        Assert.Equal("", row[3]);
        Assert.Equal("0", row[7]);
        Assert.Equal("0", row[8]);
        Assert.Equal("0", row[10]);
    }

    [Fact]
    public void GapMinutesKeepOnlyTheirTime()
    {
        // No samples from 10:01 to 10:03, as while the PC sleeps.
        var history = new MinuteHistory();
        history.Add(At(Utc(10, 0, 30), 40, ("chrome", 20, 100)));
        history.Add(At(Utc(10, 4, 10), 60, ("chrome", 30, 100)));
        var minutes = history.Copy(out _);

        var rows = Parse(Write(minutes: minutes));

        Assert.Equal(1 + 5, rows.Count);
        Assert.Equal(new[] { Utc(10, 0), Utc(10, 1), Utc(10, 2), Utc(10, 3), Utc(10, 4) }, rows.Skip(1).Select(r => Instant(r[0])));
        Assert.All(rows.Skip(1), r => Assert.Equal("minute", r[1]));
        foreach (var gap in rows.Skip(2).Take(3))
        {
            Assert.All(gap[2..], cell => Assert.Equal("", cell));
        }

        Assert.Equal("40", rows[1][2]);
        Assert.Equal("60", rows[5][2]);
        Assert.Equal("chrome", rows[5][11]);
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
        Assert.Equal(new[] { "minute", "minute", "second", "second", "second" }, rows.Skip(1).Select(r => r[1]));
        Assert.Equal(new[] { "1", "2", "3", "4", "5" }, rows.Skip(1).Select(r => r[2]));
        Assert.All(rows, r => Assert.Equal(Columns, r.Length));
    }

    [Fact]
    public void WritesLocalTimeWithItsOffset()
    {
        var utc = new DateTime(2026, 7, 1, 12, 30, 45, 600, DateTimeKind.Utc);

        var cell = Single(Write(seconds: new[] { At(utc, 1) }))[0];

        var parsed = DateTimeOffset.ParseExact(cell, "yyyy-MM-dd'T'HH:mm:sszzz", CultureInfo.InvariantCulture);
        Assert.Equal(TimeZoneInfo.Local.GetUtcOffset(utc), parsed.Offset);
        Assert.Equal(utc.AddMilliseconds(-600), parsed.UtcDateTime);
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
        var path = Path.Combine(Path.GetTempPath(), "winmeter-test-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            File.WriteAllText(path, new string('x', 100_000));
            var seconds = new[] { At(Utc(10, 0), 1, ("İşlem", 1, 1)) };

            var count = HistoryExport.Save(path, seconds, Array.Empty<Snapshot>());

            var bytes = File.ReadAllBytes(path);
            Assert.Equal(1, count);
            Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes[..3]);
            Assert.Equal(Write(seconds: seconds), Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SaveThrowsWhenTheFileIsInUse()
    {
        var path = Path.Combine(Path.GetTempPath(), "winmeter-test-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            using var held = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);

            Assert.ThrowsAny<IOException>(() => HistoryExport.Save(path, new[] { At(Utc(10, 0), 1) }, Array.Empty<Snapshot>()));
        }
        finally
        {
            File.Delete(path);
        }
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
