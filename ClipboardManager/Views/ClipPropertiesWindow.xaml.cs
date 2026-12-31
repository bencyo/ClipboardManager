using System.Windows;
using System.Windows.Controls;
using ClipboardManager.Models;
using ClipboardManager.Services;

namespace ClipboardManager.Views;

/// <summary>
/// Properties dialog for viewing and editing a clipboard entry.
/// </summary>
public partial class ClipPropertiesWindow : Window
{
    private readonly ClipEntry _clip;
    private readonly string _currentContext;

    /// <summary>
    /// Whether the user saved changes.
    /// </summary>
    public bool Saved { get; private set; }

    /// <summary>
    /// Updated description value.
    /// </summary>
    public string? ResultDescription => string.IsNullOrWhiteSpace(DescriptionBox.Text) ? null : DescriptionBox.Text.Trim();

    /// <summary>
    /// Updated password flag.
    /// </summary>
    public bool ResultIsPassword => IsPasswordCheck.IsChecked == true;

    /// <summary>
    /// Updated hotkey value.
    /// </summary>
    public string? ResultHotkey
    {
        get
        {
            if (HotkeyCombo.SelectedItem is ComboBoxItem item && item.Tag is string tag)
                return string.IsNullOrEmpty(tag) ? null : tag;
            return null;
        }
    }

    /// <summary>
    /// Updated text content (only applicable for text clips).
    /// </summary>
    public string? ResultTextContent => _clip.ContentType == ClipContentType.Image ? _clip.TextContent : ContentBox.Text;

    /// <summary>
    /// Updated context filter string. Null if the field is empty.
    /// </summary>
    public string? ResultContextFilter =>
        string.IsNullOrWhiteSpace(ContextFilterBox.Text) ? null : ContextFilterBox.Text.Trim();

    public ClipPropertiesWindow(ClipEntry clip, string currentContext = "")
    {
        InitializeComponent();
        _clip = clip;
        _currentContext = currentContext;
        LoadClipData();
    }

    private void LoadClipData()
    {
        // Description
        DescriptionBox.Text = _clip.Description ?? string.Empty;

        // Password
        IsPasswordCheck.IsChecked = _clip.IsPassword;

        // Hotkey
        SelectHotkeyInCombo(_clip.Hotkey);

        // Context filter
        ContextFilterBox.Text = _clip.ContextFilter ?? string.Empty;

        LoadContent();
        if (_clip.IsPassword)
        {
            ContentBox.Visibility = ImageScrollViewer.Visibility = Visibility.Collapsed;
            RevealButton.Visibility = Visibility.Visible;
        }

        // Info
        CreatedAtText.Text = _clip.CreatedAt.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss");
        LastUsedAtText.Text = _clip.LastUsedAt?.ToLocalTime().ToString("dd/MM/yyyy HH:mm:ss") ?? LocalizationManager.Instance["Common_Never"];
        PasteCountText.Text = _clip.PasteCount == 1 ? LocalizationManager.Instance["Common_TimesOnce"] : LocalizationManager.Instance.Format("Common_TimesMultiple", _clip.PasteCount);
        ContentTypeText.Text = _clip.ContentType.ToString();
        SizeText.Text = FormatSize(_clip.SizeBytes);
        SourceAppText.Text = _clip.SourceApplication ?? LocalizationManager.Instance["Common_Unknown"];
    }

    private void LoadContent()
    {
        if (_clip.ContentType == ClipContentType.Image && _clip.BlobContent != null)
        {
            ContentBox.Visibility = System.Windows.Visibility.Collapsed;
            ImageScrollViewer.Visibility = System.Windows.Visibility.Visible;

            using var stream = new System.IO.MemoryStream(_clip.BlobContent);
            var decoder = new System.Windows.Media.Imaging.PngBitmapDecoder(
                stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.None,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            ContentImage.Source = decoder.Frames[0];
        }
        else
        {
            ContentBox.Visibility = System.Windows.Visibility.Visible;
            ImageScrollViewer.Visibility = System.Windows.Visibility.Collapsed;
            ContentBox.Text = _clip.TextContent ?? string.Empty;
            ContentBox.IsReadOnly = false;
        }

    }
    private void Reveal_Click(object sender, RoutedEventArgs e) { RevealButton.Visibility = Visibility.Collapsed; LoadContent(); }

    private void SelectHotkeyInCombo(string? hotkey)
    {
        if (string.IsNullOrEmpty(hotkey))
        {
            HotkeyCombo.SelectedIndex = 0; // "(nessuno)"
            return;
        }

        for (int i = 0; i < HotkeyCombo.Items.Count; i++)
        {
            if (HotkeyCombo.Items[i] is ComboBoxItem item && item.Tag is string tag && tag == hotkey)
            {
                HotkeyCombo.SelectedIndex = i;
                return;
            }
        }

        HotkeyCombo.SelectedIndex = 0;
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return $"{bytes} B";
        if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
        return $"{bytes / (1024.0 * 1024.0):F1} MB";
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        Saved = true;
        DialogResult = true;
        Close();
    }

    private void UseCurrentContext_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_currentContext)) return;

        var existing = ContextFilterBox.Text.Trim();
        if (string.IsNullOrEmpty(existing))
        {
            ContextFilterBox.Text = _currentContext;
        }
        else
        {
            // Append with | separator only if not already present
            var tokens = existing.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (!tokens.Any(t => t.Equals(_currentContext, StringComparison.OrdinalIgnoreCase)))
                ContextFilterBox.Text = existing + " | " + _currentContext;
        }
    }
}
