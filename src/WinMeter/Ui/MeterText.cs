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
}
