using System.Security.Cryptography;
using System.Text.Json;
using ClipboardManager.Models;
using ClipboardManager.Data;

namespace ClipboardManager.Services;

/// <summary>Protects sensitive payloads at rest for the current Windows account.</summary>
public static class ContentProtectionService
{
    private static readonly byte[] Entropy = "ClipboardManager.sensitive.v1"u8.ToArray();

    public static void Protect(ClipEntry clip, ClipboardDbContext db)
    {
        if (!clip.IsPassword)
        {
            clip.ProtectedContent = null;
            if (clip.BlobContent is { Length: > 0 } && clip.ThumbnailContent == null)
                clip.ThumbnailContent = ImagePayload.Encode(ImagePayload.Decode(clip.BlobContent, 96), 96);
            return;
        }
        if (clip.ProtectedContent == null || clip.TextContent != null || clip.BlobContent != null || clip.HtmlContent != null)
        {
            clip.ContentHash = db.SensitiveHash(ContentIdentity.Compute(clip));
            var bytes = JsonSerializer.SerializeToUtf8Bytes(new Payload(clip.TextContent, clip.HtmlContent,
                clip.RtfContent, clip.FilePathsJson, clip.BlobContent));
            try { clip.ProtectedContent = ProtectedData.Protect(bytes, Entropy, DataProtectionScope.CurrentUser); }
            finally { CryptographicOperations.ZeroMemory(bytes); }
        }
        clip.TextContent = clip.HtmlContent = clip.RtfContent = clip.FilePathsJson = clip.OcrText = null;
        clip.BlobContent = clip.ThumbnailContent = null;
        clip.SizeBytes = ContentIdentity.Size(clip);
    }

    public static void Reveal(ClipEntry clip)
    {
        if (clip.ProtectedContent == null) return;
        var bytes = ProtectedData.Unprotect(clip.ProtectedContent, Entropy, DataProtectionScope.CurrentUser);
        try
        {
            var payload = JsonSerializer.Deserialize<Payload>(bytes) ?? throw new CryptographicException(LocalizationManager.Instance["Error_InvalidProtectedContent"]);
            clip.TextContent = payload.Text;
            clip.HtmlContent = payload.Html;
            clip.RtfContent = payload.Rtf;
            clip.FilePathsJson = payload.Files;
            clip.BlobContent = payload.Image;
        }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }

    private sealed record Payload(string? Text, string? Html, string? Rtf, string? Files, byte[]? Image);
}
