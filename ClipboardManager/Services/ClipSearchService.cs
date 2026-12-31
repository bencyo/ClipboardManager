using ClipboardManager.Data;
using ClipboardManager.Models;
using Microsoft.EntityFrameworkCore;

namespace ClipboardManager.Services;

public sealed record ClipQuery(string? Filter = null, int? GroupId = null, string? Text = null,
    string? Source = null, DateTime? After = null, DateTime? Before = null,
    bool ContextFilterActive = false, string? ExternalContext = null);
public sealed record HistoryStats(int Count, long ContentBytes, long DatabaseBytes);

public class ClipSearchService
{
    private readonly ClipboardDbContext _factory;
    public ClipSearchService(ClipboardDbContext db) => _factory = db;
    private static string Pattern(string text) => "%" + text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
    private static IQueryable<ClipEntry> Filter(IQueryable<ClipEntry> query, ClipQuery options)
    {
        query = options.Filter switch
        {
            "Favorites" => query.Where(c => c.IsFavorite), "Important" => query.Where(c => c.IsImportant),
            "Temp" => query.Where(c => c.IsTemp),
            "Text" => query.Where(c => c.ContentType == ClipContentType.Text || c.ContentType == ClipContentType.Html),
            "Images" => query.Where(c => c.ContentType == ClipContentType.Image),
            "Files" => query.Where(c => c.ContentType == ClipContentType.File),
            "Links" => query.Where(c => c.TextContent != null && (c.TextContent.Contains("http://") || c.TextContent.Contains("https://") || c.TextContent.Contains("www."))),
            "Hotkeys" => query.Where(c => c.Hotkey != null && c.Hotkey != ""),
            "Group" when options.GroupId.HasValue => query.Where(c => c.GroupId == options.GroupId), _ => query
        };
        if (!string.IsNullOrWhiteSpace(options.Text))
        {
            var pattern = Pattern(options.Text);
            query = query.Where(c => EF.Functions.Like(c.TextContent ?? "", pattern, "\\") ||
                EF.Functions.Like(c.Description ?? "", pattern, "\\") || EF.Functions.Like(c.OcrText ?? "", pattern, "\\"));
        }
        if (!string.IsNullOrWhiteSpace(options.Source))
        {
            var pattern = Pattern(options.Source);
            query = query.Where(c => EF.Functions.Like(c.SourceApplication ?? "", pattern, "\\"));
        }
        if (options.After.HasValue) query = query.Where(c => c.LastCapturedAt >= options.After);
        if (options.Before.HasValue) query = query.Where(c => c.LastCapturedAt < options.Before);
        // Context filter: pre-filter to entries that have a ContextFilter value set.
        // Fine-grained token matching happens in-memory in the ViewModel after materialisation.
        if (options.ContextFilterActive && !string.IsNullOrWhiteSpace(options.ExternalContext))
            query = query.Where(c => c.ContextFilter != null && c.ContextFilter != "");
        return query;
    }

    public List<ClipEntry> Query(ClipQuery options, int count = 100, int offset = 0)
    {
        using var db = _factory.Create();
        // List rows contain bounded previews, never the full original image or protected payload.
        return Filter(db.Clips.AsNoTracking(), options).OrderByDescending(c => c.IsPinned)
            .ThenByDescending(c => c.LastActivityAt).ThenByDescending(c => c.Id).Skip(offset).Take(Math.Clamp(count, 1, 1000))
            .Select(c => new ClipEntry
            {
                Id = c.Id, ContentType = c.ContentType, TextContent = c.TextContent == null ? null : c.TextContent.Substring(0, 500),
                Description = c.Description, SourceApplication = c.SourceApplication, GroupId = c.GroupId,
                CreatedAt = c.CreatedAt, LastCapturedAt = c.LastCapturedAt, LastActivityAt = c.LastActivityAt,
                LastUsedAt = c.LastUsedAt, PasteCount = c.PasteCount, SizeBytes = c.SizeBytes,
                IsPinned = c.IsPinned, IsFavorite = c.IsFavorite, IsImportant = c.IsImportant, IsTemp = c.IsTemp,
                NeverDelete = c.NeverDelete, IsPassword = c.IsPassword, Hotkey = c.Hotkey, Tags = c.Tags,
                IsSnippet = c.IsSnippet, ExpiresAt = c.ExpiresAt, ContextFilter = c.ContextFilter,
                BlobContent = c.ThumbnailContent, IsSummary = true
            }).ToList();
    }
    public int Count(ClipQuery options) { using var db = _factory.Create(); return Filter(db.Clips, options).Count(); }
    public List<ClipEntry> QueryClips(string? filterMode, int? groupId, string? searchText, int count = 100, int offset = 0) => Query(new(filterMode, groupId, searchText), count, offset);
    public List<ClipEntry> GetRecent(int count = 50, int offset = 0) => Query(new(), count, offset);
    public List<ClipEntry> Search(string query, int count = 50) => Query(new(Text: query), count);
    public List<ClipEntry> GetByType(ClipContentType type, int count = 50) => Query(new(Filter: type switch { ClipContentType.Image => "Images", ClipContentType.File => "Files", _ => "Text" }), count);
    public List<ClipEntry> GetByGroup(int groupId, int count = 50) => Query(new("Group", groupId), count);
    public List<ClipEntry> GetFavorites() => Query(new("Favorites"), 1000);
    public List<ClipEntry> GetImportant() => Query(new("Important"), 1000);
    public List<ClipEntry> GetTemp() => Query(new("Temp"), 1000);
    public List<ClipEntry> GetLinks(int count = 50) => Query(new("Links"), count);
    public int GetTotalCount() { using var db = _factory.Create(); return db.Clips.Count(); }

