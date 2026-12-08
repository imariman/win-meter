using WinMeter.Metrics;
using WinMeter.Ui;

namespace WinMeter.Tests;

public class NetStatusTests
{
    // NLM_CONNECTIVITY values, as INetworkListManager.GetConnectivity returns them.
    private const int Disconnected = 0;
    private const int Ipv4NoTraffic = 0x1;
    private const int Ipv6NoTraffic = 0x2;
    private const int Ipv4Subnet = 0x10;
    private const int Ipv4LocalNetwork = 0x20;
    private const int Ipv4Internet = 0x40;
    private const int Ipv6Subnet = 0x100;
    private const int Ipv6LocalNetwork = 0x200;
    private const int Ipv6Internet = 0x400;

    private static readonly Snapshot Sample = Samples.At(Samples.Utc(12, 0), 42);

    [Theory]
    [InlineData(Ipv4Internet)]
    [InlineData(Ipv6Internet)]
    [InlineData(Ipv4Internet | Ipv6Internet)]
    [InlineData(Ipv4Internet | Ipv6LocalNetwork)]
    [InlineData(Ipv4NoTraffic | Ipv6Internet)]
    public void InternetOverEitherFamilyIsConnected(int connectivity)
    {
        Assert.Equal(NetStatus.Connected, NetStatusRules.From(hasAdapter: true, connectivity));
    }

    [Theory]
    [InlineData(Ipv4NoTraffic | Ipv6NoTraffic)]
    [InlineData(Ipv4Subnet)]
    [InlineData(Ipv4LocalNetwork)]
    [InlineData(Ipv4LocalNetwork | Ipv6Subnet | Ipv6LocalNetwork)]
    public void ALinkWithoutInternetIsNoInternet(int connectivity)
    {
        Assert.Equal(NetStatus.NoInternet, NetStatusRules.From(hasAdapter: true, connectivity));
    }

    [Fact]
    public void WindowsSayingDisconnectedIsNotConnectedEvenWithAnAdapter()
    {
        // The adapter lookup keeps an unplugged adapter for a few seconds; Windows knows first.
        Assert.Equal(NetStatus.NotConnected, NetStatusRules.From(hasAdapter: true, Disconnected));
    }

    [Fact]
    public void AnUnansweredQueryCountsAsConnected()
    {
        Assert.Equal(NetStatus.Connected, NetStatusRules.From(hasAdapter: true, connectivity: null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(Disconnected)]
    [InlineData(Ipv4LocalNetwork)]
    [InlineData(Ipv4Internet | Ipv6Internet)]
    public void NoAdapterIsNotConnected(int? connectivity)
    {
        Assert.Equal(NetStatus.NotConnected, NetStatusRules.From(hasAdapter: false, connectivity));
    }

    [Theory]
    [InlineData(NetStatus.Connected, "Connected")]
    [InlineData(NetStatus.NoInternet, "No internet")]
    [InlineData(NetStatus.NotConnected, "Not connected")]
    public void EachStatusHasItsWords(NetStatus status, string words)
    {
        Assert.Equal(words, MeterText.Connection(Sample with { NetStatus = status }));
    }

    [Fact]
    public void TheCardSaysTheStatusBeforeTheRate()
    {
        Assert.Equal("Network: Connected, download " + Format.Rate(2048), MeterText.NetSpoken(Sample with { NetDownBps = 2048 }));
        Assert.Equal("Network: No internet, download " + Format.Rate(0), MeterText.NetSpoken(Sample with { NetStatus = NetStatus.NoInternet, NetDownBps = 0 }));
        Assert.Equal("Network: Not connected", MeterText.NetSpoken(Sample with { NetStatus = NetStatus.NotConnected }));
    }

    [Fact]
    public void TheStripShowsTheRateWhileConnected()
    {
        var sample = Sample with { NetDownBps = 2048 };
        Assert.Equal(Format.CompactRate(2048), MeterText.StripNet(sample));
        Assert.Equal(LoadLevel.Normal, MeterText.ConnectionLevel(sample));
    }

    [Theory]
    [InlineData(NetStatus.NoInternet, "local")]
    [InlineData(NetStatus.NotConnected, "off")]
    public void TheStripShowsAWordWithoutInternet(NetStatus status, string word)
    {
        // A word, not "0", so the state never rests on the amber color alone.
        var sample = Sample with { NetStatus = status, NetDownBps = 0 };
        Assert.Equal(word, MeterText.StripNet(sample));
        Assert.Equal(LoadLevel.High, MeterText.ConnectionLevel(sample));
    }
}
