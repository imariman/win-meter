using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Input;
using WinMeter.Tray;

namespace WinMeter.Ui;

/// <summary>Shows the keyboard shortcut on the home screen and records a new one.</summary>
public partial class ShortcutCard : UserControl
{
    private const string RecordingHint = "Hold at least two of Ctrl, Alt and Shift, then press a key. Esc cancels, Delete turns the shortcut off.";

    private GlobalHotkey? _hotkey;
    private bool _recording;
    private string? _problem;

    public ShortcutCard()
    {
        InitializeComponent();
        IsVisibleChanged += OnVisibleChanged;
        IsKeyboardFocusWithinChanged += (_, _) =>
        {
            if (_recording && !IsKeyboardFocusWithin)
            {
                StopRecording();
            }
        };
        Refresh();
    }

    internal GlobalHotkey? Hotkey
    {
        get => _hotkey;
        set
        {
            if (_hotkey != null)
            {
                _hotkey.Changed -= OnHotkeyChanged;
            }

            _hotkey = value;
            if (_hotkey != null)
            {
                _hotkey.Changed += OnHotkeyChanged;
            }

            Refresh();
        }
    }

    private void OnHotkeyChanged(object? sender, EventArgs e)
    {
        Refresh();
    }

    private void OnVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (!IsVisible)
        {
            StopRecording();
            return;
        }

        _problem = null;
        _hotkey?.Retry();
        Refresh();
    }

    private void Change_Click(object sender, RoutedEventArgs e)
    {
        if (_recording)
        {
            StopRecording();
            return;
        }

        if (_hotkey == null)
        {
            return;
        }

        _hotkey.Pause();
        _recording = true;
        _problem = null;
        Refresh();
        ChangeButton.Focus();
    }

    private void StopRecording()
    {
        if (!_recording)
        {
            return;
        }

        _recording = false;
        _hotkey?.Resume();
        Refresh();
    }

    private void Card_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_recording || _hotkey == null)
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var modifiers = Keyboard.Modifiers;
        if (key == Key.Tab && (modifiers & ~ModifierKeys.Shift) == 0)
        {
            // Let Tab and Shift+Tab move focus on; leaving the card cancels.
            return;
        }

        e.Handled = true;
        if (Shortcut.IsModifier(key))
        {
            KeyList.ItemsSource = Shortcut.With(modifiers, "…");
            return;
        }

        if (modifiers == ModifierKeys.None && key == Key.Escape)
        {
            StopRecording();
            return;
        }

        var next = modifiers == ModifierKeys.None && key is Key.Delete or Key.Back
            ? Shortcut.Off
            : new Shortcut(modifiers, key);
        if (!next.IsOff)
        {
            var refusal = Refusal(next);
            if (refusal != null)
            {
                // Keep recording, and say why these keys cannot be used.
                KeyList.ItemsSource = Shortcut.With(Keyboard.Modifiers, "…");
                ShowStatus(refusal, warn: true);
                Announce();
                return;
            }
        }

        _recording = false;
        var problem = _hotkey.TryChange(next);
        _problem = problem == HotkeyProblem.None ? null : Describe(problem, next, _hotkey.Error);
        Refresh();
        Announce();
    }

    private static string? Refusal(Shortcut next)
    {
        return next.Check() switch
        {
            ShortcutVerdict.Usable => null,
            ShortcutVerdict.WindowsKey => "Windows keeps shortcuts with the Windows key for itself. Try another.",
            ShortcutVerdict.TypesCharacter => next + " types a character on your keyboard. Try another.",
            _ => RecordingHint
        };
    }

    private static string Describe(HotkeyProblem problem, Shortcut shortcut, int error)
    {
        return problem switch
        {
            HotkeyProblem.Taken => "Shortcut unavailable: another app uses " + shortcut + ". Choose another.",
            HotkeyProblem.TypesCharacter => "Shortcut unavailable: " + shortcut + " types a character on your keyboard. Choose another.",
            _ => "Shortcut unavailable: Windows refused " + shortcut + (error != 0 ? " (error " + error + ")" : string.Empty) + ". Choose another."
        };
    }

    private void Card_PreviewKeyUp(object sender, KeyEventArgs e)
    {
        if (!_recording)
        {
            return;
        }

        // Released modifiers drop out of the keys shown. Handling Alt here also keeps
        // Windows from opening the window menu when it is let go on its own.
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Shortcut.IsModifier(key))
        {
            e.Handled = true;
            KeyList.ItemsSource = Shortcut.With(Keyboard.Modifiers, "…");
        }
    }

    private void Refresh()
    {
        if (_recording)
        {
            KeyList.ItemsSource = Shortcut.With(Keyboard.Modifiers, "…");
            ChangeButton.Content = "Cancel";
            ShowStatus(RecordingHint, warn: false);
        }
        else
        {
            var shortcut = _hotkey?.Shortcut ?? Shortcut.Default;
            KeyList.ItemsSource = shortcut.Parts;
            ChangeButton.Content = "Change";
            if (_problem != null)
            {
                ShowStatus(_problem, warn: true);
            }
            else if (_hotkey is { Problem: not HotkeyProblem.None })
            {
                ShowStatus(Describe(_hotkey.Problem, shortcut, _hotkey.Error), warn: true);
            }
            else if (shortcut.IsOff)
            {
                ShowStatus("Turned off. Choose Change to set a shortcut.", warn: false);
            }
            else
            {
                ShowStatus("Opens and closes WinMeter from any app.", warn: false);
            }
        }

        AutomationProperties.SetName(ChangeButton, _recording ? "Cancel changing the shortcut" : "Change the keyboard shortcut");
        AutomationProperties.SetName(this, "Keyboard shortcut " + (_hotkey?.Shortcut ?? Shortcut.Default));
    }

    private void ShowStatus(string text, bool warn)
    {
        StatusText.Text = text;
        StatusText.SetResourceReference(TextBlock.ForegroundProperty, warn ? "WarningBrush" : "TextMutedBrush");
    }

    private void Announce()
    {
        var peer = UIElementAutomationPeer.FromElement(StatusText) ?? UIElementAutomationPeer.CreatePeerForElement(StatusText);
        peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
    }
}
