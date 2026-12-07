using System;
using WinMeter.Metrics;

namespace WinMeter.Tray;

/// <summary>
/// Decides when to warn about a machine that stays hot. It fires once after the
/// hottest sensor has read at least <see cref="AlertCelsius"/> for
/// <see cref="Hold"/> in a row, then stays quiet until the reading has stayed
/// below <see cref="ClearCelsius"/> for <see cref="Cooldown"/>.
/// </summary>
internal sealed class HeatAlert
{
    // The Critical mark in LoadLevel.
    public const double AlertCelsius = 90;
    public const double ClearCelsius = 80;
    public static readonly TimeSpan Hold = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);

    // Samples arrive once a second. A longer gap (sleep, a stalled sampler,
    // a clock change) breaks "in a row", so both holds start over.
    private static readonly TimeSpan MaxGap = TimeSpan.FromSeconds(10);

    private DateTime? _last;
    private DateTime? _hotSince;
    private DateTime? _coolSince;
    private bool _armed = true;

    /// <summary>False from a notification until the machine has cooled down.</summary>
    public bool Armed => _armed;

    /// <summary>Feeds one snapshot. Returns true when a notification is due.</summary>
    public bool Observe(Snapshot snapshot, DateTime now)
    {
        var gap = _last.HasValue ? now - _last.Value : TimeSpan.Zero;
        _last = now;
        if (gap < TimeSpan.Zero || gap > MaxGap)
        {
            _hotSince = null;
            _coolSince = null;
        }

        if (!snapshot.TempReady)
        {
            _hotSince = null;
            _coolSince = null;
            return false;
        }

        var celsius = snapshot.TempCelsius;
        if (!_armed)
        {
            if (celsius >= ClearCelsius)
            {
                _coolSince = null;
                return false;
            }

            _coolSince ??= now;
            if (now - _coolSince.Value < Cooldown)
            {
                return false;
            }

            _armed = true;
            _coolSince = null;
        }

        if (celsius < AlertCelsius)
        {
            _hotSince = null;
            return false;
        }

        _hotSince ??= now;
        if (now - _hotSince.Value < Hold)
        {
            return false;
        }

        _armed = false;
        _hotSince = null;
        return true;
    }

    /// <summary>Forgets everything, as if no sample had been seen.</summary>
    public void Reset()
    {
        _last = null;
        _hotSince = null;
        _coolSince = null;
        _armed = true;
    }
}
