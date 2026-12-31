using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using ClipboardManager.Models;

namespace ClipboardManager.Services;

public static class ContentIdentity
{
    public static string Compute(ClipEntry clip)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        void Add(byte[]? value)
        {
            hash.AppendData(BitConverter.GetBytes(value?.Length ?? -1));
            if (value != null) hash.AppendData(value);
        }
        Add(Encoding.UTF8.GetBytes(clip.ContentType.ToString()));
        // Search text and OCR annotations are not part of an image's identity.
        if (clip.ContentType == ClipContentType.Image) Add(clip.BlobContent);
        else
        {
            Add(Encoding.UTF8.GetBytes(clip.TextContent ?? ""));
            Add(Encoding.UTF8.GetBytes(clip.HtmlContent ?? ""));
            Add(Encoding.UTF8.GetBytes(clip.RtfContent ?? ""));
            Add(clip.BlobContent);
            if (clip.ContentType == ClipContentType.File)
                Add(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(GetFiles(clip))));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    public static string[] GetFiles(ClipEntry clip) => !string.IsNullOrWhiteSpace(clip.FilePathsJson)
        ? JsonSerializer.Deserialize<string[]>(clip.FilePathsJson) ?? []
        : (clip.TextContent ?? "").Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries);

    public static long Size(ClipEntry clip) => (clip.BlobContent?.LongLength ?? 0) +
        (clip.ThumbnailContent?.LongLength ?? 0) + (clip.ProtectedContent?.LongLength ?? 0) +
        Encoding.UTF8.GetByteCount((clip.TextContent ?? "") + (clip.HtmlContent ?? "") +
            (clip.RtfContent ?? "") + (clip.FilePathsJson ?? "") + (clip.OcrText ?? ""));
}
