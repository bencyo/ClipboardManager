using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ClipboardManager.Models;
using ClipboardManager.Services;
using ClipboardManager.ViewModels;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using Point = System.Windows.Point;
using Rectangle = System.Windows.Shapes.Rectangle;
using Size = System.Windows.Size;
using MenuItem = System.Windows.Controls.MenuItem;
using System.Windows.Interop;
using System.Windows.Media;

namespace ClipboardManager.Views;

/// <summary>
/// Code-behind for the clipboard popup window.
/// </summary>
public partial class ClipPopupWindow : Window
{
    private MainViewModel ViewModel => (MainViewModel)DataContext;
    private bool _isResizing;
    private Point _resizeStartPoint;
    private Size _resizeStartSize;
    private Point _resizeStartPosition;
    private string? _resizeDirection;
    private int _navigationIndex = -1;
    private int _selectionAnchor = -1;
    private bool _modalOpen;

    // ─── Image preview hover ─────────────────────────────────────────
    private readonly DispatcherTimer _imagePreviewTimer;
    private ClipEntry? _hoveredClip;
    private UIElement? _hoveredElement;

    // ─── Preview settings ────────────────────────────────────────────
    private bool _previewImageEnabled = true;
    private bool _previewTextEnabled = true;
    private int _previewSizePx = 400;