    public ClipEntry? GetById(int id)
    {
        using var db = _factory.Create();
        var clip = db.Clips.AsNoTracking().FirstOrDefault(c => c.Id == id);
        if (clip != null) ContentProtectionService.Reveal(clip);
        return clip;
    }
    public ClipEntry? GetByHotkey(string hotkey)
    {
        using var db = _factory.Create();
        var id = db.Clips.Where(c => c.Hotkey == hotkey).Select(c => (int?)c.Id).FirstOrDefault();
        return id.HasValue ? GetById(id.Value) : null;
    }
    public List<ClipEntry> GetWithHotkeys(int limit = 100) => Query(new("Hotkeys"), limit);

    public void SaveChanges(ClipEntry clip)
    {
        using var db = _factory.Create();
        using var transaction = db.Database.BeginTransaction();
        var stored = db.Clips.Find(clip.Id) ?? throw new InvalidOperationException(LocalizationManager.Instance["Error_ClipNoLongerInArchive"]);
        var wasSensitive = stored.IsPassword;
        stored.IsPinned = clip.IsPinned; stored.IsFavorite = clip.IsFavorite; stored.IsImportant = clip.IsImportant;
        stored.IsTemp = clip.IsTemp; stored.NeverDelete = clip.NeverDelete; stored.Description = clip.Description;
        stored.Tags = clip.Tags; stored.IsSnippet = clip.IsSnippet; stored.ExpiresAt = clip.ExpiresAt;
        stored.ContextFilter = clip.ContextFilter;
        if (stored.Hotkey != clip.Hotkey && !string.IsNullOrWhiteSpace(clip.Hotkey))
            db.Clips.Where(c => c.Hotkey == clip.Hotkey && c.Id != clip.Id).ExecuteUpdate(s => s.SetProperty(c => c.Hotkey, (string?)null));
        stored.Hotkey = clip.Hotkey;
        if (wasSensitive != clip.IsPassword)
        {
            ContentProtectionService.Reveal(stored); stored.IsPassword = clip.IsPassword;
            stored.ContentHash = ContentIdentity.Compute(stored);
            ContentProtectionService.Protect(stored, db); stored.SizeBytes = ContentIdentity.Size(stored);
        }
        db.SaveChanges(); transaction.Commit();
    }

    public void SaveProperties(ClipEntry clip, string? description, bool password, string? hotkey, string? text,
        string? contextFilter = null)
    {
        using var db = _factory.Create();
        using var transaction = db.Database.BeginTransaction();
        var stored = db.Clips.Find(clip.Id) ?? throw new InvalidOperationException(LocalizationManager.Instance["Error_ClipNoLongerInArchive"]);
        ContentProtectionService.Reveal(stored);
        stored.Description = description; stored.IsPassword = password;
        stored.ContextFilter = string.IsNullOrWhiteSpace(contextFilter) ? null : contextFilter.Trim();
        if (stored.Hotkey != hotkey && !string.IsNullOrWhiteSpace(hotkey))
            db.Clips.Where(c => c.Hotkey == hotkey && c.Id != clip.Id).ExecuteUpdate(s => s.SetProperty(c => c.Hotkey, (string?)null));
        stored.Hotkey = string.IsNullOrWhiteSpace(hotkey) ? null : hotkey;
        if (stored.ContentType != ClipContentType.Image && stored.TextContent != text)
        {
            stored.TextContent = text; stored.HtmlContent = stored.RtfContent = stored.FilePathsJson = null;
            stored.ContentType = ClipContentType.Text;
        }
        stored.ContentHash = ContentIdentity.Compute(stored);
        ContentProtectionService.Protect(stored, db); stored.SizeBytes = ContentIdentity.Size(stored);
        db.SaveChanges(); transaction.Commit();
    }

