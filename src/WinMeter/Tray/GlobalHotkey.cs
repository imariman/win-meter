using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace WinMeter.Tray;

/// <summary>
/// The system-wide shortcut that opens and closes the dashboard. It listens on a
/// message-only window of its own, so it does not depend on the taskbar strip being shown.
/// </summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int HotkeyMessage = 0x0312;
    private const int HotkeyId = 0x574D;
    private const uint NoRepeat = 0x4000;

    private readonly HwndSource _window;
    private bool _registered;
    private bool _paused;
    private bool _disposed;

    public GlobalHotkey()
    {
        // HWND_MESSAGE: no taskbar button, no z-order, never shown.
        _window = new HwndSource(new HwndSourceParameters("WinMeter shortcut")
        {
            ParentWindow = new IntPtr(-3),
            WindowStyle = 0,
            Width = 0,
            Height = 0
        });
        _window.AddHook(OnMessage);
        Shortcut = Shortcut.Load();
    }

    public event EventHandler? Pressed;

    /// <summary>The shortcut or whether WinMeter holds it changed.</summary>
    public event EventHandler? Changed;

    public Shortcut Shortcut { get; private set; }

    /// <summary>False when another app registered the same keys first.</summary>
    public bool IsAvailable => _registered || _paused;

    public void Start()
    {
        _registered = Register(Shortcut);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Tries again if another app held the keys at startup and has let go since.</summary>
    public void Retry()
    {
        if (_registered || _paused || _disposed)
        {
            return;
        }

        _registered = Register(Shortcut);
        if (_registered)
        {
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Lets the keys through while the home screen records a new shortcut, so pressing the current one is recorded too.</summary>
    public void Pause()
    {
        if (_paused || _disposed)
        {
            return;
        }

        Unregister();
        _paused = true;
    }

    public void Resume()
    {
        if (!_paused || _disposed)
        {
            return;
        }

        _paused = false;
        _registered = Register(Shortcut);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Switches to <paramref name="next"/>. If another app holds it, keeps the current shortcut and returns false.</summary>
    public bool TryChange(Shortcut next)
    {
        if (_disposed || !next.IsUsable)
        {
            return false;
        }

        Unregister();
        _paused = false;
        var taken = Register(next);
        if (taken)
        {
            Shortcut = next;
            Shortcut.Save();
        }

        _registered = taken || Register(Shortcut);
        Changed?.Invoke(this, EventArgs.Empty);
        return taken;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Unregister();
        _window.RemoveHook(OnMessage);
        _window.Dispose();
    }

    private bool Register(Shortcut shortcut)
    {
        return shortcut.IsUsable
            && RegisterHotKey(_window.Handle, HotkeyId, (uint)shortcut.Modifiers | NoRepeat, (uint)shortcut.VirtualKey);
    }

    private void Unregister()
    {
        if (_registered)
        {
            UnregisterHotKey(_window.Handle, HotkeyId);
            _registered = false;
        }
    }

    private IntPtr OnMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (message == HotkeyMessage && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            Pressed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr window, int id, uint modifiers, uint virtualKey);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr window, int id);
}
