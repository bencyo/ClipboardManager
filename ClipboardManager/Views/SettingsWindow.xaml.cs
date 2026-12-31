using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using ClipboardManager.ViewModels;
using ClipboardManager.Services;
using System.Windows.Controls;
using System.Windows.Media;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace ClipboardManager.Views;

/// <summary>
/// Settings window code-behind.
/// </summary>
public partial class SettingsWindow : Window
{
    private SettingsViewModel ViewModel => (SettingsViewModel)DataContext;

    public SettingsWindow(SettingsViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        if (HasErrors(this)) { ViewModel.StatusMessage = LocalizationManager.Instance["Settings_FixErrorsPrompt"]; return; }
        ViewModel.SaveCommand.Execute(null);
    }
    private static bool HasErrors(DependencyObject parent)
    {
        if (Validation.GetHasError(parent)) return true;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            if (HasErrors(VisualTreeHelper.GetChild(parent, i))) return true;
        return false;
    }
    private void Rules_Click(object sender, RoutedEventArgs e) => new CaptureRulesWindow(ViewModel.Rules) { Owner = this }.ShowDialog();

    // ─── Open Data Folder ────────────────────────────────────────────

    private void OpenDataFolder_Click(object sender, RoutedEventArgs e)
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var folder = System.IO.Path.Combine(appData, "ClipboardManager");
        System.IO.Directory.CreateDirectory(folder);
        Process.Start("explorer.exe", folder);
    }

    // ─── Hotkey Capture ──────────────────────────────────────────────

    private void HotkeyBox_GotFocus(object sender, RoutedEventArgs e)
    {
        HotkeyBox.Text = LocalizationManager.Instance["Settings_HotkeyPressPrompt"];
    }

    private void HotkeyBox_LostFocus(object sender, RoutedEventArgs e)
    {
        // Restore the current value if nothing was captured
        if (HotkeyBox.Text == LocalizationManager.Instance["Settings_HotkeyPressPrompt"])
        {
            HotkeyBox.Text = ViewModel.ShowPopupHotkey;
        }
    }

    private void HotkeyBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;

        // Get the actual key (handle system keys like Alt)
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // Ignore modifier-only presses
        if (key == Key.LeftCtrl || key == Key.RightCtrl ||
            key == Key.LeftShift || key == Key.RightShift ||
            key == Key.LeftAlt || key == Key.RightAlt ||
            key == Key.LWin || key == Key.RWin)
        {
            return;
        }

        // Build the hotkey string
        var parts = new System.Collections.Generic.List<string>();

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
            parts.Add("Ctrl");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt))
            parts.Add("Alt");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            parts.Add("Shift");
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows))
            parts.Add("Win");

        // We need at least one modifier for a global hotkey
        if (parts.Count == 0)
        {
            HotkeyBox.Text = LocalizationManager.Instance["Settings_HotkeyModifierRequired"];
            return;
        }

        // Convert the key to a readable name
        var keyName = KeyToString(key);
        if (string.IsNullOrEmpty(keyName))
            return;

        parts.Add(keyName);

        var hotkeyString = string.Join("+", parts);
        ViewModel.ShowPopupHotkey = hotkeyString;
        HotkeyBox.Text = hotkeyString;

        // Move focus away so the user sees the result
        FocusManager.SetFocusedElement(this, null);
        Keyboard.ClearFocus();
    }

    private static string KeyToString(Key key)
    {
        return key switch
        {
            >= Key.A and <= Key.Z => key.ToString(),
            >= Key.D0 and <= Key.D9 => key.ToString()[1..], // "D0" -> "0"
            >= Key.NumPad0 and <= Key.NumPad9 => "Numpad" + ((int)key - (int)Key.NumPad0),
            >= Key.F1 and <= Key.F12 => key.ToString(),
            Key.Space => "Space",
            Key.Enter or Key.Return => "Enter",
            Key.Tab => "Tab",
            Key.Escape => "Escape",
            Key.Back => "Backspace",
            Key.Delete => "Delete",
            Key.Insert => "Insert",
            Key.Home => "Home",
            Key.End => "End",
            Key.PageUp => "PageUp",
            Key.PageDown => "PageDown",
            Key.Left => "Left",
            Key.Right => "Right",
            Key.Up => "Up",
            Key.Down => "Down",
            Key.OemTilde => "~",
            Key.OemMinus => "-",
            Key.OemPlus => "=",
            Key.OemOpenBrackets => "[",
            Key.OemCloseBrackets => "]",
            Key.OemPipe => "\\",
            Key.OemSemicolon => ";",
            Key.OemQuotes => "'",
            Key.OemComma => ",",
            Key.OemPeriod => ".",
            Key.OemQuestion => "/",
            _ => string.Empty
        };
    }
}
