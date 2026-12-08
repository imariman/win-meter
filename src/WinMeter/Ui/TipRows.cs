using System.Collections.Generic;
using System.Text;
using WinMeter.Metrics;

namespace WinMeter.Ui;

/// <summary>One line of a strip tooltip, such as "Load  42%". Level colors the value as on the strip.</summary>
internal readonly record struct TipRow(string Label, string Value, string Level = LoadLevel.Normal);

/// <summary>
/// What each strip tooltip says. Plain text from a sample, with no WPF behind it,
/// so every case can be tested. The busiest program is found as for the chart's
/// hover note, so the tooltip and the detail screen name the same program.
/// </summary>
internal static class TipRows
{
    public static string Title(MeterKind kind)
    {
        return kind switch
        {
            MeterKind.Cpu => "CPU",
            MeterKind.Memory => "Memory",
            MeterKind.Gpu => "GPU",
            MeterKind.Disk => "Disk",
            MeterKind.Network => "Network",
            MeterKind.Battery => "Battery",
            _ => "Temperature"
        };
    }

    // Replaces rows with the lines for kind. graphics names the adapters when the
    // sample has none, as on the detail screen (MachineProfile.Graphics).
    public static void Fill(MeterKind kind, Snapshot latest, string graphics, List<TipRow> rows)
    {
        rows.Clear();
        switch (kind)
        {
            case MeterKind.Cpu:
                rows.Add(new TipRow("Load", Format.Percent(latest.CpuPercent), LoadLevel.For(latest.CpuPercent)));
                if (latest.CpuMhz > 0)
                {
                    rows.Add(new TipRow("Frequency", Format.Gigahertz(latest.CpuMhz)));
                }

                if (ProcessGroups.Busiest(latest.TopCpu, byCpu: true) is [var busiest])
                {
                    rows.Add(new TipRow("Busiest", busiest.Name + " · " + Format.PercentPrecise(busiest.CpuPercent)));
                }

                break;
            case MeterKind.Memory:
                rows.Add(new TipRow("Load", Format.Percent(latest.RamPercent), LoadLevel.For(latest.RamPercent)));
                rows.Add(new TipRow("Used", Format.Bytes(latest.RamUsedBytes) + " / " + Format.Bytes(latest.RamTotalBytes)));
                if (ProcessGroups.Busiest(latest.TopMemory, byCpu: false) is [var largest])
                {
                    rows.Add(new TipRow("Largest", largest.Name + " · " + Format.Bytes(largest.MemoryBytes)));
                }

                break;
            case MeterKind.Gpu:
                rows.Add(latest.GpuReady
                    ? new TipRow("Usage", Format.Percent(latest.GpuPercent), LoadLevel.For(latest.GpuPercent))
                    : new TipRow("Usage", "unavailable"));
                var memory = latest.Adapters.Length > 0 ? MeterText.Dedicated(latest.Adapters[0]) : "";
                if (memory.Length > 0)
                {
                    rows.Add(new TipRow("Dedicated", memory));
                }

                rows.Add(new TipRow("Adapter", MeterText.AdapterName(latest, graphics)));
                if (ProcessGroups.Busiest(latest.TopGpu) is [var gpu])
                {
                    rows.Add(new TipRow("Busiest", gpu.Name + " · " + Format.PercentPrecise(gpu.Percent)));
                }

                break;
            case MeterKind.Disk:
                rows.Add(new TipRow("Used", Format.Percent(latest.DiskUsedPercent), LoadLevel.For(latest.DiskUsedPercent)));
                rows.Add(new TipRow("Free", latest.DiskTotalBytes > 0
                    ? Format.Bytes(latest.DiskFreeBytes) + " of " + Format.Bytes(latest.DiskTotalBytes)
                    : Format.Bytes(latest.DiskFreeBytes)));
                rows.Add(new TipRow("Read", Format.Rate(latest.DiskReadBps)));
                rows.Add(new TipRow("Write", Format.Rate(latest.DiskWriteBps)));
                if (latest.DiskName.Length > 0)
                {
                    rows.Add(new TipRow("Drive", latest.DiskName));
                }

                break;
            case MeterKind.Network:
                rows.Add(new TipRow("Status", MeterText.Connection(latest), MeterText.ConnectionLevel(latest)));
                if (latest.NetStatus == NetStatus.NotConnected)
                {
                    // No adapter, so no rates to show.
                    break;
                }

                rows.Add(new TipRow("Download", Format.Rate(latest.NetDownBps)));
                rows.Add(new TipRow("Upload", Format.Rate(latest.NetUpBps)));
                if (latest.WifiSignal >= 0)
                {
                    rows.Add(new TipRow("Wi-Fi signal", Format.Percent(latest.WifiSignal)));
                }

                if (latest.NetName.Length > 0)
                {
                    rows.Add(new TipRow("Adapter", latest.NetName));
                }

                break;
            case MeterKind.Battery:
                if (!latest.BatteryPresent)
                {
                    rows.Add(new TipRow("Charge", "not present"));
                    break;
                }

                rows.Add(new TipRow("Charge", Format.Percent(latest.BatteryPercent), LoadLevel.ForBattery(latest.BatteryPercent, latest.BatteryCharging)));
                rows.Add(new TipRow("Power", MeterText.PowerSource(latest)));
                if (MeterText.ShowsRemaining(latest))
                {
                    rows.Add(new TipRow("Remaining", Format.Remaining(latest.BatterySeconds)));
                }

                break;
            default:
                if (!latest.TempReady)
                {
                    rows.Add(new TipRow("Hottest", "unavailable"));
                    break;
                }

                rows.Add(new TipRow("Hottest", Format.Celsius(latest.TempCelsius), LoadLevel.For(latest.TempCelsius)));
                if (latest.TempName.Length > 0)
                {
                    rows.Add(new TipRow("Sensor", latest.TempName));
                }

                break;
        }
    }

    // What a screen reader says for the card: "CPU: Load 9%, Frequency 1.9 GHz".
    public static string Spoken(string title, IReadOnlyList<TipRow> rows)
    {
        var spoken = new StringBuilder(title);
        for (var i = 0; i < rows.Count; i++)
        {
            spoken.Append(i == 0 ? ": " : ", ").Append(rows[i].Label).Append(' ').Append(rows[i].Value);
        }

        return spoken.ToString();
    }
}
