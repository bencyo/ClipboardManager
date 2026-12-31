using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using ClipboardManager.Models;
using ClipboardManager.Services;
using Button = System.Windows.Controls.Button;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using ListBox = System.Windows.Controls.ListBox;
using TextBox = System.Windows.Controls.TextBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipboardManager.Views;

public sealed class ComposeWindow : Window
{
    private sealed record Row(ClipEntry Clip)
    {
        public override string ToString() => Clip.Description ?? (Clip.IsPassword ? LocalizationManager.Instance["Common_ProtectedContent"] : Clip.TextContent?[..Math.Min(60, Clip.TextContent.Length)]) ?? Clip.ContentType.ToString();
    }
    private readonly ObservableCollection<Row> _rows;
    private readonly CheckBox _plain = new() { Content = LocalizationManager.Instance["Compose_SingleText"], Margin = new Thickness(0, 8, 0, 8) };
    private readonly ComboBox _separator;
    private readonly TextBox _custom = new() { Width = 140, Margin = new Thickness(8, 0, 0, 0) };
    private readonly CheckBox _queue = new() { Content = LocalizationManager.Instance["Compose_OneAtATime"], Margin = new Thickness(0, 4, 0, 8) };
    private readonly TextBox _preview = new() { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    public IReadOnlyList<ClipEntry> OrderedClips => _rows.Select(r => r.Clip).ToArray();
    public bool PlainText => _plain.IsChecked == true;
    public bool OneAtATime => _queue.IsChecked == true;
    public string Separator => _separator.SelectedIndex switch { 1 => ", ", 2 => "\t", 3 => _custom.Text, _ => Environment.NewLine };

    public ComposeWindow(IEnumerable<ClipEntry> clips)
    {
        Title = LocalizationManager.Instance["Compose_Title"]; Width = 660; Height = 560; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "WindowBackground"); SetResourceReference(ForegroundProperty, "TextPrimary");
        _separator = new ComboBox
        {
            ItemsSource = new[]
            {
                LocalizationManager.Instance["Compose_SepNewLine"],
                LocalizationManager.Instance["Compose_SepComma"],
                LocalizationManager.Instance["Compose_SepTab"],
                LocalizationManager.Instance["Compose_SepCustom"]
            },
            SelectedIndex = 0,
            Width = 150
        };
        _rows = new(clips.Select(c => new Row(c)));
        var panel = new DockPanel { Margin = new Thickness(16) };
        var controls = new StackPanel(); DockPanel.SetDock(controls, Dock.Top);
        controls.Children.Add(new TextBlock { Text = LocalizationManager.Instance["Compose_Help"] });
        var list = new ListBox { ItemsSource = _rows, Height = 130, Margin = new Thickness(0, 8, 0, 4) };
        controls.Children.Add(list);
        var reorder = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
        foreach (var direction in new[] { -1, 1 })
        {
            var delta = direction;
            var button = new Button { Content = delta < 0 ? LocalizationManager.Instance["Compose_MoveUp"] : LocalizationManager.Instance["Compose_MoveDown"], Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 0, 6, 0) };
            button.Click += (_, _) => { var index = list.SelectedIndex; if (index < 0 || index + delta < 0 || index + delta >= _rows.Count) return; _rows.Move(index, index + delta); list.SelectedIndex = index + delta; Preview(); };
            reorder.Children.Add(button);
        }
        controls.Children.Add(reorder);
        _plain.IsEnabled = _rows.All(r => r.Clip.ContentType != ClipContentType.Image && r.Clip.TextContent != null);
        _plain.IsChecked = _plain.IsEnabled;
        _plain.Checked += (_, _) => Preview(); _plain.Unchecked += (_, _) => Preview(); controls.Children.Add(_plain);
        _queue.Checked += (_, _) => Preview(); _queue.Unchecked += (_, _) => Preview(); controls.Children.Add(_queue);
        var separatorRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        separatorRow.Children.Add(new TextBlock { Text = LocalizationManager.Instance["Compose_Separator"], Margin = new Thickness(0, 4, 8, 0) }); separatorRow.Children.Add(_separator); separatorRow.Children.Add(_custom);
        _separator.SelectionChanged += (_, _) => Preview(); _custom.TextChanged += (_, _) => Preview(); controls.Children.Add(separatorRow);
        controls.Children.Add(new TextBlock { Text = LocalizationManager.Instance["Compose_OriginalFormatsNote"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
        panel.Children.Add(controls);
        var paste = new Button { Content = LocalizationManager.Instance["Compose_Paste"], Padding = new Thickness(18, 8, 18, 8), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        paste.Click += (_, _) => DialogResult = true; DockPanel.SetDock(paste, Dock.Bottom); panel.Children.Add(paste);
        panel.Children.Add(_preview); Content = panel; Preview();
    }
    private void Preview()
    {
        _separator.IsEnabled = _custom.IsEnabled = PlainText && !OneAtATime;
        _preview.Text = PlainText ? string.Join(Separator, _rows.Select(r => r.Clip.IsPassword ? $"[{LocalizationManager.Instance["Common_ProtectedContent"]}]" : r.Clip.TextContent))
            : string.Join(Environment.NewLine, _rows.Select((r, index) => $"{index + 1}. {r}"));
    }
}
