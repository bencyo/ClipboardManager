using System.Windows;

namespace ClipboardManager.Views;

/// <summary>
/// Simple input dialog for entering a text value.
/// </summary>
public partial class InputDialog : Window
{
    public string ResultText => InputBox.Text;

    public InputDialog(string title, string prompt, string defaultValue = "", bool multiline = false)
    {
        InitializeComponent();
        Title = title;
        PromptText.Text = prompt;
        InputBox.Text = defaultValue;
        if (multiline)
        {
            Height = 400;
            InputBox.Height = 220;
            InputBox.AcceptsReturn = true;
            InputBox.TextWrapping = TextWrapping.Wrap;
            InputBox.VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto;
        }
        InputBox.SelectAll();
        InputBox.Focus();
    }

    private void Ok_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        InputBox.Text = string.Empty;
        DialogResult = true;
        Close();
    }
}
