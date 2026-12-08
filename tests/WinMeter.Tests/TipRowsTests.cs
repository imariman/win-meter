using WinMeter.Metrics;
using WinMeter.Ui;

namespace WinMeter.Tests;

// Numbers are formatted with Format, as in the app, so the tests pass in any culture.
public class TipRowsTests
{
    private const string Graphics = "Intel Iris Xe Graphics";

    private static readonly Snapshot Sample = Samples.At(Samples.Utc(12, 0), 42, ("code", 5, 300));

    [Theory]
    [InlineData(MeterKind.Cpu, "CPU")]
    [InlineData(MeterKind.Memory, "Memory")]
    [InlineData(MeterKind.Gpu, "GPU")]
    [InlineData(MeterKind.Disk, "Disk")]
    [InlineData(MeterKind.Network, "Network")]
    [InlineData(MeterKind.Battery, "Battery")]
    [InlineData(MeterKind.Temperature, "Temperature")]
    public void EveryKindHasATitle(MeterKind kind, string title)
    {
        Assert.Equal(title, TipRows.Title(kind));
    }

    [Fact]
    public void EveryKindSaysSomething()
    {
        foreach (var kind in Enum.GetValues<MeterKind>())
        {
            Assert.NotEmpty(Rows(kind, Sample));
        }
    }

    [Fact]
    public void FillReplacesTheRows()
    {
        var rows = new List<TipRow>();
        TipRows.Fill(MeterKind.Disk, Sample, Graphics, rows);
        TipRows.Fill(MeterKind.Battery, Sample with { BatteryPresent = false }, Graphics, rows);
        Assert.Equal(new TipRow("Charge", "not present"), Assert.Single(rows));
    }

    [Fact]
    public void CpuShowsLoadFrequencyAndTheBusiestProgram()
    {
        var sample = Samples.At(Samples.Utc(12, 0), 80, ("chrome (4120)", 4.2, 100), ("code", 5, 200), ("chrome (4300)", 3, 300));
        var rows = Rows(MeterKind.Cpu, sample);
        Assert.Equal(["Load", "Frequency", "Busiest"], Labels(rows));
        Assert.Equal(new TipRow("Load", Format.Percent(80), LoadLevel.High), rows[0]);
        Assert.Equal(Format.Gigahertz(3000), rows[1].Value);

        // The program, as on the chart: its processes added up and no pid.
        Assert.Equal("chrome · " + Format.PercentPrecise(4.2 + 3), rows[2].Value);
    }

    [Fact]
    public void CpuLeavesOutAnUnknownFrequencyAndAnEmptyProcessList()
    {
        var rows = Rows(MeterKind.Cpu, Sample with { CpuMhz = 0, TopCpu = [] });
        Assert.Equal(["Load"], Labels(rows));
    }

    [Fact]
    public void MemoryNamesTheLargestProgram()
    {
        var sample = Samples.At(Samples.Utc(12, 0), 10, ("chrome (4120)", 0, 300), ("code", 0, 500), ("chrome (4300)", 0, 400));
        var rows = Rows(MeterKind.Memory, sample);
        Assert.Equal(["Load", "Used", "Largest"], Labels(rows));
        Assert.Equal(Format.Bytes(8) + " / " + Format.Bytes(16), rows[1].Value);
        Assert.Equal("chrome · " + Format.Bytes(700), rows[2].Value);
    }

    [Fact]
    public void GpuNamesTheBusiestProgramWithoutItsPid()
    {
        var sample = Sample.WithGpu(("msedgewebview2 (12044)", 12.5), ("game", 9));
        var rows = Rows(MeterKind.Gpu, sample);
        Assert.Equal("msedgewebview2 · " + Format.PercentPrecise(12.5), Value(rows, "Busiest"));
    }

    [Fact]
    public void GpuShowsTheFirstAdapterAndItsMemory()
    {
        var sample = Sample with
        {
            GpuPercent = 95,
            Adapters = [new GpuAdapter("NVIDIA GeForce RTX 3050 Ti", 95, 1L << 30, 4L << 30, 0), new GpuAdapter("Intel Iris Xe", 3, 0, 0, 0)]
        };
        var rows = Rows(MeterKind.Gpu, sample);
        Assert.Equal(["Usage", "Dedicated", "Adapter"], Labels(rows));
        Assert.Equal(LoadLevel.Critical, rows[0].Level);
        Assert.Equal(Format.Bytes(1L << 30) + " / " + Format.Bytes(4L << 30), rows[1].Value);
        Assert.Equal("NVIDIA GeForce RTX 3050 Ti", rows[2].Value);
    }

