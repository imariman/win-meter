using System;

namespace WinMeter.Ui;

/// <summary>
/// What a strip knows about where its taskbar's tray starts, measured by UI
/// Automation queries that run elsewhere and can fail, come back empty, hang,
/// or arrive after the taskbar changed. It decides when to ask and which
/// answers to trust. The inset is the distance from the taskbar's right edge,
/// in physical pixels.
/// </summary>
internal sealed class TrayEdgeCache
{
    // A tray that was found is checked again now and then: the clock's width
    // follows the time it shows.
    public static readonly TimeSpan Fresh = TimeSpan.FromSeconds(30);

    // Failures, empty answers, and the first answer after a change are checked again soon.
    public static readonly TimeSpan Retry = TimeSpan.FromSeconds(5);

    // A query that has not answered by then counts as failed. Its thread may
    // still be stuck in Explorer, so only this many may be out at once.
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    private const int MostOutstanding = 2;

    private DateTime _due = DateTime.MinValue;
    private int _asked;
    private int? _pending;
    private DateTime _pendingSince;
    private int _outstanding;
    private int _empties;
    private bool _settling = true;

    /// <summary>
    /// The inset to use, or null to keep the strip hidden: nothing trustworthy
    /// has been measured yet. Zero means the taskbar has no tray, which two
    /// empty answers in a row must agree on.
    /// </summary>
    public int? Inset { get; private set; }

    /// <summary>Starts a query when one is due; <paramref name="id"/> goes back to <see cref="Complete"/>.</summary>
    public bool TryBegin(DateTime now, out int id)
    {
        id = 0;
        if (_pending != null && now - _pendingSince >= Timeout)
        {
            _pending = null;
            _due = now + Retry;
        }

        if (_pending != null || now < _due || _outstanding >= MostOutstanding)
        {
            return false;
        }

        id = ++_asked;
        _pending = id;
        _pendingSince = now;
        _outstanding++;
        return true;
    }

    /// <summary>
    /// Takes a query's answer: a positive inset, 0 when no tray item was found,
    /// or null when the query failed. Answers to a query that timed out or was
    /// overtaken by <see cref="Forget"/> are dropped. True when
    /// <see cref="Inset"/> changed.
    /// </summary>
    public bool Complete(int id, int? measured, DateTime now)
    {
        _outstanding = Math.Max(0, _outstanding - 1);
        if (id != _pending)
        {
            return false;
        }

        _pending = null;
        var before = Inset;
        if (measured is > 0)
        {
            Inset = measured;
            _empties = 0;
            _due = now + (_settling ? Retry : Fresh);
            _settling = false;
        }
        else if (measured == 0 && ++_empties >= 2)
        {
            // Two empty answers in a row: this taskbar has no tray to avoid.
            Inset = 0;
            _due = now + Fresh;
            _settling = false;
        }
        else
        {
            // A failure, or a first empty answer: right after Explorer starts,
            // or while it moves the tray, the tree can be empty for a moment.
            // Keep the last good inset, or none, and ask again soon.
            _due = now + Retry;
        }

        return Inset != before;
    }

    /// <summary>
    /// The taskbar, its display, or Explorer changed: ask at the next chance,
    /// drop the answer of any query still out, and confirm the first new answer soon.
    /// </summary>
    public void Forget()
    {
        _pending = null;
        _due = DateTime.MinValue;
        _empties = 0;
        _settling = true;
    }
}
