using WinMeter.Tray;

namespace WinMeter.Tests;

public class ShortcutRulesTests
{
    private const int Ctrl = ShortcutRules.Control;
    private const int Alt = ShortcutRules.Alt;
    private const int Shift = ShortcutRules.Shift;
    private const int Win = ShortcutRules.Windows;

    private const int KeyM = 0x4D;
    private const int KeyQ = 0x51;
    private const int KeyC = 0x43;
    private const int Digit7 = 0x37;
    private const int F4 = 0x73;
    private const int F5 = 0x74;

    // What a Turkish Q layout types with Ctrl+Alt (AltGr) held: Q is @ and 7 is {. M types nothing.
    private static bool TurkishQ(int modifiers, int virtualKey) => virtualKey is KeyQ or Digit7;

    private static bool NothingTyped(int modifiers, int virtualKey) => false;

    [Fact]
    public void DefaultIsCtrlAltShiftM()
    {
        Assert.Equal((Ctrl | Alt | Shift, KeyM), ShortcutRules.Unpack(ShortcutRules.Default));
        Assert.Equal(ShortcutVerdict.Usable, ShortcutRules.Check(Ctrl | Alt | Shift, KeyM, TurkishQ));
    }

    [Theory]
    [InlineData(Ctrl | Alt | Shift, KeyM)]
    [InlineData(Ctrl | Shift, F5)]
    [InlineData(Alt | Shift, 0xBA)]
    [InlineData(Ctrl | Alt, 0xFE)]
    public void PackAndUnpackRoundTrip(int modifiers, int virtualKey)
    {
        var packed = ShortcutRules.Pack(modifiers, virtualKey);

        Assert.NotEqual(ShortcutRules.Off, packed);
        Assert.Equal((modifiers, virtualKey), ShortcutRules.Unpack(packed));
    }

    [Fact]
    public void PackKeepsTheRegistryLayout()
    {
        // Saved before this file existed as (modifiers << 16) | virtual key; 458827 is Ctrl+Alt+Shift+K.
        Assert.Equal(458827, ShortcutRules.Pack(Ctrl | Alt | Shift, 0x4B));
        Assert.Equal((0, 0), ShortcutRules.Unpack(ShortcutRules.Off));
    }

    [Theory]
    [InlineData(Ctrl, KeyC)]
    [InlineData(Alt, F4)]
    [InlineData(Shift, KeyM)]
    [InlineData(0, KeyM)]
    public void OneModifierIsNotEnough(int modifiers, int virtualKey)
    {
        Assert.Equal(ShortcutVerdict.TooFewModifiers, ShortcutRules.Check(modifiers, virtualKey, NothingTyped));
    }

    [Theory]
    [InlineData(Win | Shift, 0x53)]
    [InlineData(Win | Alt, KeyM)]
    [InlineData(Win | Ctrl | Alt | Shift, KeyM)]
    public void TheWindowsKeyIsLeftToWindows(int modifiers, int virtualKey)
    {
        Assert.Equal(ShortcutVerdict.WindowsKey, ShortcutRules.Check(modifiers, virtualKey, NothingTyped));
    }

    [Theory]
    [InlineData(0x1B)] // Esc
    [InlineData(0x09)] // Tab
    [InlineData(0x10)] // Shift
    [InlineData(0xA2)] // Left Ctrl
    [InlineData(0xA5)] // Right Alt
    [InlineData(0x5B)] // Left Windows
    [InlineData(0xE5)] // IME processed
    [InlineData(0)]
    [InlineData(0x100)]
    public void SomeKeysAreNeverTheShortcut(int virtualKey)
    {
        Assert.Equal(ShortcutVerdict.ReservedKey, ShortcutRules.Check(Ctrl | Shift, virtualKey, NothingTyped));
    }

    [Theory]
    [InlineData(Ctrl | Alt, KeyQ)]
    [InlineData(Ctrl | Alt, Digit7)]
    [InlineData(Ctrl | Alt | Shift, KeyQ)]
    public void AltGrCharactersAreNotTaken(int modifiers, int virtualKey)
    {
        Assert.Equal(ShortcutVerdict.TypesCharacter, ShortcutRules.Check(modifiers, virtualKey, TurkishQ));
    }

    [Theory]
    [InlineData(Ctrl | Alt, F5)]
    [InlineData(Ctrl | Alt, KeyM)]
    public void CtrlAltIsFineWhenNothingIsTyped(int modifiers, int virtualKey)
    {
        Assert.Equal(ShortcutVerdict.Usable, ShortcutRules.Check(modifiers, virtualKey, TurkishQ));
    }

    [Theory]
    [InlineData(Ctrl | Shift, KeyQ)]
    [InlineData(Alt | Shift, KeyQ)]
    public void TheLayoutIsAskedOnlyWhenCtrlAndAltAreHeld(int modifiers, int virtualKey)
    {
        var asked = false;

        var verdict = ShortcutRules.Check(modifiers, virtualKey, (_, _) => asked = true);

        Assert.Equal(ShortcutVerdict.Usable, verdict);
        Assert.False(asked);
    }
}
