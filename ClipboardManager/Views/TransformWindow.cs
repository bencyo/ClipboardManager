using System.Windows;
using System.Windows.Controls;
using ClipboardManager.Models;
using ClipboardManager.Services;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBox = System.Windows.Controls.TextBox;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipboardManager.Views;

public sealed class TransformWindow : Window
{
    private sealed record Choice(TextTransformService.TransformType Type)
    { public override string ToString() => TextTransformService.GetDisplayName(Type); }
    public string Result { get; private set; } = "";
    public TransformWindow(ClipEntry clip)
    {
        Title = LocalizationManager.Instance["Transform_Title"]; Width = 650; Height = 480; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "WindowBackground"); SetResourceReference(ForegroundProperty, "TextPrimary");
        var panel = new DockPanel { Margin = new Thickness(16) };
        var steps = new List<TextTransformService.TransformType>();
        var stepsLabel = new TextBlock { Text = LocalizationManager.Instance["Transform_PreviewChosen"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
        DockPanel.SetDock(stepsLabel, Dock.Top); panel.Children.Add(stepsLabel);
        var choices = new ComboBox { ItemsSource = Enum.GetValues<TextTransformService.TransformType>().Select(t => new Choice(t)).ToArray(), SelectedIndex = 0, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(choices, Dock.Top); panel.Children.Add(choices);
        var controls = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        var append = new Button { Content = LocalizationManager.Instance["Transform_AddStep"], Padding = new Thickness(8, 4, 8, 4) };
        var clear = new Button { Content = LocalizationManager.Instance["Transform_ClearSteps"], Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(8, 0, 0, 0) };
        controls.Children.Add(append); controls.Children.Add(clear); DockPanel.SetDock(controls, Dock.Top); panel.Children.Add(controls);
        var preview = new TextBox { IsReadOnly = true, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        var paste = new Button { Content = LocalizationManager.Instance["Transform_PasteResult"], HorizontalAlignment = HorizontalAlignment.Right, Padding = new Thickness(16, 8, 16, 8), Margin = new Thickness(0, 12, 0, 0) };
        paste.Click += (_, _) => DialogResult = true; DockPanel.SetDock(paste, Dock.Bottom); panel.Children.Add(paste); panel.Children.Add(preview);
        void Update()
        {
            try
            {
                var text = clip.TextContent ?? "";
                foreach (var step in steps) text = TextTransformService.Transform(text, step);
                Result = TextTransformService.Transform(text, ((Choice)choices.SelectedItem).Type);
                stepsLabel.Text = steps.Count == 0 ? LocalizationManager.Instance["Transform_PreviewChosen"] : string.Join(" → ", steps.Select(TextTransformService.GetDisplayName));
                preview.Text = clip.IsPassword ? $"[{LocalizationManager.Instance["Common_ProtectedContentTransformReady"]}]" : Result; paste.IsEnabled = true;
                append.IsEnabled = true;
            }
            catch (Exception ex) { preview.Text = LocalizationManager.Instance.Format("Transform_ApplyError", ex.Message); paste.IsEnabled = append.IsEnabled = false; }
        }
        append.Click += (_, _) => { steps.Add(((Choice)choices.SelectedItem).Type); choices.SelectedIndex = 0; Update(); };
        clear.Click += (_, _) => { steps.Clear(); choices.SelectedIndex = 0; Update(); };
        choices.SelectionChanged += (_, _) => Update(); Content = panel; Update();
    }
}
