using System.Windows;
using ClipboardManager.ViewModels;

namespace ClipboardManager.Views;

/// <summary>
/// Group Manager window code-behind.
/// </summary>
public partial class GroupManagerWindow : Window
{
    public GroupManagerWindow(GroupManagerViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