    // ─── P/Invoke for caret/cursor position ──────────────────────────

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GUITHREADINFO
    {
        public int cbSize;
        public uint flags;
        public IntPtr hwndActive;
        public IntPtr hwndFocus;
        public IntPtr hwndCapture;
        public IntPtr hwndMenuOwner;
        public IntPtr hwndMoveSize;
        public IntPtr hwndCaret;
        public RECT rcCaret;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetGUIThreadInfo(uint idThread, ref GUITHREADINFO lpgui);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ClientToScreen(IntPtr hWnd, ref POINT lpPoint);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out POINT lpPoint);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT point, uint flags);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);

    public ClipPopupWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;

        // Auto-hide window when ViewModel sets IsPopupVisible to false (e.g. paste special)
        viewModel.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(MainViewModel.IsPopupVisible) && !viewModel.IsPopupVisible)
            {
                Dispatcher.Invoke(() =>
                {
                    ForceCloseAllPreviews();
                    Hide();
                });
            }
            else if (args.PropertyName == nameof(MainViewModel.Clips) && viewModel.IsPopupVisible)
            {
                Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
                {
                    if (viewModel.SelectedClip == null || viewModel.SelectedClip == viewModel.Clips.FirstOrDefault())
                    {
                        SelectFirstItem();
                    }
                });
            }
        };

        // Setup image preview hover timer (400ms delay)
        _imagePreviewTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(400)
        };
        _imagePreviewTimer.Tick += ImagePreviewTimer_Tick;

        // Show preview on keyboard selection change
        ClipList.SelectionChanged += ClipList_SelectionChanged;

        // Safety net: always close previews when the window becomes invisible
        IsVisibleChanged += (_, args) =>
        {
            if (args.NewValue is false)
            {
                ForceCloseAllPreviews();
            }
        };
    }

    /// <summary>
    /// Apply preview settings from AppSettings.
    /// Call this after loading settings or when settings change.
    /// </summary>
    public void ApplyPreviewSettings(AppSettings settings)
    {
        _previewImageEnabled = settings.PreviewImageEnabled;
        _previewTextEnabled = settings.PreviewTextEnabled;
        _previewSizePx = settings.PreviewSizePx;
        _imagePreviewTimer.Interval = TimeSpan.FromMilliseconds(Math.Max(100, settings.PreviewDelayMs));
    }

    /// <summary>
    /// Selects the first clip in the list (the most recently copied clip) and scrolls it into view.
    /// </summary>
    private void SelectFirstItem()
    {
        ClipList.SelectedItems.Clear();
        if (ClipList.Items.Count > 0)
        {
            ClipList.SelectedIndex = 0;
            _navigationIndex = 0;
            _selectionAnchor = 0;
            ClipList.ScrollIntoView(ClipList.Items[0]);
        }
        else
        {
            _navigationIndex = 0;
            _selectionAnchor = 0;
        }
    }

    /// <summary>
    /// Show the popup and focus the search box.
    /// </summary>
    public void ShowPopup()
    {
        if (IsVisible)
        {
            Activate();
            SearchBox.Focus();
            SelectFirstItem();
            return;
        }
        // Remember which window was active before we show the popup
        PasteService.CaptureForegroundWindow();

        // Position the window near the text caret or mouse cursor
        ViewModel.ShowPopup();
        Show();
        PositionNearCaret();
        Activate();
        SearchBox.Focus();
        SearchBox.SelectAll();

        // Select first item so arrow keys work immediately
        SelectFirstItem();
    }

    /// <summary>
    /// Position the popup near the text caret of the focused window.
    /// Falls back to mouse cursor position if caret is not available.
    /// </summary>
    private void PositionNearCaret()
    {
        double x = 0, y = 0;
        bool found = false;

        // Try to get the caret position from the focused window
        var foreground = PasteService.PreviousWindowHandle;
        if (foreground != IntPtr.Zero)
        {
            var threadId = GetWindowThreadProcessId(foreground, out _);
            var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };

            if (GetGUIThreadInfo(threadId, ref info) && info.hwndCaret != IntPtr.Zero)
            {
                // Convert caret position from client coordinates to screen coordinates
                var pt = new POINT
                {
                    X = info.rcCaret.Left,
                    Y = info.rcCaret.Bottom
                };

                if (ClientToScreen(info.hwndCaret, ref pt))
                {
                    x = pt.X;
                    y = pt.Y + 4; // Small offset below the caret
                    found = true;
                }
            }
        }

        // Fallback: use mouse cursor position
        if (!found)
        {
            if (GetCursorPos(out POINT cursorPos))
            {
                x = cursorPos.X;
                y = cursorPos.Y;
            }
        }

        // Get the working area of the screen where the point is located
        var screen = System.Windows.Forms.Screen.FromPoint(
            new System.Drawing.Point((int)x, (int)y));
        var workArea = screen.WorkingArea;

        // Adjust so the window doesn't go off-screen
        var handle = new WindowInteropHelper(this).Handle;
        var logicalWidth = Width > 0 ? Width : 480; var logicalHeight = Height > 0 ? Height : 460;
        // Move onto the target monitor first so GetDpiForWindow reports its actual scaling.
        SetWindowPos(handle, IntPtr.Zero, (int)x, (int)y, 0, 0, 0x0015);
        var bounds = CalculatePopupBounds(workArea, (int)x, (int)y, logicalWidth, logicalHeight, GetDpiForWindow(handle));
        SetWindowPos(handle, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, 0x0014);
    }

    public static System.Drawing.Rectangle CalculatePopupBounds(System.Drawing.Rectangle workArea, int x, int y, double width, double height, uint dpi)
    {
        var scale = dpi > 0 ? dpi / 96d : 1;
        var pixelWidth = Math.Min(workArea.Width, Math.Max(1, (int)Math.Ceiling(width * scale)));
        var pixelHeight = Math.Min(workArea.Height, Math.Max(1, (int)Math.Ceiling(height * scale)));
        x = Math.Clamp(x, workArea.Left, workArea.Right - pixelWidth);
        if (y + pixelHeight > workArea.Bottom) y -= pixelHeight + 8;
        y = Math.Clamp(y, workArea.Top, workArea.Bottom - pixelHeight);
        return new System.Drawing.Rectangle(x, y, pixelWidth, pixelHeight);
    }

    /// <summary>
    /// Hide the popup.
    /// </summary>
    public void HidePopup()
    {
        ForceCloseAllPreviews();
        ViewModel.HidePopup();
        Hide();
    }

    /// <summary>
    /// Immediately close all preview popups and stop the timer.
    /// Called as a safety net whenever the window is hidden or deactivated.
    /// </summary>
    private void ForceCloseAllPreviews()
    {
        _imagePreviewTimer.Stop();
        _hoveredClip = null;
        _hoveredElement = null;
        ImagePreviewPopup.IsOpen = false;
        PreviewImage.Source = null;
        TextPreviewPopup.IsOpen = false;
        PreviewText.Text = null;
    }

    private void Window_Deactivated(object sender, EventArgs e)
    {
        // Always close previews when window loses focus
        ForceCloseAllPreviews();

        // Don't hide if a context menu is open or if we're in the middle of pasting
        if (ClipContextMenu.IsOpen || _modalOpen) return;
        if (ViewModel.IsPasting) return;
        if (!IsVisible) return;
        HidePopup();
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is System.Windows.Controls.Primitives.TextBoxBase && e.OriginalSource != SearchBox) return;
        // ─── Hotkey quick-paste (F1-F12) ─────────────────────────────
        if (e.Key >= Key.F1 && e.Key <= Key.F12 && Keyboard.Modifiers == ModifierKeys.None)
        {
            var hotkeyName = e.Key.ToString(); // "F1", "F2", etc.
            var clip = ViewModel.GetClipByHotkey(hotkeyName);
            if (clip != null)
            {
                // Hide popup and paste immediately
                ForceCloseAllPreviews();
                Hide();
                ViewModel.HidePopup();
                ViewModel.PasteClipCommand.Execute(clip);
                e.Handled = true;
                return;
            }
        }

        switch (e.Key)
        {
            case Key.Escape:
                ViewModel.CancelPendingPaste();
                HidePopup();
                e.Handled = true;
                break;

            case Key.Enter:
                if (Keyboard.Modifiers == ModifierKeys.Control && ViewModel.HasQueuedClips)
                { ViewModel.PasteNextQueuedCommand.Execute(null); e.Handled = true; break; }
                PasteSelectedItems(forcePlainText: Keyboard.Modifiers == ModifierKeys.Shift);
                e.Handled = true;
                break;

            case Key.Down:
                NavigateList(1, Keyboard.Modifiers == ModifierKeys.Shift);
                e.Handled = true;
                break;

            case Key.Up:
                NavigateList(-1, Keyboard.Modifiers == ModifierKeys.Shift);
                e.Handled = true;
                break;

            case Key.E:
                if ((Keyboard.Modifiers == ModifierKeys.Control || !SearchBox.IsFocused) && 
                    ViewModel.SelectedClip?.ContentType == ClipContentType.Image)
                {
                    OpenImageEditorForSelectedClip();
                    e.Handled = true;
                }
                break;

            case Key.Delete:
                if (Keyboard.Modifiers == ModifierKeys.Shift && ViewModel.SelectedClip != null)
                {
                    ViewModel.DeleteClipCommand.Execute(ViewModel.SelectedClip);
                    e.Handled = true;
                }
                break;
        }
    }

    /// <summary>
    /// Navigate the list up or down, scrolling into view.
    /// </summary>
    private void NavigateList(int direction, bool extendSelection)
    {
        if (!extendSelection || _navigationIndex < 0) _navigationIndex = ClipList.SelectedIndex;
        if (_navigationIndex < 0) _navigationIndex = 0;
        var newIndex = _navigationIndex + direction;
        if (newIndex < 0 || newIndex >= ClipList.Items.Count) return;

        if (!extendSelection)
        {
            ClipList.SelectedIndex = newIndex;
            _selectionAnchor = newIndex;
        }
        else
        {
            if (_selectionAnchor < 0 || _selectionAnchor >= ClipList.Items.Count) _selectionAnchor = _navigationIndex;
            ClipList.SelectedItems.Clear();
            for (var i = Math.Min(_selectionAnchor, newIndex); i <= Math.Max(_selectionAnchor, newIndex); i++)
                ClipList.SelectedItems.Add(ClipList.Items[i]);
        }
        _navigationIndex = newIndex;

        // Scroll the selected item into view
        ClipList.ScrollIntoView(ClipList.Items[newIndex]);
    }

    private void ClipList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        PasteSelectedItems(forcePlainText: Keyboard.Modifiers == ModifierKeys.Shift);
    }

    /// <summary>
    /// Paste all selected items. If multiple are selected, paste them in sequence.
    /// Hide the window FIRST, then trigger the paste after a delay.
    /// If forcePlainText is true, paste without formatting (Shift held).
    /// </summary>
    private async void PasteSelectedItems(bool forcePlainText = false)
    {
        var selectedItems = ViewModel.Clips.Where(c => ClipList.SelectedItems.Contains(c)).ToArray();
        if (selectedItems.Length == 0 && ViewModel.Clips.Count > 0)
        {
            selectedItems = [ViewModel.Clips[0]];
        }
        if (selectedItems.Length == 0) return;
        await ViewModel.PasteEntries(selectedItems, forcePlainText,
            forcePlainText && selectedItems.Length > 1 ? Environment.NewLine : null);
    }

    /// <summary>
    /// Allow dragging the window from the title/search bar area.
    /// </summary>
    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 1 && FindVisualParent<System.Windows.Controls.Primitives.TextBoxBase>((DependencyObject)e.OriginalSource) == null
            && e.OriginalSource is not System.Windows.Controls.Primitives.TextBoxBase)
        {
            DragMove();
        }
    }

    /// <summary>
    /// Resets the search text and focuses the search box.
    /// </summary>
    private void ClearSearchButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SearchText = string.Empty;
        SearchBox.Focus();
    }

    /// <summary>
    /// Dynamically populate the "Move to Group" submenu with available groups.
    /// </summary>
    private void ClipList_ContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        // Ensure the right-clicked item is selected
        if (e.OriginalSource is DependencyObject source)
        {
            var listBoxItem = FindVisualParent<ListBoxItem>(source);
            if (listBoxItem != null)
            {
                listBoxItem.IsSelected = true;
            }
        }

        // Show/hide image-specific menu items based on content type
        var isImage = ViewModel.SelectedClip?.ContentType == ClipContentType.Image;
        EditImageMenuItem.Visibility = isImage ? Visibility.Visible : Visibility.Collapsed;
        PasteOcrMenuItem.Visibility = isImage ? Visibility.Visible : Visibility.Collapsed;

        MoveToGroupMenuItem.Items.Clear();

        var noGroupItem = new MenuItem
        {
            Header = LocalizationManager.Instance["Common_NoGroup"],
            Command = ViewModel.AssignGroupCommand,
            CommandParameter = null
        };
        MoveToGroupMenuItem.Items.Add(noGroupItem);

        if (ViewModel.Groups.Count > 0)
        {
            MoveToGroupMenuItem.Items.Add(new Separator());
        }

        foreach (var group in ViewModel.Groups)
        {
            var groupItem = new MenuItem
            {
                Header = group.Name,
                Command = ViewModel.AssignGroupCommand,
                CommandParameter = group
            };
            MoveToGroupMenuItem.Items.Add(groupItem);
        }
    }

    // ─── Image Editing & Annotation ─────────────────────────────────

    private void EditImage_Click(object sender, RoutedEventArgs e)
    {
        OpenImageEditorForSelectedClip();
    }

    public void OpenImageEditorForSelectedClip()
    {
        if (ViewModel.SelectedClip == null || 
            ViewModel.SelectedClip.ContentType != ClipContentType.Image) return;

        var clip = ViewModel.SelectedClip;
        ForceCloseAllPreviews();
        HidePopup();

        ViewModel.EditImageCommand.Execute(clip);
    }

    // ─── OCR Paste ──────────────────────────────────────────────────

    private void PasteOcr_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedClip == null) return;
        var clip = ViewModel.SelectedClip;

        // Close previews and hide the popup so focus returns to the target app
        ForceCloseAllPreviews();
        Hide();
        ViewModel.HidePopup();

        // Execute OCR paste command after popup is hidden
        ViewModel.PasteOcrTextCommand.Execute(clip);
    }

    // ─── Properties ─────────────────────────────────────────────────

    private void Properties_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedClip == null) return;

        try
        {
        var clip = ViewModel.GetFullClip(ViewModel.SelectedClip);
        var dialog = new Views.ClipPropertiesWindow(clip, ViewModel.GetCurrentContext());
        dialog.Owner = this;

        _modalOpen = true;
        if (dialog.ShowDialog() == true && dialog.Saved)
        {
            ViewModel.SaveClipProperties(
                clip,
                dialog.ResultDescription,
                dialog.ResultIsPassword,
                dialog.ResultHotkey,
                dialog.ResultTextContent,
                dialog.ResultContextFilter);
        }
        }
        catch (Exception ex) { LogService.Error(LocalizationManager.Instance["Op_ClipProperties"], ex); ViewModel.StatusText = ex.Message; }
        finally { _modalOpen = false; }
    }

    // ─── Filter Dropdown ─────────────────────────────────────────────

    private void FilterCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FilterCombo.SelectedItem is ComboBoxItem item && item.Tag is string tag)
        {
            switch (tag)
            {
                case "Text":
                    ViewModel.ShowTextOnlyCommand.Execute(null);
                    break;
                case "Images":
                    ViewModel.ShowImagesOnlyCommand.Execute(null);
                    break;
                case "Links":
                    ViewModel.ShowLinksOnlyCommand.Execute(null);
                    break;
                case "Hotkeys":
                    ViewModel.ShowHotkeysOnlyCommand.Execute(null);
                    break;
                case "Files": ViewModel.ShowFilesOnlyCommand.Execute(null); break;
            }
            // Reset button states since a dropdown filter is active
            UpdateFilterButtonStates("");
        }
    }

    private void ClearFilterCombo_Click(object sender, RoutedEventArgs e)
    {
        FilterCombo.SelectedIndex = -1;
        ViewModel.ShowAllCommand.Execute(null);
        UpdateFilterButtonStates("All");
        e.Handled = true; // prevent the click from bubbling into the ComboBox
    }

    private void ClearGroupsCombo_Click(object sender, RoutedEventArgs e)
    {
        GroupsCombo.SelectedItem = null;
        // SelectedGroup binding will fire OnSelectedGroupChanged; set FilterMode back to All
        ViewModel.ShowAllCommand.Execute(null);
        UpdateFilterButtonStates("All");
        e.Handled = true;
    }

    private void GroupsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Keep the × button in sync when the group is changed via the dropdown
        ClearGroupsComboButton.Visibility = GroupsCombo.SelectedItem != null
            ? Visibility.Visible : Visibility.Collapsed;
    }

    private void AllButton_Click(object sender, RoutedEventArgs e)
    {
        FilterCombo.SelectedIndex = -1;
        UpdateFilterButtonStates("All");
    }

    private void FavoritesButton_Click(object sender, RoutedEventArgs e)
    {
        FilterCombo.SelectedIndex = -1;
        UpdateFilterButtonStates("Favorites");
    }

    private void ImportantButton_Click(object sender, RoutedEventArgs e)
    {
        FilterCombo.SelectedIndex = -1;
        UpdateFilterButtonStates("Important");
    }

    private void TempButton_Click(object sender, RoutedEventArgs e)
    {
        FilterCombo.SelectedIndex = -1;
        UpdateFilterButtonStates("Temp");
    }

    private void UpdateFilterButtonStates(string activeFilter)
    {
        var accentBrush = (System.Windows.Media.Brush)FindResource("AccentColor");
        var normalBrush = (System.Windows.Media.Brush)FindResource("TextSecondary");

        // "All" is highlighted only when it is the active filter AND context filter is off
        bool contextOn = ViewModel.ContextFilterActive;
        AllButton.Foreground = (activeFilter == "All" && !contextOn) ? accentBrush : normalBrush;
        FavoritesButton.Foreground = activeFilter == "Favorites" ? accentBrush : normalBrush;
        ImportantButton.Foreground = activeFilter == "Important" ? accentBrush : normalBrush;
        TempButton.Foreground = activeFilter == "Temp" ? accentBrush : normalBrush;

        // Show/hide the × clear buttons based on whether a dropdown filter is active
        ClearFilterComboButton.Visibility = FilterCombo.SelectedIndex >= 0
            ? Visibility.Visible : Visibility.Collapsed;
        ClearGroupsComboButton.Visibility = GroupsCombo.SelectedItem != null
            ? Visibility.Visible : Visibility.Collapsed;
    }

    // ─── Preview on Hover / Keyboard ────────────────────────────────

    private void ClipItem_MouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (sender is not ListBoxItem item) return;
        if (item.DataContext is not ClipEntry clip) return;

        StartPreviewTimer(clip, item);
    }

    private void ClipItem_MouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
    {
        _imagePreviewTimer.Stop();
        _hoveredClip = null;
        _hoveredElement = null;
        HideImagePreview();
        HideTextPreview();
    }

    /// <summary>
    /// Show preview when navigating with keyboard (selection changes).
    /// </summary>
    private void ClipList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        // Only trigger on keyboard navigation (when the list has focus)
        if (!ClipList.IsKeyboardFocusWithin && !SearchBox.IsFocused) return;

        if (ClipList.SelectedItem is ClipEntry clip)
        {
            // Get the ListBoxItem container for the selected item
            var container = ClipList.ItemContainerGenerator.ContainerFromItem(clip) as ListBoxItem;
            if (container != null)
            {
                StartPreviewTimer(clip, container);
            }
        }
        else
        {
            _imagePreviewTimer.Stop();
            HideImagePreview();
            HideTextPreview();
        }
    }

    private void StartPreviewTimer(ClipEntry clip, UIElement element)
    {
        // Check if preview is enabled for this content type
        if (clip.ContentType == ClipContentType.Image && !clip.IsPassword && _previewImageEnabled)
        {
            _hoveredClip = clip;
            _hoveredElement = element;
            _imagePreviewTimer.Stop();
            _imagePreviewTimer.Start();
        }
        else if (clip.TextContent != null && clip.TextContent.Length > 50 && !clip.IsPassword && _previewTextEnabled)
        {
            _hoveredClip = clip;
            _hoveredElement = element;
            _imagePreviewTimer.Stop();
            _imagePreviewTimer.Start();
        }
        else
        {
            _imagePreviewTimer.Stop();
            _hoveredClip = null;
            _hoveredElement = null;
            HideImagePreview();
            HideTextPreview();
        }
    }

    private async void ImagePreviewTimer_Tick(object? sender, EventArgs e)
    {
        _imagePreviewTimer.Stop();

        if (_hoveredClip == null || _hoveredElement == null)
            return;

        if (_hoveredClip.ContentType == ClipContentType.Image && !_hoveredClip.IsPassword && _previewImageEnabled)
        {
            await ShowImagePreview();
        }
        else if (_hoveredClip.TextContent != null && !_hoveredClip.IsPassword && _previewTextEnabled)
        {
            await ShowTextPreview();
        }
    }

    private async Task ShowImagePreview()
    {
        try
        {
            var clip = _hoveredClip!;
            // DataContext belongs to the window's dispatcher; only the captured model goes to the worker.
            var viewModel = ViewModel;
            var full = await Task.Run(() => viewModel.GetFullClip(clip));
            if (_hoveredClip != clip || !IsVisible || full.IsPassword || full.BlobContent == null) return;
            var bitmap = ImagePayload.Decode(full.BlobContent, _previewSizePx);

            PreviewImage.Source = bitmap;
            PreviewImage.MaxWidth = _previewSizePx;
            PreviewImage.MaxHeight = _previewSizePx;

            ImagePreviewPopup.PlacementTarget = _hoveredElement;
            ImagePreviewPopup.Placement = System.Windows.Controls.Primitives.PlacementMode.Right;
            ImagePreviewPopup.HorizontalOffset = 5;
            ImagePreviewPopup.VerticalOffset = 0;
            ImagePreviewPopup.IsOpen = true;
        }
        catch
        {
            HideImagePreview();
        }
    }

    private async Task ShowTextPreview()
    {
        if (_hoveredClip?.TextContent == null) return;
        var clip = _hoveredClip;
        string? text;
        try
        {
            var viewModel = ViewModel;
            var full = await Task.Run(() => viewModel.GetFullClip(clip));
            if (_hoveredClip != clip || !IsVisible || full.IsPassword) return;
            text = full.TextContent;
        }
        catch { HideTextPreview(); return; }
        if (text == null) return;
        var previewText = text.Length > 2000 ? text[..2000] + "\n…" : text;

        PreviewText.Text = previewText;
        PreviewText.MaxWidth = _previewSizePx - 10;

        TextPreviewPopup.PlacementTarget = _hoveredElement;
        TextPreviewPopup.Placement = System.Windows.Controls.Primitives.PlacementMode.Right;
        TextPreviewPopup.HorizontalOffset = 5;
        TextPreviewPopup.VerticalOffset = 0;
        TextPreviewPopup.IsOpen = true;
    }

    private void HideImagePreview()
    {
        ImagePreviewPopup.IsOpen = false;
        PreviewImage.Source = null;
    }

    private void HideTextPreview()
    {
        TextPreviewPopup.IsOpen = false;
        PreviewText.Text = null;
    }

    private async void ComposeSelection_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var clips = ViewModel.Clips.Where(c => ClipList.SelectedItems.Contains(c)).Select(ViewModel.GetFullClip).ToArray();
            if (clips.Length == 0) return;
            _modalOpen = true;
            var dialog = new ComposeWindow(clips) { Owner = this };
            if (dialog.ShowDialog() == true)
            {
                if (dialog.OneAtATime) await ViewModel.StartPasteQueue(dialog.OrderedClips, dialog.PlainText);
                else await ViewModel.PasteEntries(dialog.OrderedClips, dialog.PlainText, dialog.PlainText ? dialog.Separator : null);
            }
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; LogService.Error(LocalizationManager.Instance["Op_Composition"], ex); }
        finally { _modalOpen = false; }
    }
    private async void ExportSelection_Click(object sender, RoutedEventArgs e)
    {
        _modalOpen = true;
        try { await ViewModel.ExportSelection(ClipList.SelectedItems.Cast<ClipEntry>().Select(c => c.Id).ToArray()); }
        finally { _modalOpen = false; }
    }
    private async void TransformPreview_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedClip == null) return;
        try
        {
            var clip = ViewModel.GetFullClip(ViewModel.SelectedClip);
            if (clip.ContentType == ClipContentType.Image) return;
            _modalOpen = true;
            var dialog = new TransformWindow(clip) { Owner = this };
            if (dialog.ShowDialog() == true)
                await ViewModel.PasteEntries([new ClipEntry { Id = clip.Id, ContentType = ClipContentType.Text,
                    TextContent = dialog.Result, IsPassword = clip.IsPassword }], true);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; LogService.Error(LocalizationManager.Instance["Op_Transformation"], ex); }
        finally { _modalOpen = false; }
    }

    // ─── Manual Resize ───────────────────────────────────────────────

    private void Resize_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not Rectangle rect) return;

        _resizeDirection = rect.Tag as string;
        _isResizing = true;
        _resizeStartPoint = PointToScreen(e.GetPosition(this));
        _resizeStartSize = new Size(ActualWidth, ActualHeight);
        _resizeStartPosition = new Point(Left, Top);

        rect.CaptureMouse();
        e.Handled = true;
    }

    private void Resize_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
    {
        if (!_isResizing) return;

        var currentPoint = PointToScreen(e.GetPosition(this));
        var dpi = VisualTreeHelper.GetDpi(this);
        var deltaX = (currentPoint.X - _resizeStartPoint.X) / dpi.DpiScaleX;
        var deltaY = (currentPoint.Y - _resizeStartPoint.Y) / dpi.DpiScaleY;

        switch (_resizeDirection)
        {
            case "Right":
                Width = Math.Max(MinWidth, _resizeStartSize.Width + deltaX);
                break;

            case "Bottom":
                Height = Math.Max(MinHeight, _resizeStartSize.Height + deltaY);
                break;

            case "BottomRight":
                Width = Math.Max(MinWidth, _resizeStartSize.Width + deltaX);
                Height = Math.Max(MinHeight, _resizeStartSize.Height + deltaY);
                break;

            case "Left":
                var newWidth = Math.Max(MinWidth, _resizeStartSize.Width - deltaX);
                if (newWidth != Width)
                {
                    Left = _resizeStartPosition.X + (_resizeStartSize.Width - newWidth);
                    Width = newWidth;
                }
                break;

            case "Top":
                var newHeight = Math.Max(MinHeight, _resizeStartSize.Height - deltaY);
                if (newHeight != Height)
                {
                    Top = _resizeStartPosition.Y + (_resizeStartSize.Height - newHeight);
                    Height = newHeight;
                }
                break;

            case "TopLeft":
                var nw = Math.Max(MinWidth, _resizeStartSize.Width - deltaX);
                var nh = Math.Max(MinHeight, _resizeStartSize.Height - deltaY);
                Left = _resizeStartPosition.X + (_resizeStartSize.Width - nw);
                Top = _resizeStartPosition.Y + (_resizeStartSize.Height - nh);
                Width = nw;
                Height = nh;
                break;

            case "TopRight":
                Width = Math.Max(MinWidth, _resizeStartSize.Width + deltaX);
                var nh2 = Math.Max(MinHeight, _resizeStartSize.Height - deltaY);
                Top = _resizeStartPosition.Y + (_resizeStartSize.Height - nh2);
                Height = nh2;
                break;

            case "BottomLeft":
                var nw2 = Math.Max(MinWidth, _resizeStartSize.Width - deltaX);
                Left = _resizeStartPosition.X + (_resizeStartSize.Width - nw2);
                Width = nw2;
                Height = Math.Max(MinHeight, _resizeStartSize.Height + deltaY);
                break;
        }

        e.Handled = true;
    }

    private void Resize_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_isResizing) return;

        _isResizing = false;
        if (sender is Rectangle rect)
        {
            rect.ReleaseMouseCapture();
        }
        e.Handled = true;
    }

    // ─── Helpers ─────────────────────────────────────────────────────

    private static T? FindVisualParent<T>(DependencyObject child) where T : DependencyObject
    {
        var parent = System.Windows.Media.VisualTreeHelper.GetParent(child);
        while (parent != null)
        {
            if (parent is T found)
                return found;
            parent = System.Windows.Media.VisualTreeHelper.GetParent(parent);
        }
        return null;
    }
}
