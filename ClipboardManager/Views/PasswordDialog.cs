using System.Windows;
using System.Windows.Controls;
using ClipboardManager.Services;
using PasswordBox = System.Windows.Controls.PasswordBox;

namespace ClipboardManager.Views;

public static class PasswordDialog
{
    public static string? Ask(string title, bool confirm)
    {
        var window = new Window { Title = title, Width = 420, SizeToContent = SizeToContent.Height,
            WindowStartupLocation = WindowStartupLocation.CenterScreen, ResizeMode = ResizeMode.NoResize };
        window.SetResourceReference(Window.BackgroundProperty, "WindowBackground"); window.SetResourceReference(Window.ForegroundProperty, "TextPrimary");
        var panel = new StackPanel { Margin = new Thickness(20) };
        panel.Children.Add(new TextBlock { Text = confirm ? LocalizationManager.Instance["Password_HelpConfirm"] : LocalizationManager.Instance["Password_HelpExport"], TextWrapping = TextWrapping.Wrap });
        var password = new PasswordBox { Margin = new Thickness(0, 12, 0, 8) };
        var repeated = new PasswordBox { Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.Add(password);
        if (confirm) { panel.Children.Add(new TextBlock { Text = LocalizationManager.Instance["Password_Repeat"] }); panel.Children.Add(repeated); }
        var error = new TextBlock { TextWrapping = TextWrapping.Wrap };
        panel.Children.Add(error);
        var button = new System.Windows.Controls.Button { Content = LocalizationManager.Instance["Btn_Continue"], Margin = new Thickness(0, 12, 0, 0), IsDefault = true };
        button.Click += (_, _) =>
        {
            if (confirm && (password.Password.Length < 12 || password.Password != repeated.Password))
            { error.Text = LocalizationManager.Instance["Password_ErrorMismatch"]; return; }
            if (password.Password.Length == 0) return;
            window.DialogResult = true;
        };
        panel.Children.Add(button); window.Content = panel;
        window.Loaded += (_, _) => password.Focus();
        return window.ShowDialog() == true ? password.Password : null;
    }
}
