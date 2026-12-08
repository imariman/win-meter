using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WinMeter.Metrics;

/// <summary>
/// Asks the Windows Network List Manager whether the internet is reachable: the
/// answer behind the taskbar's network icon. Windows works that out on its own;
/// this only reads the result, so WinMeter sends nothing over the network.
/// </summary>
internal sealed class InternetAccess : IDisposable
{
    // How long to wait after Windows refused to create the manager, as when its
    // service is disabled, so a missing service does not cost an exception every read.
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMinutes(1);

    private INetworkListManager? _manager;
    private DateTime _retryAt;

    /// <summary>The NLM_CONNECTIVITY flags, or null when Windows could not be asked.</summary>
    public int? Read()
    {
        if (_manager == null)
        {
            if (DateTime.UtcNow < _retryAt)
            {
                return null;
            }

            try
            {
                _manager = (INetworkListManager)new NetworkListManager();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex);
                _retryAt = DateTime.UtcNow + RetryDelay;
                return null;
            }
        }

        try
        {
            return _manager.GetConnectivity(out var flags) == 0 ? flags : null;
        }
        catch (Exception ex)
        {
            // The service may be restarting. Start over on the next read.
            Debug.WriteLine(ex);
            Release();
            return null;
        }
    }

    public void Dispose()
    {
        Release();
    }

    private void Release()
    {
        var manager = _manager;
        _manager = null;
        if (manager == null)
        {
            return;
        }

        try
        {
            Marshal.FinalReleaseComObject(manager);
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex);
        }
    }

    [ComImport]
    [Guid("DCB00C01-570F-4A9B-8D69-199FDBA5723B")]
    private class NetworkListManager
    {
    }

    // Methods in vtable order, after IDispatch. Only GetConnectivity is called; the
    // ones before it hold their slots.
    [ComImport]
    [Guid("DCB00000-570F-4A9B-8D69-199FDBA5723B")]
    [InterfaceType(ComInterfaceType.InterfaceIsDual)]
    private interface INetworkListManager
    {
        void GetNetworks(int flags, out IntPtr networks);

        void GetNetwork(Guid networkId, out IntPtr network);

        void GetNetworkConnections(out IntPtr connections);

        void GetNetworkConnection(Guid connectionId, out IntPtr connection);

        void GetIsConnectedToInternet(out short connected);

        void GetIsConnected(out short connected);

        [PreserveSig]
        int GetConnectivity(out int connectivity);
    }
}
