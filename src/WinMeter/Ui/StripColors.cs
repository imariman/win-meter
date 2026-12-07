using System.Collections.Generic;

namespace WinMeter.Ui;

// Colors of the taskbar strip, as 0xRRGGBB. The background matches the opaque
// Windows 11 taskbar. Every text color keeps at least 4.5:1 contrast (WCAG AA)
// on the background and on the hover fill; the tests check this. The reading
// whose detail is open is marked with a bar in its own label color, so no fill
// sits behind selected text. Dark keeps the dashboard accents; light uses
// deeper tones of the same hues.
internal sealed class StripColors
{
    public static readonly StripColors Dark = new()
    {
        Background = 0x1C1C1C,
        Hover = 0x333333,
        Text = 0xF8FAFC,
        Muted = 0xC1C2C4,
        High = 0xFBBF24,
        Critical = 0xF87171,
        Cpu = 0x60A5FA,
        Memory = 0x4ADE80,
        Gpu = 0xF472B6,
        Disk = 0x2DD4BF,
        Network = 0xA78BFA,
        Battery = 0xFB923C,
        Temperature = 0xFB7185
    };

    public static readonly StripColors Light = new()
    {
        Background = 0xEEEEEE,
        Hover = 0xDDDDDD,
        Text = 0x1B1B1B,
        Muted = 0x4D4D4D,
        High = 0x8F5200,
        Critical = 0xA11A1A,
        Cpu = 0x1D4ED8,
        Memory = 0x166534,
        Gpu = 0xB01657,
        Disk = 0x0D6B64,
        Network = 0x6D28D9,
        Battery = 0x9A3412,
        Temperature = 0xBE123C
    };

    public uint Background { get; init; }

    public uint Hover { get; init; }

    public uint Text { get; init; }

    // Quieter text, for the names of the rows in the strip's tooltips. It keeps
    // 7:1 on the background, which the tests check.
    public uint Muted { get; init; }

    public uint High { get; init; }

    public uint Critical { get; init; }

    public uint Cpu { get; init; }

    public uint Memory { get; init; }

    public uint Gpu { get; init; }

    public uint Disk { get; init; }

    public uint Network { get; init; }

    public uint Battery { get; init; }

    public uint Temperature { get; init; }

    // Every color drawn as text on the background or the hover fill. The
    // label colors also draw the selection bar.
    public IReadOnlyList<(string Name, uint Color)> TextColors =>
    [
        (nameof(Text), Text),
        (nameof(Muted), Muted),
        (nameof(High), High),
        (nameof(Critical), Critical),
        (nameof(Cpu), Cpu),
        (nameof(Memory), Memory),
        (nameof(Gpu), Gpu),
        (nameof(Disk), Disk),
        (nameof(Network), Network),
        (nameof(Battery), Battery),
        (nameof(Temperature), Temperature)
    ];
}
