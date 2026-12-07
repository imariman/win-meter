using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace WinMeter.Tray;

/// <summary>Why WinMeter does not hold its shortcut.</summary>
internal enum HotkeyProblem
{
    None,

    /// <summary>Another app registered the same keys first (ERROR_HOTKEY_ALREADY_REGISTERED).</summary>
    Taken,

    /// <summary>On one of the user's keyboard layouts the keys type a character, which the shortcut would take from every app.</summary>
    TypesCharacter,

    /// <summary>RegisterHotKey failed for another reason; <see cref="GlobalHotkey.Error"/> has the Win32 error.</summary>
    Refused
}

/// <summary>
/// The system-wide shortcut that opens and closes the dashboard. It listens on a
/// message-only window of its own, so it does not depend on the taskbar strip being shown.
/// </summary>
internal sealed class GlobalHotkey : IDisposable
{
    private const int HotkeyMessage = 0x0312;
    private const int HotkeyId = 0x574D;
    private const uint NoRepeat = 0x4000;
    private const int AlreadyRegistered = 1409;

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

    /// <summary>Why the current shortcut is not held. None while it is held, turned off, or being re-recorded.</summary>
    public HotkeyProblem Problem { get; private set; }

    /// <summary>The Win32 error behind the last <see cref="HotkeyProblem.Refused"/>.</summary>
    public int Error { get; private set; }

    public void Start()
    {
        Problem = Register(Shortcut);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Tries again if another app held the keys at startup and has let go since.</summary>
    public void Retry()
    {
        if (_registered || _paused || _disposed || Shortcut.IsOff)
        {
            return;
        }

        Problem = Register(Shortcut);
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
        Problem = Register(Shortcut);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Switches to <paramref name="next"/>, or turns the shortcut off with <see cref="Shortcut.Off"/>.
    /// If <paramref name="next"/> cannot be held, keeps the current shortcut and returns why.
    /// </summary>
    public HotkeyProblem TryChange(Shortcut next)
    {
        if (_disposed)
        {
            return HotkeyProblem.Refused;
        }

        Unregister();
        _paused = false;
        var problem = Register(next);
        if (problem == HotkeyProblem.None)
        {
            Shortcut = next;
            Shortcut.Save();
            Problem = HotkeyProblem.None;
        }
        else
        {
            var error = Error;
            Problem = Register(Shortcut);
            Error = error;
        }

        Changed?.Invoke(this, EventArgs.Empty);
        return problem;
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

    private HotkeyProblem Register(Shortcut shortcut)
    {
        if (shortcut.IsOff)
        {
            return HotkeyProblem.None;
        }

        switch (shortcut.Check())
        {
            case ShortcutVerdict.Usable:
                break;
            case ShortcutVerdict.TypesCharacter:
                return HotkeyProblem.TypesCharacter;
            default:
                Error = 0;
                return HotkeyProblem.Refused;
        }

        if (RegisterHotKey(_window.Handle, HotkeyId, (uint)shortcut.Modifiers | NoRepeat, (uint)shortcut.VirtualKey))
        {
            _registered = true;
            return HotkeyProblem.None;
        }

        Error = Marshal.GetLastWin32Error();
        return Error == AlreadyRegistered ? HotkeyProblem.Taken : HotkeyProblem.Refused;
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