    public void RecordPaste(int id)
    {
        using var db = _factory.Create(); var now = DateTime.UtcNow;
        db.Clips.Where(c => c.Id == id).ExecuteUpdate(s => s.SetProperty(c => c.PasteCount, c => c.PasteCount + 1)
            .SetProperty(c => c.LastUsedAt, now).SetProperty(c => c.LastActivityAt, now));
    }
    public void SaveOcr(int id, string text)
    {
        using var db = _factory.Create();
        var clip = db.Clips.AsNoTracking().Where(c => c.Id == id && !c.IsPassword)
            .Select(c => new { c.OcrText }).FirstOrDefault();
        if (clip == null) return;
        var delta = (long)System.Text.Encoding.UTF8.GetByteCount(text) - System.Text.Encoding.UTF8.GetByteCount(clip.OcrText ?? "");
        // Recheck privacy at write time: a user may protect the clip while OCR is running.
        // The old value also prevents concurrent OCR results from corrupting the byte count.
        db.Clips.Where(c => c.Id == id && !c.IsPassword && c.OcrText == clip.OcrText)
            .ExecuteUpdate(s => s.SetProperty(c => c.OcrText, text).SetProperty(c => c.SizeBytes, c => c.SizeBytes + delta));
    }
    public void Delete(ClipEntry clip) { using var db = _factory.Create(); db.Clips.Where(c => c.Id == clip.Id).ExecuteDelete(); }
    public void ClearHotkey(string hotkey) { using var db = _factory.Create(); db.Clips.Where(c => c.Hotkey == hotkey).ExecuteUpdate(s => s.SetProperty(c => c.Hotkey, (string?)null)); }
    private static IQueryable<ClipEntry> Disposable(IQueryable<ClipEntry> clips) => clips.Where(c => !c.IsPinned && !c.IsFavorite && !c.IsImportant && !c.NeverDelete && c.GroupId == null);
    public int CleanupOldClips(int daysOld)
    {
        if (daysOld < 0) throw new ArgumentOutOfRangeException(nameof(daysOld));
        if (daysOld == 0) return 0;
        using var db = _factory.Create(); var cutoff = DateTime.UtcNow.AddDays(-daysOld);
        return Disposable(db.Clips).Where(c => c.LastCapturedAt < cutoff).ExecuteDelete();
    }
    public int TrimToMaxCount(int maxCount)
    {
        if (maxCount < 1) throw new ArgumentOutOfRangeException(nameof(maxCount));
        using var db = _factory.Create(); var excess = db.Clips.Count() - maxCount;
        if (excess <= 0) return 0;
        var ids = Disposable(db.Clips).OrderBy(c => c.LastActivityAt).ThenBy(c => c.Id).Take(excess).Select(c => c.Id).ToList();
        return db.Clips.Where(c => ids.Contains(c.Id)).ExecuteDelete();
    }
    public int EnforceRetention(AppSettings settings)
    {
        settings.Validate();
        using var db = _factory.Create(); using var transaction = db.Database.BeginTransaction();
        var now = DateTime.UtcNow;
        var removed = db.Clips.Where(c => !c.NeverDelete && c.ExpiresAt != null && c.ExpiresAt <= now).ExecuteDelete();
        if (settings.AutoDeleteDays > 0)
        {
            var cutoff = now.AddDays(-settings.AutoDeleteDays);
            removed += Disposable(db.Clips).Where(c => c.LastCapturedAt < cutoff).ExecuteDelete();
        }
        var count = db.Clips.Count(); var bytes = db.Clips.Sum(c => (long?)c.SizeBytes) ?? 0;
        var limit = settings.MaxHistorySizeMb * 1024L * 1024;
        if (count > settings.MaxClipCount || bytes > limit)
        {
            var candidates = Disposable(db.Clips).OrderBy(c => c.LastActivityAt).ThenBy(c => c.Id).Select(c => new { c.Id, c.SizeBytes }).ToList();
            var ids = new List<int>();
            foreach (var clip in candidates)
            {
                if (count <= settings.MaxClipCount && bytes <= limit) break;
                ids.Add(clip.Id); count--; bytes -= clip.SizeBytes;
            }
            foreach (var batch in ids.Chunk(500)) removed += db.Clips.Where(c => batch.Contains(c.Id)).ExecuteDelete();
        }
        transaction.Commit(); return removed;
    }
    public HistoryStats GetStats()
    {
        using var db = _factory.Create();
        long size = 0;
        foreach (var suffix in new[] { "", "-wal", "-shm" }) { var file = new System.IO.FileInfo(db.DbPath + suffix); if (file.Exists) size += file.Length; }
        return new(db.Clips.Count(), db.Clips.Sum(c => (long?)c.SizeBytes) ?? 0, size);
    }
    public int DeleteMatching(ClipQuery query)
    {
        using var db = _factory.Create(); return Filter(db.Clips, query).Where(c => !c.NeverDelete).ExecuteDelete();
    }
    public Task CompactAsync() => Task.Run(() => { using var db = _factory.Create(); db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE)"); db.Database.ExecuteSqlRaw("VACUUM"); });
}
