using System;

namespace WinMeter.Tray;

/// <summary>Why a key combination cannot be the shortcut.</summary>
internal enum ShortcutVerdict
{
    Usable,

    /// <summary>Fewer than two of Ctrl, Alt and Shift, so it would take an everyday key such as Ctrl+C or Alt+F4.</summary>
    TooFewModifiers,

    /// <summary>Holds the Windows key, which Windows reserves for its own shortcuts, or a bit that is not Ctrl, Alt or Shift.</summary>
    WindowsKey,

    /// <summary>A modifier on its own, Esc, Tab, or no key at all.</summary>
    ReservedKey,

    /// <summary>Ctrl+Alt is AltGr on many layouts, and this combination types a character there.</summary>
    TypesCharacter
}

/// <summary>
/// What may be registered as the shortcut, on the plain values RegisterHotKey takes: modifier bits
/// (MOD_ALT 1, MOD_CONTROL 2, MOD_SHIFT 4, MOD_WIN 8) and a virtual-key code. No WPF or Win32 here, so it is unit tested.
/// </summary>
internal static class ShortcutRules
{
    public const int Alt = 0x1;
    public const int Control = 0x2;
    public const int Shift = 0x4;
    public const int Windows = 0x8;

    /// <summary>The stored value that means the shortcut is turned off.</summary>
    public const int Off = 0;

    /// <summary>Ctrl+Alt+Shift+M.</summary>
    public static readonly int Default = Pack(Control | Alt | Shift, 0x4D);

    public static int Pack(int modifiers, int virtualKey)
    {
        return ((modifiers & 0xFF) << 16) | (virtualKey & 0xFFFF);
    }

    public static (int Modifiers, int VirtualKey) Unpack(int packed)
    {
        return ((packed >> 16) & 0xFF, packed & 0xFFFF);
    }

    /// <param name="typesText">
    /// Whether the key types a character with these modifiers held, on any keyboard layout the user has.
    /// Asked only when both Ctrl and Alt are held.
    /// </param>
    public static ShortcutVerdict Check(int modifiers, int virtualKey, Func<int, int, bool> typesText)
    {
        if ((modifiers & Windows) != 0 || (modifiers & ~(Alt | Control | Shift)) != 0)
        {
            return ShortcutVerdict.WindowsKey;
        }

        if (CountOf(modifiers) < 2)
        {
            return ShortcutVerdict.TooFewModifiers;
        }

        if (IsReservedKey(virtualKey))
        {
            return ShortcutVerdict.ReservedKey;
        }

        if ((modifiers & (Control | Alt)) == (Control | Alt) && typesText(modifiers, virtualKey))
        {
            return ShortcutVerdict.TypesCharacter;
        }

        return ShortcutVerdict.Usable;
    }

    public static bool IsModifierKey(int virtualKey)
    {
        // Shift, Ctrl, Alt, their left and right forms, and the two Windows keys.
        return virtualKey is 0x10 or 0x11 or 0x12 or >= 0xA0 and <= 0xA5 or 0x5B or 0x5C;
    }

    private static bool IsReservedKey(int virtualKey)
    {
        // Esc and Tab stay with the app in front; 0xE5 and 0xE7 are IME and injected-text stand-ins, not keys.
        return virtualKey is <= 0 or >= 0xFF or 0x1B or 0x09 or 0xE5 or 0xE7 || IsModifierKey(virtualKey);
    }

    private static int CountOf(int modifiers)
    {
        var count = 0;
        for (var bits = modifiers; bits != 0; bits &= bits - 1)
        {
            count++;
        }

        return count;
    }
}