    [Fact]
    public void GpuNamesTheMachinesGraphicsWhenNoAdapterIsKnown()
    {
        var rows = Rows(MeterKind.Gpu, Sample with { GpuReady = false });
        Assert.Equal([new TipRow("Usage", "unavailable"), new TipRow("Adapter", Graphics)], rows);
    }

    [Fact]
    public void GpuNamesTheMachinesGraphicsForAnUnnamedAdapter()
    {
        var rows = Rows(MeterKind.Gpu, Sample with { Adapters = [new GpuAdapter("", 20, 0, 0, 0)] });
        Assert.Equal(["Usage", "Adapter"], Labels(rows));
        Assert.Equal(Graphics, Value(rows, "Adapter"));
    }

    [Fact]
    public void DiskShowsFreeSpaceOfCapacityAndTheDrive()
    {
        var rows = Rows(MeterKind.Disk, Sample with { DiskUsedPercent = 91 });
        Assert.Equal(["Used", "Free", "Read", "Write", "Drive"], Labels(rows));
        Assert.Equal(LoadLevel.Critical, rows[0].Level);
        Assert.Equal(Format.Bytes(100) + " of " + Format.Bytes(200), rows[1].Value);
        Assert.Equal(Format.Rate(100), rows[2].Value);
        Assert.Equal(Format.Rate(300), rows[3].Value);
        Assert.Equal("C:", rows[4].Value);
    }

    [Fact]
    public void DiskWithoutCapacityOrNameShowsFreeSpaceAlone()
    {
        var rows = Rows(MeterKind.Disk, Sample with { DiskTotalBytes = 0, DiskName = "" });
        Assert.Equal(["Used", "Free", "Read", "Write"], Labels(rows));
        Assert.Equal(Format.Bytes(100), rows[1].Value);
    }

    [Fact]
    public void NetworkShowsTheWifiSignalOnlyOnWifi()
    {
        Assert.Equal(["Status", "Download", "Upload", "Adapter"], Labels(Rows(MeterKind.Network, Sample)));

        var rows = Rows(MeterKind.Network, Sample with { WifiSignal = 70, NetName = "Wi-Fi" });
        Assert.Equal(["Status", "Download", "Upload", "Wi-Fi signal", "Adapter"], Labels(rows));
        Assert.Equal(Format.Percent(70), rows[3].Value);
        Assert.Equal("Wi-Fi", rows[4].Value);
    }

    [Fact]
    public void NetworkLeavesOutAnUnnamedAdapter()
    {
        Assert.Equal(["Status", "Download", "Upload"], Labels(Rows(MeterKind.Network, Sample with { NetName = "" })));
    }

    [Fact]
    public void NetworkSaysWhenItIsConnected()
    {
        Assert.Equal(new TipRow("Status", "Connected"), Rows(MeterKind.Network, Sample)[0]);
    }

    [Fact]
    public void NetworkWithoutInternetKeepsItsRatesAndWarns()
    {
        var rows = Rows(MeterKind.Network, Sample with { NetStatus = NetStatus.NoInternet });
        Assert.Equal(new TipRow("Status", "No internet", LoadLevel.High), rows[0]);
        Assert.Equal(["Status", "Download", "Upload", "Adapter"], Labels(rows));
    }

    [Fact]
    public void NetworkNotConnectedSaysOnlyThat()
    {
        var rows = Rows(MeterKind.Network, Sample with { NetStatus = NetStatus.NotConnected, NetName = "", NetDownBps = 0, NetUpBps = 0 });
        Assert.Equal([new TipRow("Status", "Not connected", LoadLevel.High)], rows);
    }

