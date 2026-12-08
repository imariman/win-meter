namespace WinMeter.Metrics;

/// <summary>
/// Whether this PC reaches the internet, as the taskbar's network icon shows it.
/// Internet access is Windows' answer for the whole machine, not for the one adapter
/// whose rates NET shows, so a second adapter with internet still counts.
/// </summary>
public enum NetStatus
{
    /// <summary>An adapter carries the default route, and Windows reports internet access or has not said otherwise.</summary>
    Connected,

    /// <summary>An adapter carries the default route, but Windows reports no internet access on any adapter: local network only, or a sign-in page.</summary>
    NoInternet,

    /// <summary>No adapter carries a default route: unplugged, Wi-Fi off, or airplane mode.</summary>
    NotConnected
}

/// <summary>
/// Turns what the sampler found into a <see cref="NetStatus"/>. Plain logic with
/// no Windows call behind it, so every case can be tested.
/// </summary>
internal static class NetStatusRules
{
    // NLM_CONNECTIVITY flags from INetworkListManager.GetConnectivity: Windows found the
    // internet over IPv4 or IPv6. The same answer drives the taskbar's network icon.
    public const int Disconnected = 0;
    public const int Ipv4Internet = 0x40;
    public const int Ipv6Internet = 0x400;

    /// <summary>
    /// <paramref name="connectivity"/> is the NLM_CONNECTIVITY value, or null when
    /// Windows could not be asked. Without an answer an adapter counts as connected,
    /// so a failed query never claims the internet is down.
    /// </summary>
    public static NetStatus From(bool hasAdapter, int? connectivity)
    {
        if (!hasAdapter)
        {
            return NetStatus.NotConnected;
        }

        if (connectivity is not { } flags)
        {
            return NetStatus.Connected;
        }

        // NLM_CONNECTIVITY_DISCONNECTED: Windows has already seen the link go. The
        // adapter lookup keeps the last adapter for a few seconds, and without this
        // an unplugged cable would read "No internet" before "Not connected".
        if (flags == Disconnected)
        {
            return NetStatus.NotConnected;
        }

        return (flags & (Ipv4Internet | Ipv6Internet)) != 0 ? NetStatus.Connected : NetStatus.NoInternet;
    }
}
