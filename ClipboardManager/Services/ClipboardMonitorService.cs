using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using System.Collections.Concurrent;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ClipboardManager.Data;
using ClipboardManager.Helpers;
using ClipboardManager.Models;
using Microsoft.EntityFrameworkCore;
using Clipboard = System.Windows.Clipboard;
using DataFormats = System.Windows.DataFormats;
using IDataObject = System.Windows.IDataObject;

namespace ClipboardManager.Services;

public sealed record ClipboardSnapshot(ClipContentType Type, string? Text, string? Html = null, string? Rtf = null,
    string[]? Files = null, BitmapSource? Image = null, string? Source = null);

public class ClipboardMonitorService : IDisposable
{
    private readonly ClipboardDbContext _factory;
    private AppSettings _settings;
    private readonly Channel<ClipboardSnapshot> _queue = Channel.CreateBounded<ClipboardSnapshot>(new BoundedChannelOptions(16) { FullMode = BoundedChannelFullMode.Wait, SingleReader = true });
    private long _queuedBytes;
    private const long QueueMemoryLimit = 256L * 1024 * 1024;
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _worker;
    private readonly Channel<int> _ocrQueue = Channel.CreateBounded<int>(new BoundedChannelOptions(32) { SingleReader = true });
    private readonly ConcurrentDictionary<int, byte> _ocrPending = new();
    private readonly Task _ocrWorker;
    private readonly SemaphoreSlim _writes = new(1, 1);
    private IntPtr _handle;
    private HwndSource? _source;
    private bool _disposed;
    private int _captureVersion;
    private int _suppression;
    private long _pausedUntilTicks;
    public bool IsSuppressed { get => Volatile.Read(ref _suppression) > 0; set => Interlocked.Exchange(ref _suppression, value ? 1 : 0); }
    public bool IsPaused => Volatile.Read(ref _pausedUntilTicks) > DateTime.UtcNow.Ticks;
    public DateTime? PausedUntil => IsPaused ? new DateTime(Volatile.Read(ref _pausedUntilTicks), DateTimeKind.Utc) : null;
    public event EventHandler<ClipEntry>? ClipCaptured;
    public event EventHandler? HistoryChanged;
    public event EventHandler<string>? StatusChanged;

