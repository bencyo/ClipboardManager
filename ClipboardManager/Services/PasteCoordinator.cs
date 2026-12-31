using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using ClipboardManager.Models;
using DataObject = System.Windows.DataObject;
using DataFormats = System.Windows.DataFormats;
using TextDataFormat = System.Windows.TextDataFormat;

namespace ClipboardManager.Services;

public static class ClipboardPayload
{
    public const string OwnFormat = "ClipboardManager.OwnPaste.v1";
    public static DataObject Create(ClipEntry clip, bool plainText = false, string? transformed = null)
    {
        var data = new DataObject();
        data.SetData(OwnFormat, "1");
        if (clip.IsPassword)
        {
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream([0, 0, 0, 0]));
            data.SetData("CanIncludeInClipboardHistory", new MemoryStream([0, 0, 0, 0]));
            data.SetData("CanUploadToCloudClipboard", new MemoryStream([0, 0, 0, 0]));
        }
        if (clip.ContentType == ClipContentType.Image && !plainText)
        {
            if (clip.BlobContent is not { Length: > 0 }) throw new InvalidDataException(LocalizationManager.Instance["Error_ImageNoData"]);
            ImagePayload.Validate(clip.BlobContent);
            data.SetImage(ImagePayload.Decode(clip.BlobContent));
        }
        else if (clip.ContentType == ClipContentType.File && !plainText)
        {
            var files = ContentIdentity.GetFiles(clip);
            if (files.Length == 0) throw new InvalidDataException(LocalizationManager.Instance["Error_ClipNoFilePaths"]);
            var paths = new StringCollection();
            paths.AddRange(files);
            data.SetFileDropList(paths);
        }
        else
        {
            var text = transformed ?? clip.TextContent;
            if (text == null) throw new InvalidDataException(LocalizationManager.Instance["Error_ClipNoText"]);
            data.SetText(text, TextDataFormat.UnicodeText);
            if (!plainText)
            {
                if (clip.BlobContent is { Length: > 0 })
                { ImagePayload.Validate(clip.BlobContent); data.SetImage(ImagePayload.Decode(clip.BlobContent)); }
                if (!string.IsNullOrEmpty(clip.HtmlContent)) data.SetData(DataFormats.Html, clip.HtmlContent);
                if (!string.IsNullOrEmpty(clip.RtfContent)) data.SetData(DataFormats.Rtf, clip.RtfContent);
            }
        }
        return data;
    }
}

public interface IPasteBackend
{
    Task WriteAsync(DataObject payload, CancellationToken token);
    Task SendAsync(IntPtr target, CancellationToken token);
}

public sealed class WindowsPasteBackend : IPasteBackend
{
    public async Task WriteAsync(DataObject payload, CancellationToken token)
    {
        for (int attempt = 0; ; attempt++)
        {
            token.ThrowIfCancellationRequested();
            try { System.Windows.Clipboard.SetDataObject(payload, true); return; }
            catch (COMException) when (attempt < 4) { await Task.Delay(50 * (attempt + 1), token); }
        }
    }
    public Task SendAsync(IntPtr target, CancellationToken token) => PasteService.SendPasteAsync(target, token);
}

/// <summary>One shared gate for every clipboard write and paste path, including the image editor.</summary>
public sealed class PasteCoordinator
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly IPasteBackend _backend;
    private readonly ClipboardMonitorService? _monitor;
    public bool IsPasting { get; private set; }
    public PasteCoordinator(IPasteBackend? backend = null, ClipboardMonitorService? monitor = null)
    {
        _backend = backend ?? new WindowsPasteBackend();
        _monitor = monitor;
    }

    public async Task PasteAsync(IReadOnlyList<ClipEntry> clips, IntPtr target, Action? hide = null,
        bool plainText = false, string? separator = null, Action<ClipEntry>? pasted = null,
        CancellationToken token = default)
    {
        await _gate.WaitAsync(token);
        using var suppression = _monitor?.Suppress();
        try
        {
            IsPasting = true;
            if (clips.Count == 0) return;
            if (clips.Sum(c => (c.BlobContent?.LongLength ?? 0) + 2L * ((c.TextContent?.Length ?? 0) + (c.HtmlContent?.Length ?? 0) + (c.RtfContent?.Length ?? 0))) > 128L * 1024 * 1024)
                throw new InvalidOperationException(LocalizationManager.Instance["Error_SelectionTooLarge"]);
            long pixels = 0;
            foreach (var clip in clips.Where(c => c.BlobContent is { Length: > 0 }))
            {
                pixels += ImagePayload.PixelCount(clip.BlobContent!);
                if (pixels * 4 > 256L * 1024 * 1024) throw new InvalidOperationException(LocalizationManager.Instance["Error_SelectionTooManyImages"]);
            }
            // Prepare every payload before touching the clipboard, so a corrupt later image cannot produce a partial paste.
            var combine = separator != null || clips.Count > 1 && clips.All(c =>
                c.ContentType == ClipContentType.Text && c.HtmlContent == null && c.RtfContent == null && c.BlobContent == null);
            DataObject[] payloads;
            if (combine)
            {
                if (clips.Any(c => c.ContentType == ClipContentType.Image || c.TextContent == null))
                    throw new InvalidOperationException(LocalizationManager.Instance["Error_TextCompositionRequiresText"]);
                payloads = [ClipboardPayload.Create(new ClipEntry
                {
                    ContentType = ClipContentType.Text,
                    TextContent = string.Join(separator ?? Environment.NewLine, clips.Select(c => c.TextContent)),
                    IsPassword = clips.Any(c => c.IsPassword)
                }, true)];
            }
            else payloads = clips.Select(c => ClipboardPayload.Create(c, plainText)).ToArray();
            hide?.Invoke();
            await Task.Delay(100, token);
            for (var i = 0; i < payloads.Length; i++)
            {
                await _backend.WriteAsync(payloads[i], token);
                await _backend.SendAsync(target, token);
                if (!combine) pasted?.Invoke(clips[i]);
                // No target API acknowledges consumption of the clipboard. Sequential mixed pastes are best effort.
                if (i < payloads.Length - 1) await Task.Delay(400, token);
            }
            if (combine) foreach (var clip in clips) pasted?.Invoke(clip);
        }
        finally { IsPasting = false; _gate.Release(); }
    }

    public async Task CopyAsync(ClipEntry clip, CancellationToken token = default, bool saveToHistory = false)
    {
        await _gate.WaitAsync(token);
        using var suppression = _monitor?.Suppress();
        try
        {
            await _backend.WriteAsync(ClipboardPayload.Create(clip), token);
            if (saveToHistory && !clip.IsPassword && _monitor != null)
            {
                var image = clip.BlobContent == null ? null : ImagePayload.Decode(clip.BlobContent);
                var snapshot = new ClipboardSnapshot(clip.ContentType, clip.TextContent, clip.HtmlContent, clip.RtfContent,
                    clip.ContentType == ClipContentType.File ? ContentIdentity.GetFiles(clip) : null, image, "ClipboardManager");
                await Task.Run(() => _monitor.ProcessSnapshotAsync(snapshot, token), token);
            }
        }
        finally { _gate.Release(); }
    }
}
