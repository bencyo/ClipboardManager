using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using ClipboardManager.Models;
using ClipboardManager.Services;
using Button = System.Windows.Controls.Button;
using DataGrid = System.Windows.Controls.DataGrid;
using Binding = System.Windows.Data.Binding;
using HorizontalAlignment = System.Windows.HorizontalAlignment;

namespace ClipboardManager.Views;

public sealed class CaptureRulesWindow : Window
{
    public CaptureRulesWindow(ObservableCollection<CaptureRule> destination)
    {
        Title = LocalizationManager.Instance["Rules_Title"]; Width = 1000; Height = 440; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "WindowBackground"); SetResourceReference(ForegroundProperty, "TextPrimary");
        var rules = new ObservableCollection<CaptureRule>(SettingsService.Clone(new AppSettings { CaptureRules = destination.ToList() }).CaptureRules);
        var panel = new DockPanel { Margin = new Thickness(16) };
        var help = new TextBlock { Text = LocalizationManager.Instance["Rules_Help"], TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        DockPanel.SetDock(help, Dock.Top); panel.Children.Add(help);
        var grid = new DataGrid { ItemsSource = rules, AutoGenerateColumns = false, CanUserAddRows = true, CanUserDeleteRows = true, CanUserSortColumns = false };
        grid.Columns.Add(new DataGridTextColumn { Header = LocalizationManager.Instance["Rules_ColApplication"], Binding = new Binding("Application"), Width = 170 });
        grid.Columns.Add(new DataGridComboBoxColumn { Header = LocalizationManager.Instance["Rules_ColType"], ItemsSource = new ClipContentType?[] { null, ClipContentType.Text, ClipContentType.Html, ClipContentType.Image, ClipContentType.File }, SelectedItemBinding = new Binding("ContentType"), Width = 90 });
        grid.Columns.Add(new DataGridCheckBoxColumn { Header = LocalizationManager.Instance["Rules_ColExclude"], Binding = new Binding("Exclude"), Width = 60 });
        grid.Columns.Add(new DataGridTextColumn { Header = LocalizationManager.Instance["Rules_ColGroup"], Binding = new Binding("Group"), Width = 150 });
        grid.Columns.Add(new DataGridTextColumn { Header = LocalizationManager.Instance["Rules_ColRetention"], Binding = new Binding("RetentionMinutes") { ValidatesOnExceptions = true }, Width = 120 });
        var buttons = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
        var save = new Button { Content = LocalizationManager.Instance["Rules_ApplyToSettings"], Padding = new Thickness(12, 8, 12, 8) };
        var remove = new Button { Content = LocalizationManager.Instance["Rules_DeleteRow"], Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(12, 8, 12, 8) };
        remove.Click += (_, _) => { if (grid.SelectedItem is CaptureRule selected) rules.Remove(selected); };
        save.Click += (_, _) =>
        {
            if (!grid.CommitEdit(DataGridEditingUnit.Cell, true) || !grid.CommitEdit(DataGridEditingUnit.Row, true)) return;
            try
            {
                if (rules.Count > 100) throw new ArgumentException(LocalizationManager.Instance["Error_Max100Rules"]);
                foreach (var rule in rules) rule.Validate();
                destination.Clear(); foreach (var rule in rules) destination.Add(rule); DialogResult = true;
            }
            catch (Exception ex) { System.Windows.MessageBox.Show(ex.Message, LocalizationManager.Instance["Rules_InvalidRule"]); }
        };
        buttons.Children.Add(remove); buttons.Children.Add(save); DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
        foreach (var direction in new[] { -1, 1 })
        {
            var delta = direction;
            var move = new Button { Content = delta < 0 ? LocalizationManager.Instance["Rules_MoveUp"] : LocalizationManager.Instance["Rules_MoveDown"], Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(8, 0, 0, 0) };
            move.Click += (_, _) => { if (grid.SelectedItem is CaptureRule selected) { var index = rules.IndexOf(selected); if (index + delta >= 0 && index + delta < rules.Count) rules.Move(index, index + delta); } };
            buttons.Children.Add(move);
        }
        panel.Children.Add(grid); Content = panel;
    }
}
