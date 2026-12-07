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
    private const string RecordingHint = "Hold two of Ctrl, Alt and Shift, then press a key. Esc cancels.";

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
        if (modifiers == ModifierKeys.None && key == Key.Tab)
        {
            // Let focus move on; leaving the card cancels.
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

        var next = new Shortcut(modifiers, key);
        if (!next.IsUsable)
        {
            return;
        }

        _recording = false;
        _problem = _hotkey.TryChange(next) ? null : "Shortcut unavailable: another app uses " + next + ". Try a different one.";
        Refresh();
        Announce();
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
            else if (_hotkey is { IsAvailable: false })
            {
                ShowStatus("Shortcut unavailable: another app uses " + shortcut + ". Choose another.", warn: true);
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