    [Fact]
    public void BatteryOnBatteryShowsTheTimeRemaining()
    {
        var rows = Rows(MeterKind.Battery, Sample with { BatteryPercent = 10, BatteryOnAc = false, BatterySeconds = 5400 });
        Assert.Equal(
            [
                new TipRow("Charge", Format.Percent(10), LoadLevel.Critical),
                new TipRow("Power", "On battery"),
                new TipRow("Remaining", Format.Remaining(5400))
            ],
            rows);
    }

    [Fact]
    public void BatteryChargingShowsNoTimeAndNoWarning()
    {
        var rows = Rows(MeterKind.Battery, Sample with { BatteryPercent = 10, BatteryCharging = true, BatterySeconds = 5400 });
        Assert.Equal([new TipRow("Charge", Format.Percent(10)), new TipRow("Power", "Charging")], rows);
    }

    [Fact]
    public void BatteryWithoutAnEstimateShowsNoTime()
    {
        var rows = Rows(MeterKind.Battery, Sample);
        Assert.Equal([new TipRow("Charge", Format.Percent(80)), new TipRow("Power", "Plugged in")], rows);
    }

    [Fact]
    public void NoBatteryIsSaidSo()
    {
        Assert.Equal([new TipRow("Charge", "not present")], Rows(MeterKind.Battery, Sample with { BatteryPresent = false }));
    }

    [Fact]
    public void TemperatureShowsTheHottestSensor()
    {
        var rows = Rows(MeterKind.Temperature, Sample with { TempCelsius = 92 });
        Assert.Equal([new TipRow("Hottest", Format.Celsius(92), LoadLevel.Critical), new TipRow("Sensor", "CPU")], rows);
        Assert.Equal(["Hottest"], Labels(Rows(MeterKind.Temperature, Sample with { TempName = "" })));
    }

    [Fact]
    public void NoTemperatureIsSaidSo()
    {
        Assert.Equal([new TipRow("Hottest", "unavailable")], Rows(MeterKind.Temperature, Sample with { TempReady = false }));
    }

    [Fact]
    public void SpokenNameListsEachRow()
    {
        Assert.Equal("CPU: Load 9%, Frequency 1.9 GHz", TipRows.Spoken("CPU", [new TipRow("Load", "9%"), new TipRow("Frequency", "1.9 GHz")]));
        Assert.Equal("GPU", TipRows.Spoken("GPU", []));
    }

    [Theory]
    [InlineData(1L << 30, 4L << 30, "used / total")]
    [InlineData(0, 4L << 30, "total")]
    [InlineData(1L << 30, 0, "used")]
    [InlineData(0, 0, "")]
    public void DedicatedMemoryShowsWhatIsKnown(long used, long total, string shape)
    {
        var expected = shape switch
        {
            "used / total" => Format.Bytes(used) + " / " + Format.Bytes(total),
            "total" => Format.Bytes(total),
            "used" => Format.Bytes(used),
            _ => ""
        };
        Assert.Equal(expected, MeterText.Dedicated(new GpuAdapter("GPU", 0, used, total, 0)));
    }

    [Theory]
    [InlineData(true, true, "Charging")]
    [InlineData(true, false, "Charging")]
    [InlineData(false, true, "Plugged in")]
    [InlineData(false, false, "On battery")]
    public void PowerSourceNamesTheCharger(bool charging, bool onAc, string expected)
    {
        Assert.Equal(expected, MeterText.PowerSource(Sample with { BatteryCharging = charging, BatteryOnAc = onAc }));
    }

    [Theory]
    [InlineData(true, false, 600, true)]
    [InlineData(true, true, 600, false)]
    [InlineData(true, false, -1, false)]
    [InlineData(false, false, 600, false)]
    public void RemainingTimeShowsOnlyOnBattery(bool present, bool charging, int seconds, bool shown)
    {
        Assert.Equal(shown, MeterText.ShowsRemaining(Sample with { BatteryPresent = present, BatteryCharging = charging, BatterySeconds = seconds }));
    }

    private static List<TipRow> Rows(MeterKind kind, Snapshot sample)
    {
        var rows = new List<TipRow>();
        TipRows.Fill(kind, sample, Graphics, rows);
        return rows;
    }

    private static string[] Labels(List<TipRow> rows)
    {
        return rows.Select(row => row.Label).ToArray();
    }

    private static string Value(List<TipRow> rows, string label)
    {
        return rows.Single(row => row.Label == label).Value;
    }
}
