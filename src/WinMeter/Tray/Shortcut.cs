using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Input;
using Microsoft.Win32;

namespace WinMeter.Tray;

/// <summary>
/// A key and the modifiers held with it, or <see cref="Off"/>. WPF's <see cref="ModifierKeys"/> values
/// (Alt 1, Control 2, Shift 4, Windows 8) are the ones RegisterHotKey takes. The rules are in <see cref="ShortcutRules"/>.
/// </summary>
internal readonly record struct Shortcut(ModifierKeys Modifiers, Key Key)
{
    private const string KeyPath = @"Software\WinMeter";
    private const string ValueName = "Shortcut";

    // Ctrl+Alt+Shift+M. Windows reserves shortcuts with the Win key for itself, apps rarely
    // use all three of Ctrl, Alt and Shift, and AltGr+Shift+M types no character on common
    // layouts (Ctrl+Alt is AltGr). Registration still checks the user's own layouts.
    public static Shortcut Default { get; } = FromPacked(ShortcutRules.Default);

    /// <summary>No shortcut: the user turned it off.</summary>
    public static Shortcut Off { get; } = default;

    public bool IsOff => Key == Key.None;

    public int VirtualKey => IsOff ? 0 : KeyInterop.VirtualKeyFromKey(Key);

    public int Packed => IsOff ? ShortcutRules.Off : ShortcutRules.Pack((int)Modifiers, VirtualKey);

    /// <summary>The keys in the order Windows writes them: Ctrl, Alt, Shift, then the key.</summary>
    public IReadOnlyList<string> Parts => IsOff ? new[] { "Off" } : With(Modifiers, KeyName(Key));

    public static Shortcut FromPacked(int packed)
    {
        if (packed == ShortcutRules.Off)
        {
            return Off;
        }

        var (modifiers, virtualKey) = ShortcutRules.Unpack(packed);
        return new Shortcut((ModifierKeys)modifiers, KeyInterop.KeyFromVirtualKey(virtualKey));
    }

    public ShortcutVerdict Check()
    {
        return ShortcutRules.Check((int)Modifiers, VirtualKey, KeyboardLayouts.TypesText);
    }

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

    public static bool IsModifier(Key key)
    {
        return key != Key.None && ShortcutRules.IsModifierKey(KeyInterop.VirtualKeyFromKey(key));
    }

    public static Shortcut Load()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: false);
            if (key?.GetValue(ValueName) is int packed)
            {
                var saved = FromPacked(packed);

                // A shortcut that now types a character, on a layout added since, is kept and reported, not swapped.
                if (saved.IsOff || saved.Check() is ShortcutVerdict.Usable or ShortcutVerdict.TypesCharacter)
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
            key.SetValue(ValueName, Packed, RegistryValueKind.DWord);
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
            case Key.Delete:
                return "Del";
            case Key.Insert:
                return "Ins";
        }

        // Letters and punctuation: what the key types on the active layout, upper-cased the way that
        // layout's language does it (the Turkish i key is İ, not I).
        var typed = KeyboardLayouts.CharacterOf(KeyInterop.VirtualKeyFromKey(key), out var language);
        return typed > ' ' ? char.ToUpper(typed, language).ToString() : key.ToString();
    }
}

/// <summary>The user's keyboard layouts, for what a key types.</summary>
internal static class KeyboardLayouts
{
    /// <summary>Whether <paramref name="virtualKey"/> with these modifiers types a character, or starts one, on any installed layout.</summary>
    public static bool TypesText(int modifiers, int virtualKey)
    {
        var count = GetKeyboardLayoutList(0, null);
        if (count <= 0)
        {
            return false;
        }

        var layouts = new IntPtr[count];
        count = GetKeyboardLayoutList(count, layouts);
        var state = new byte[256];
        if ((modifiers & ShortcutRules.Shift) != 0)
        {
            state[0x10] = state[0xA0] = 0x80;
        }

        if ((modifiers & ShortcutRules.Control) != 0)
        {
            state[0x11] = state[0xA2] = 0x80;
        }

        if ((modifiers & ShortcutRules.Alt) != 0)
        {
            // Right Alt, which is AltGr on the layouts that have one.
            state[0x12] = state[0xA5] = 0x80;
        }

        var buffer = new StringBuilder(8);
        for (var i = 0; i < count; i++)
        {
            var scanCode = MapVirtualKeyEx((uint)virtualKey, 0, layouts[i]);

            // Flag 4 leaves the keyboard's dead-key state alone, so asking does not change what the user types next.
            var result = ToUnicodeEx((uint)virtualKey, scanCode, state, buffer, buffer.Capacity, 4, layouts[i]);
            if (result < 0)
            {
                return true;
            }

            for (var j = 0; j < result && j < buffer.Length; j++)
            {
                if (!char.IsControl(buffer[j]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>The character the key types on its own on the active layout, and that layout's culture.</summary>
    public static char CharacterOf(int virtualKey, out CultureInfo language)
    {
        var layout = GetKeyboardLayout(0);
        language = CultureInfo.CurrentCulture;
        try
        {
            language = CultureInfo.GetCultureInfo((int)(layout.ToInt64() & 0xFFFF));
        }
        catch (CultureNotFoundException)
        {
        }

        // MAPVK_VK_TO_CHAR. The high bit marks a dead key.
        return (char)(MapVirtualKeyEx((uint)virtualKey, 2, layout) & 0x7FFF);
    }

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int count, [Out] IntPtr[]? layouts);

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint thread);

    // The W form: the A form turns ş into s and ğ into g through the ANSI code page.
    [DllImport("user32.dll", EntryPoint = "MapVirtualKeyExW", CharSet = CharSet.Unicode)]
    private static extern uint MapVirtualKeyEx(uint code, uint mapType, IntPtr layout);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint virtualKey, uint scanCode, byte[] keyState, [Out] StringBuilder buffer, int size, uint flags, IntPtr layout);
}
