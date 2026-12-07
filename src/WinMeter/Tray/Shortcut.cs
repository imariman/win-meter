using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using Microsoft.Win32;

namespace WinMeter.Tray;

/// <summary>
/// A key and the modifiers held with it. WPF's <see cref="ModifierKeys"/> values
/// (Alt 1, Control 2, Shift 4, Windows 8) are the ones RegisterHotKey takes.
/// </summary>
internal readonly record struct Shortcut(ModifierKeys Modifiers, Key Key)
{
    private const string KeyPath = @"Software\WinMeter";
    private const string ValueName = "Shortcut";
    private const ModifierKeys Allowed = ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift | ModifierKeys.Windows;

    // Ctrl+Alt+Shift+M. Windows reserves shortcuts with the Win key for itself, apps rarely
    // use all three of Ctrl, Alt and Shift, and AltGr+Shift+M types no character on common
    // layouts (Ctrl+Alt is AltGr), so this one takes no key away from anyone.
    public static Shortcut Default { get; } = new(ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Shift, Key.M);

    public int VirtualKey => KeyInterop.VirtualKeyFromKey(Key);

    /// <summary>
    /// A shortcut that is safe to take from every app. Two modifiers keep it clear of everyday
    /// ones such as Ctrl+C or Alt+F4; Esc and Tab stay with the app in front.
    /// </summary>
    public bool IsUsable =>
        (Modifiers & ~Allowed) == 0
        && CountOf(Modifiers) >= 2
        && (Modifiers & (ModifierKeys.Control | ModifierKeys.Alt | ModifierKeys.Windows)) != 0
        && VirtualKey is > 0 and < 0xFF
        && !IsModifier(Key)
        && Key is not (Key.Escape or Key.Tab or Key.ImeProcessed or Key.DeadCharProcessed or Key.System or Key.None);

    /// <summary>The keys in the order Windows writes them: Win, Ctrl, Alt, Shift, then the key.</summary>
    public IReadOnlyList<string> Parts => With(Modifiers, KeyName(Key));

    public static IReadOnlyList<string> With(ModifierKeys modifiers, string last)
    {
        var parts = new List<string>(5);
        if ((modifiers & ModifierKeys.Windows) != 0)
        {
            parts.Add("Win");
        }

        if ((modifiers & ModifierKeys.Control) != 0)
        {
            parts.Add("Ctrl");
        }

        if ((modifiers & ModifierKeys.Alt) != 0)
        {
            parts.Add("Alt");
        }

        if ((modifiers & ModifierKeys.Shift) != 0)
        {
            parts.Add("Shift");
        }

        parts.Add(last);
        return parts;
    }

    private static int CountOf(ModifierKeys modifiers)
    {
        var count = 0;
        for (var bits = (int)modifiers; bits != 0; bits &= bits - 1)
        {
            count++;
        }

        return count;
    }

    public static bool IsModifier(Key key)
    {
        return key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin;
    }

    public static Shortcut Load()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: false);
            if (key?.GetValue(ValueName) is int packed)
            {
                var saved = new Shortcut((ModifierKeys)((packed >> 16) & 0xFF), KeyInterop.KeyFromVirtualKey(packed & 0xFFFF));
                if (saved.IsUsable)
                {
                    return saved;
                }
            }
        }
        catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
        }

        return Default;
    }

    public void Save()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(KeyPath, writable: true);
            key.SetValue(ValueName, ((int)Modifiers << 16) | VirtualKey, RegistryValueKind.DWord);
        }
        catch (Exception error) when (error is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            // The new shortcut still works until WinMeter restarts.
        }
    }

    public override string ToString()
    {
        return string.Join("+", Parts);
    }

    private static string KeyName(Key key)
    {
        if (key is >= Key.D0 and <= Key.D9)
        {
            return ((char)('0' + (key - Key.D0))).ToString();
        }

        if (key is >= Key.NumPad0 and <= Key.NumPad9)
        {
            return "Num " + (key - Key.NumPad0);
        }

        if (key is >= Key.F1 and <= Key.F24)
        {
            return key.ToString();
        }

        switch (key)
        {
            case Key.Space:
                return "Space";
            case Key.Return:
                return "Enter";
            case Key.Back:
                return "Backspace";
            case Key.Prior:
                return "Page Up";
            case Key.Next:
                return "Page Down";
            case Key.Escape:
                return "Esc";
            case Key.Delete:
                return "Del";
            case Key.Insert:
                return "Ins";
        }

        // Letters and punctuation: what the key types on the current keyboard layout.
        var typed = MapVirtualKey((uint)KeyInterop.VirtualKeyFromKey(key), 2) & 0x7FFF;
        return typed > ' ' ? char.ToUpper((char)typed).ToString() : key.ToString();
    }

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKey(uint code, uint mapType);
}
