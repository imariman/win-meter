using WinMeter.Metrics;

namespace WinMeter.Ui;

/// <summary>
/// Text that the detail screen and the strip's tooltips both show, kept in one
/// place so the two always agree.
/// </summary>
internal static class MeterText
{
    // The first adapter's name, or the display adapters Windows lists when no
    // adapter was identified. graphics is MachineProfile.Graphics.
    public static string AdapterName(Snapshot latest, string graphics)
    {
        return latest.Adapters.Length > 0 && latest.Adapters[0].Name.Length > 0 ? latest.Adapters[0].Name : graphics;
    }

    // "1.2 GB / 4.0 GB" when both are known, otherwise whichever one is known.
    // Empty when neither is.
    public static string Dedicated(GpuAdapter adapter)
    {
        if (adapter.DedicatedBytes > 0 && adapter.DedicatedUsedBytes > 0)
        {
            return Format.Bytes(adapter.DedicatedUsedBytes) + " / " + Format.Bytes(adapter.DedicatedBytes);
        }

        if (adapter.DedicatedBytes > 0)
        {
            return Format.Bytes(adapter.DedicatedBytes);
        }

        return adapter.DedicatedUsedBytes > 0 ? Format.Bytes(adapter.DedicatedUsedBytes) : "";
    }

    public static string PowerSource(Snapshot latest)
    {
        if (latest.BatteryCharging)
        {
            return "Charging";
        }

        return latest.BatteryOnAc ? "Plugged in" : "On battery";
    }

    // Windows estimates the time left only while the battery is in use.
    public static bool ShowsRemaining(Snapshot latest)
    {
        return latest.BatteryPresent && !latest.BatteryCharging && latest.BatterySeconds >= 0;
    }

    // In the words of the taskbar's network icon.
    public static string Connection(Snapshot latest)
    {
        return latest.NetStatus switch
        {
            NetStatus.NoInternet => "No internet",
            NetStatus.NotConnected => "Not connected",
            _ => "Connected"
        };
    }

    // What a screen reader says for the home screen's network card: "Network: Connected, download 1.2 KB/s".
    public static string NetSpoken(Snapshot latest)
    {
        var spoken = "Network: " + Connection(latest);
        return latest.NetStatus == NetStatus.NotConnected ? spoken : spoken + ", download " + Format.Rate(latest.NetDownBps);
    }

    // The strip's NET value: the download rate, or a word in its place when there is no
    // internet. Both words fit the width a rate takes, so the strip keeps its size.
    public static string StripNet(Snapshot latest)
    {
        return latest.NetStatus switch
        {
            NetStatus.NoInternet => "local",
            NetStatus.NotConnected => "off",
            _ => Format.CompactRate(latest.NetDownBps)
        };
    }

    // Amber without internet. The words above say it too, so color is never the only sign.
    public static string ConnectionLevel(Snapshot latest)
    {
        return latest.NetStatus == NetStatus.Connected ? LoadLevel.Normal : LoadLevel.High;
    }
}