    public ClipboardMonitorService(ClipboardDbContext db, AppSettings? settings = null)
    {
        _factory = db; _settings = SettingsService.Clone(settings ?? new());
        _worker = Task.Run(ConsumeAsync);
        _ocrWorker = Task.Run(ConsumeOcrAsync);
    }
    public void UpdateSettings(AppSettings settings) { settings.Validate(); _settings = SettingsService.Clone(settings); }
    public void Pause(TimeSpan? duration)
    {
        Volatile.Write(ref _pausedUntilTicks, duration.HasValue ? DateTime.UtcNow.Add(duration.Value).Ticks : DateTime.MaxValue.Ticks);
        StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_CapturePaused"]);
    }
    public void Resume()
    {
        Volatile.Write(ref _pausedUntilTicks, 0);
        StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_CaptureResumed"]);
    }
    public IDisposable Suppress()
    {
        Interlocked.Increment(ref _suppression);
        return new ActionScope(() => Interlocked.Decrement(ref _suppression));
    }
    public void Start(IntPtr windowHandle)
    {
        _handle = windowHandle; _source = HwndSource.FromHwnd(windowHandle); _source?.AddHook(WndProc);
        if (!NativeMethods.AddClipboardFormatListener(windowHandle)) throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error(), LocalizationManager.Instance["Error_ClipboardListenerRegistrationFailed"]);
    }
    public void Stop()
    {
        if (_handle != IntPtr.Zero) { NativeMethods.RemoveClipboardFormatListener(_handle); _source?.RemoveHook(WndProc); _handle = IntPtr.Zero; }
    }
    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == NativeMethods.WM_CLIPBOARDUPDATE) { _ = ReadClipboardAsync(++_captureVersion); handled = true; }
        return IntPtr.Zero;
    }
    private async Task ReadClipboardAsync(int version)
    {
        if (_disposed || IsPaused) return;
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (_disposed || version != _captureVersion || IsPaused) return;
            try
            {
                var data = Clipboard.GetDataObject();
                if (data == null || data.GetDataPresent(ClipboardPayload.OwnFormat, false)) return;
                var snapshot = ReadSnapshot(data, _settings, GetSourceApplication());
                if (snapshot != null) TryQueueSnapshot(snapshot);
                return;
            }
            catch (COMException) when (attempt < 4) { await Task.Delay(40 * (attempt + 1)); }
            catch (Exception ex) { LogService.Error("Lettura clipboard non riuscita", ex); StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_ClipboardReadFailed"]); return; }
        }
    }

    public static bool RequestsPrivacy(IDataObject data) => data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing", false) ||
        IsZero(data, "CanIncludeInClipboardHistory");
    private static bool IsZero(IDataObject data, string format)
    {
        if (!data.GetDataPresent(format, false)) return false;
        var value = data.GetData(format, false);
        return value switch
        {
            int number => number == 0, uint number => number == 0,
            byte[] bytes when bytes.Length >= 4 => BitConverter.ToUInt32(bytes) == 0,
            MemoryStream stream when stream.Length >= 4 => BitConverter.ToUInt32(stream.ToArray()) == 0, _ => false
        };
    }
    public static ClipboardSnapshot? ReadSnapshot(IDataObject data, AppSettings settings, string? source = null)
    {
        if (data.GetDataPresent(ClipboardPayload.OwnFormat, false)) return null;
        if (settings.RespectClipboardPrivacy && RequestsPrivacy(data)) return null;
        if (settings.ExcludedApplications.Split(['\r', '\n', ';', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(app => MatchApplication(source, app))) return null;
        if (data.GetDataPresent(DataFormats.FileDrop))
        {
            var files = data.GetData(DataFormats.FileDrop) as string[];
            if (files is not { Length: > 0 }) return null;
            return new(ClipContentType.File, string.Join(Environment.NewLine, files), Files: files.ToArray(), Source: source);
        }
        var text = data.GetData(DataFormats.UnicodeText) as string ?? data.GetData(DataFormats.Text) as string;
        var html = data.GetDataPresent(DataFormats.Html) ? data.GetData(DataFormats.Html) as string : null;
        var rtf = data.GetDataPresent(DataFormats.Rtf) ? data.GetData(DataFormats.Rtf) as string : null;
        BitmapSource? stable = null;
        if (settings.CaptureImages && data.GetDataPresent(DataFormats.Bitmap) && data.GetData(DataFormats.Bitmap) is BitmapSource image
            && (long)image.PixelWidth * image.PixelHeight <= ImagePayload.MaxPixels)
        { stable = image.IsFrozen ? image : image.Clone(); if (!stable.IsFrozen) stable.Freeze(); }
        if (!string.IsNullOrEmpty(text) || !string.IsNullOrEmpty(html) || !string.IsNullOrEmpty(rtf))
        {
            if (Encoding.UTF8.GetByteCount((text ?? "") + (html ?? "") + (rtf ?? "")) > settings.MaxTextSizeKb * 1024L) return null;
            return new(string.IsNullOrEmpty(html) ? ClipContentType.Text : ClipContentType.Html, text ?? "", html, rtf, Image: stable, Source: source);
        }
        if (stable == null) return null;
        return new(ClipContentType.Image, null, Image: stable, Source: source);
    }
    private static long SnapshotSize(ClipboardSnapshot snapshot) => (snapshot.Image == null ? 0 :
        ((long)snapshot.Image.PixelWidth * Math.Max(32, snapshot.Image.Format.BitsPerPixel) + 7) / 8 * snapshot.Image.PixelHeight) +
        2L * ((snapshot.Text?.Length ?? 0) + (snapshot.Html?.Length ?? 0) + (snapshot.Rtf?.Length ?? 0) + (snapshot.Files?.Sum(f => (long)f.Length) ?? 0));
    public bool TryQueueSnapshot(ClipboardSnapshot snapshot)
    {
        if (_disposed || IsPaused) return false;
        var size = SnapshotSize(snapshot);
        if (Interlocked.Add(ref _queuedBytes, size) <= QueueMemoryLimit && _queue.Writer.TryWrite(snapshot)) return true;
        Interlocked.Add(ref _queuedBytes, -size);
        StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_QueueFullCopyDropped"]);
        return false;
    }
    public static bool MatchApplication(string? source, string pattern)
    {
        var expression = "^" + System.Text.RegularExpressions.Regex.Escape(Path.GetFileNameWithoutExtension(pattern)).Replace("\\*", ".*").Replace("\\?", ".") + "$";
        return System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileNameWithoutExtension(source ?? ""), expression,
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant,
            TimeSpan.FromMilliseconds(100));
    }
    private async Task ConsumeAsync()
    {
        try
        {
            await foreach (var snapshot in _queue.Reader.ReadAllAsync(_stop.Token))
                try { await ProcessSnapshotAsync(snapshot, _stop.Token); }
                catch (OperationCanceledException) when (_stop.IsCancellationRequested) { break; }
                catch (Exception ex) { LogService.Error("Archiviazione clipboard non riuscita", ex); StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_CopyNotArchived"]); }
                finally { Interlocked.Add(ref _queuedBytes, -SnapshotSize(snapshot)); }
        }
        catch (OperationCanceledException) { }
    }
    public async Task<ClipEntry?> ProcessSnapshotAsync(ClipboardSnapshot snapshot, CancellationToken token = default)
    {
        var settings = _settings;
        if (IsPaused || _disposed) return null;
        if (settings.ExcludedApplications.Split(['\r', '\n', ';', ','], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(app => MatchApplication(snapshot.Source, app))) return null;
        var rules = settings.CaptureRules.Where(rule => (string.IsNullOrWhiteSpace(rule.Application) || MatchApplication(snapshot.Source, rule.Application)) &&
            (!rule.ContentType.HasValue || rule.ContentType == snapshot.Type)).ToList();
        if (rules.Any(r => r.Exclude)) return null;
        if (snapshot.Type == ClipContentType.Image && !settings.CaptureImages) return null;
        var clip = new ClipEntry { ContentType = snapshot.Type, TextContent = snapshot.Text, HtmlContent = snapshot.Html,
            RtfContent = snapshot.Rtf, SourceApplication = snapshot.Source,
            FilePathsJson = snapshot.Files == null ? null : JsonSerializer.Serialize(snapshot.Files) };
        if (snapshot.Image != null && settings.CaptureImages)
        {
            clip.BlobContent = ImagePayload.Encode(snapshot.Image);
            if (settings.MaxImageSizeKb > 0 && clip.BlobContent.Length > settings.MaxImageSizeKb * 1024L) return null;
            clip.ThumbnailContent = ImagePayload.Encode(snapshot.Image, 96);
            if (snapshot.Type == ClipContentType.Image) clip.TextContent = LocalizationManager.Instance.Format("Clip_ImagePlaceholder", snapshot.Image.PixelWidth, snapshot.Image.PixelHeight);
        }
        if (ContentIdentity.Size(clip) > 64 * 1024L * 1024 ||
            Encoding.UTF8.GetByteCount((clip.TextContent ?? "") + (clip.HtmlContent ?? "") + (clip.RtfContent ?? "") + (clip.FilePathsJson ?? "")) > settings.MaxTextSizeKb * 1024L) return null;
        clip.ContentHash = ContentIdentity.Compute(clip); clip.SizeBytes = ContentIdentity.Size(clip);
        foreach (var rule in rules)
        {
            if (rule.RetentionMinutes > 0) clip.ExpiresAt = DateTime.UtcNow.AddMinutes(rule.RetentionMinutes);
        }
        await _writes.WaitAsync(token);
        try
        {
            using var db = _factory.Create(); using var transaction = db.Database.BeginTransaction();
            var sensitiveHash = db.SensitiveHash(clip.ContentHash);
            var existing = db.Clips.FirstOrDefault(c => c.ContentHash == clip.ContentHash || c.ContentHash == sensitiveHash);
            if (existing != null)
            {
                existing.LastCapturedAt = existing.LastActivityAt = DateTime.UtcNow; existing.SourceApplication = clip.SourceApplication;
                if (!existing.IsPassword && clip.OcrText != null) existing.OcrText = clip.OcrText;
                db.SaveChanges(); transaction.Commit(); clip = existing;
            }
            else
            {
                var groupName = rules.LastOrDefault(r => !string.IsNullOrWhiteSpace(r.Group))?.Group.Trim();
                if (!string.IsNullOrEmpty(groupName))
                {
                    var group = db.Groups.FirstOrDefault(g => g.Name.ToLower() == groupName.ToLower());
                    if (group == null) { group = new ClipGroup { Name = groupName }; db.Groups.Add(group); }
                    clip.Group = group;
                }
                var protectedBytes = db.Clips.Where(c => c.NeverDelete || c.IsPinned || c.IsFavorite || c.IsImportant || c.GroupId != null).Sum(c => (long?)c.SizeBytes) ?? 0;
                if (clip.SizeBytes + protectedBytes > settings.MaxHistorySizeMb * 1024L * 1024)
                { StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_ProtectedClipsSpaceLimit"]); return null; }
                db.Clips.Add(clip); db.SaveChanges(); transaction.Commit();
            }
            transaction.Dispose();
            new ClipSearchService(_factory).EnforceRetention(settings);
            if (!db.Clips.AsNoTracking().Any(c => c.Id == clip.Id)) return null;
            if (settings.IndexImageText && clip.ContentType == ClipContentType.Image && !clip.IsPassword && clip.OcrText == null)
                QueueOcr(clip.Id);
            clip.Group = null; clip.BlobContent = clip.ThumbnailContent; clip.ProtectedContent = null; clip.IsSummary = true;
            ClipCaptured?.Invoke(this, clip); return clip;
        }
        finally { _writes.Release(); }
    }
    private void QueueOcr(int id)
    {
        if (!_ocrPending.TryAdd(id, 0)) return;
        if (!_ocrQueue.Writer.TryWrite(id))
        {
            _ocrPending.TryRemove(id, out _);
            StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_ImageSavedOcrQueueFull"]);
        }
    }
    public async Task<int> IndexExistingImagesAsync()
    {
        var ids = await Task.Run(() => { using var db = _factory.Create(); return db.Clips.Where(c => c.ContentType == ClipContentType.Image && !c.IsPassword && c.OcrText == null).Select(c => c.Id).ToList(); });
        var queued = 0;
        foreach (var id in ids)
        {
            if (!_ocrPending.TryAdd(id, 0)) continue;
            try { await _ocrQueue.Writer.WriteAsync(id, _stop.Token); queued++; }
            catch { _ocrPending.TryRemove(id, out _); throw; }
        }
        return queued;
    }
    private async Task ConsumeOcrAsync()
    {
        try
        {
            await foreach (var id in _ocrQueue.Reader.ReadAllAsync(_stop.Token))
            {
                try
                {
                    byte[]? bytes;
                    using (var db = _factory.Create())
                        bytes = db.Clips.AsNoTracking().Where(c => c.Id == id && !c.IsPassword && c.ContentType == ClipContentType.Image)
                            .Select(c => c.BlobContent).FirstOrDefault();
                    if (bytes == null) continue;
                    var text = await OcrService.ExtractTextAsync(bytes, _settings.OcrLanguage);
                    _stop.Token.ThrowIfCancellationRequested();
                    var search = new ClipSearchService(_factory); search.SaveOcr(id, text ?? "");
                    HistoryChanged?.Invoke(this, EventArgs.Empty);
                }
                catch (OperationCanceledException) when (_stop.IsCancellationRequested) { break; }
                catch (Exception ex) { LogService.Warn($"Indicizzazione OCR non disponibile: {ex.GetType().Name}."); StatusChanged?.Invoke(this, LocalizationManager.Instance["Status_ImageSavedOcrUnavailable"]); }
                finally { _ocrPending.TryRemove(id, out _); }
            }
        }
        catch (OperationCanceledException) { }
    }
    private static string? GetSourceApplication()
    {
        try
        {
            var hwnd = NativeMethods.GetClipboardOwner(); if (hwnd == IntPtr.Zero) hwnd = NativeMethods.GetForegroundWindow();
            NativeMethods.GetWindowThreadProcessId(hwnd, out var id); using var process = Process.GetProcessById((int)id); return process.ProcessName;
        }
        catch { return null; }
    }
    public void Dispose()
    {
        if (_disposed) return; _disposed = true; Stop(); _queue.Writer.TryComplete(); _ocrQueue.Writer.TryComplete();
        _stop.Cancel();
        Task.WaitAll([_worker, _ocrWorker], TimeSpan.FromSeconds(3));
    }
    private sealed class ActionScope(Action action) : IDisposable { private Action? _action = action; public void Dispose() => Interlocked.Exchange(ref _action, null)?.Invoke(); }
}
