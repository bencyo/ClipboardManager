namespace ClipboardManager.Models;

/// <summary>
/// Represents a single clipboard entry stored in the database.
/// </summary>
public class ClipEntry
{
    public int Id { get; set; }

    /// <summary>
    /// Type of content: Text, Image, Html, File
    /// </summary>
    public ClipContentType ContentType { get; set; }

    /// <summary>
    /// Plain text content (used for search).
    /// </summary>
    public string? TextContent { get; set; }

    /// <summary>
    /// Binary content (images stored as PNG).
    /// Intentionally left null after a QueryClips() call — loaded on-demand before paste/preview.
    /// </summary>
    public byte[]? BlobContent { get; set; }

    /// <summary>
    /// Pre-generated 48px PNG thumbnail used for the list row icon.
    /// Always populated for Image clips; null for non-image clips.
    /// </summary>
    public byte[]? ThumbnailContent { get; set; }

    /// <summary>
    /// Original HTML content if copied from a browser/rich editor.
    /// </summary>
    public string? HtmlContent { get; set; }

    /// <summary>
    /// Name of the application the content was copied from.
    /// </summary>
    public string? SourceApplication { get; set; }

    /// <summary>
    /// When the clip was captured.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether this clip is pinned (sticky) to the top.
    /// </summary>
    public bool IsPinned { get; set; }

    /// <summary>
    /// Optional group for organizing clips.
    /// </summary>
    public int? GroupId { get; set; }
    public ClipGroup? Group { get; set; }

    /// <summary>
    /// SHA256 hash of the content to detect duplicates.
    /// </summary>
    public string? ContentHash { get; set; }

    /// <summary>
    /// Size in bytes of the content.
    /// </summary>
    public long SizeBytes { get; set; }

    /// <summary>
    /// Whether this entry has been marked as favorite.
    /// </summary>
    public bool IsFavorite { get; set; }

    /// <summary>
    /// Whether this entry is marked as important (long-term conservation).
    /// </summary>
    public bool IsImportant { get; set; }

    /// <summary>
    /// Whether this entry is marked as temporary (short-term repetitive use).
    /// </summary>
    public bool IsTemp { get; set; }

    /// <summary>
    /// Optional user-defined description to make the clip more recognizable.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Whether this entry is marked as a password (content is hidden in the UI).
    /// </summary>
    public bool IsPassword { get; set; }

    /// <summary>
    /// Whether this entry should never be automatically deleted.
    /// </summary>
    public bool NeverDelete { get; set; }

    /// <summary>
    /// Optional hotkey (e.g. "F1", "F2") for quick paste when the popup is open.
    /// </summary>
    public string? Hotkey { get; set; }

    /// <summary>
    /// Number of times this clip has been pasted.
    /// </summary>
    public int PasteCount { get; set; }

    /// <summary>
    /// When this clip was last pasted/used.
    /// </summary>
    public DateTime? LastUsedAt { get; set; }

    public DateTime LastCapturedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastActivityAt { get; set; } = DateTime.UtcNow;
    public DateTime? ExpiresAt { get; set; }
    public string? RtfContent { get; set; }
    public string? FilePathsJson { get; set; }
    public string? OcrText { get; set; }
    public string? Tags { get; set; }
    public bool IsSnippet { get; set; }
    public byte[]? ProtectedContent { get; set; }

    /// <summary>
    /// Optional context filter string. When the context filter is active in the popup,
    /// only entries where ContextFilter is null/empty OR is contained in the current
    /// window context (URL or app title) are shown.
    /// Example values: "localhost/PassDelivery.Web", "localhost", "Visual Studio Code"
    /// </summary>
    public string? ContextFilter { get; set; }

    [System.ComponentModel.DataAnnotations.Schema.NotMapped]
    public bool IsSummary { get; set; }
}

public enum ClipContentType
{
    Text,
    Image,
    Html,
    File
}
