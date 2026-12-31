using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using ClipboardManager.Data;
using ClipboardManager.Models;
using Microsoft.EntityFrameworkCore;

namespace ClipboardManager.Services;

public class ExportImportService(ClipboardDbContext factory)
{
    private const long MaxImportBytes = 512L * 1024 * 1024;
    private const int MaxEncryptedBytes = 128 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true, MaxDepth = 16 };

    private ExportData Snapshot(bool sensitive, IReadOnlyCollection<int>? ids = null)
    {
        using var db = factory.Create();
        var query = db.Clips.AsNoTracking();
        if (!sensitive) query = query.Where(c => !c.IsPassword);
        if (ids != null) query = query.Where(c => ids.Contains(c.Id));
        var data = new ExportData { Version = "2.0", ExportedAt = DateTime.UtcNow,
            Groups = db.Groups.AsNoTracking().Select(g => new ExportGroup { Id = g.Id, Name = g.Name, SortOrder = g.SortOrder }).ToList() };
        foreach (var clip in query.OrderBy(c => c.Id).AsEnumerable())
        {
            if (sensitive) ContentProtectionService.Reveal(clip);
            data.Clips.Add(ExportClip.From(clip));
        }
        return data;
    }

    public Task ExportToJsonAsync(string filePath, IReadOnlyCollection<int>? ids = null) => Task.Run(async () =>
    {
        // JSON is deliberately safe to share: sensitive clips require an encrypted archive.
        await WriteAtomicAsync(filePath, stream => WriteSnapshotAsync(stream, false, ids));
    });

    private Task WriteSnapshotAsync(Stream stream, bool sensitive, IReadOnlyCollection<int>? ids)
    {
        using var db = factory.Create();
        using var transaction = db.Database.BeginTransaction();
        var groups = db.Groups.AsNoTracking().Select(g => new ExportGroup { Id = g.Id, Name = g.Name, SortOrder = g.SortOrder }).ToList();
        using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
        writer.WriteStartObject(); writer.WriteString("Version", "2.0"); writer.WriteString("ExportedAt", DateTime.UtcNow);
        writer.WritePropertyName("Groups"); JsonSerializer.Serialize(writer, groups, JsonOptions);
        writer.WriteStartArray("Clips");
        var clips = db.Clips.AsNoTracking();
        if (!sensitive) clips = clips.Where(c => !c.IsPassword);
        if (ids != null) clips = clips.Where(c => ids.Contains(c.Id));
        foreach (var clip in clips.OrderBy(c => c.Id).AsEnumerable())
        {
            if (sensitive) ContentProtectionService.Reveal(clip);
            JsonSerializer.Serialize(writer, ExportClip.From(clip), JsonOptions); writer.Flush();
            if (stream.Position > MaxImportBytes) throw new InvalidOperationException(LocalizationManager.Instance["Error_ExportExceeds512MB"]);
        }
        writer.WriteEndArray(); writer.WriteEndObject(); writer.Flush(); transaction.Commit();
        return Task.CompletedTask;
    }

    private sealed class BoundedMemoryStream(int limit) : MemoryStream
    {
        public override void Write(byte[] buffer, int offset, int count) { Check(count); base.Write(buffer, offset, count); }
        public override void Write(ReadOnlySpan<byte> buffer) { Check(buffer.Length); base.Write(buffer); }
        private void Check(int count) { if (Position + count > limit) throw new InvalidOperationException(LocalizationManager.Instance["Error_EncryptedBackupExceeds128MB"]); }
        protected override void Dispose(bool disposing) { if (disposing) CryptographicOperations.ZeroMemory(GetBuffer()); base.Dispose(disposing); }
    }

    public Task ExportEncryptedAsync(string filePath, string password, IReadOnlyCollection<int>? ids = null) => Task.Run(async () =>
    {
        if (password.Length < 12) throw new ArgumentException(LocalizationManager.Instance["Error_BackupPasswordMin12"]);
        using var buffer = new BoundedMemoryStream(MaxEncryptedBytes);
        await WriteSnapshotAsync(buffer, true, ids);
        var data = buffer.GetBuffer().AsSpan(0, checked((int)buffer.Length)).ToArray();
        CryptographicOperations.ZeroMemory(buffer.GetBuffer());
        try
        {
            if (data.Length > MaxEncryptedBytes) throw new InvalidOperationException(LocalizationManager.Instance["Error_EncryptedBackupExceeds128MB"]);
            await WriteEncryptedAsync(filePath, data, password);
        }
        finally { CryptographicOperations.ZeroMemory(data); }
    });

    private static async Task WriteEncryptedAsync(string path, byte[] data, string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16); var nonce = RandomNumberGenerator.GetBytes(12);
        var key = Rfc2898DeriveBytes.Pbkdf2(password, salt, 310000, HashAlgorithmName.SHA256, 32);
        var cipher = new byte[data.Length]; var tag = new byte[16];
        try { using var aes = new AesGcm(key, 16); aes.Encrypt(nonce, data, cipher, tag, "ClipboardManager.backup.v1"u8); }
        finally { CryptographicOperations.ZeroMemory(key); }
        await WriteAtomicAsync(path, async stream =>
        {
            await stream.WriteAsync("CLIPBAK1"u8.ToArray()); await stream.WriteAsync(salt);
            await stream.WriteAsync(nonce); await stream.WriteAsync(tag); await stream.WriteAsync(cipher);
        });
    }

    public Task<ImportResult> ImportFromJsonAsync(string filePath, string? password = null) => Task.Run(async () =>
    {
        var file = new FileInfo(filePath);
        if (file.Length > MaxImportBytes) throw new ArgumentException(LocalizationManager.Instance["Error_ImportFileExceeds512MB"]);
        await using var stream = File.OpenRead(filePath);
        var magic = new byte[8]; var read = await stream.ReadAsync(magic); stream.Position = 0;
        ExportData? data;
        if (read == 8 && magic.AsSpan().SequenceEqual("CLIPBAK1"u8))
        {
            if (file.Length > MaxEncryptedBytes + 52 || file.Length < 52) throw new ArgumentException(LocalizationManager.Instance["Error_InvalidProtectedBackupSize"]);
            if (string.IsNullOrEmpty(password)) throw new ArgumentException(LocalizationManager.Instance["Error_EnterBackupPassword"]);
            var all = new byte[checked((int)file.Length)]; await stream.ReadExactlyAsync(all);
            var clear = new byte[all.Length - 52];
            var key = Rfc2898DeriveBytes.Pbkdf2(password, all.AsSpan(8, 16), 310000, HashAlgorithmName.SHA256, 32);
            try
            {
                using var aes = new AesGcm(key, 16);
                aes.Decrypt(all.AsSpan(24, 12), all.AsSpan(52), all.AsSpan(36, 16), clear, "ClipboardManager.backup.v1"u8);
                data = JsonSerializer.Deserialize<ExportData>(clear, JsonOptions);
            }
            finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(clear); }
        }
        else data = await JsonSerializer.DeserializeAsync<ExportData>(stream, JsonOptions);
        return Import(data ?? throw new ArgumentException(LocalizationManager.Instance["Error_InvalidImportFile"]));
    });

    public ImportResult Import(ExportData data)
    {
        if (data.Version is not ("1.0" or "2.0") || data.Groups == null || data.Clips == null || data.Clips.Count > 100000 || data.Groups.Count > 10000)
            throw new ArgumentException(LocalizationManager.Instance["Error_UnsupportedFormatOrVersion"]);
        var prepared = data.Clips.Select(c => c?.ToClip() ?? throw new ArgumentException(LocalizationManager.Instance["Error_InvalidClip"])).ToList();
        foreach (var group in data.Groups)
            if (group == null || string.IsNullOrWhiteSpace(group.Name) || group.Name.Trim().Length > 200) throw new ArgumentException(LocalizationManager.Instance["Error_InvalidGroupName"]);
        foreach (var clip in prepared)
        {
            if (!Enum.IsDefined(clip.ContentType) || clip.PasteCount < 0 || (clip.Description?.Length ?? 0) > 10000 || (clip.SourceApplication?.Length ?? 0) > 200 ||
                (clip.Tags?.Length ?? 0) > 500 || (clip.Hotkey != null && !System.Text.RegularExpressions.Regex.IsMatch(clip.Hotkey, "^F([1-9]|1[0-2])$")))
                throw new ArgumentException(LocalizationManager.Instance["Error_InvalidClipMetadata"]);
            if (ContentIdentity.Size(clip) > 64 * 1024 * 1024) throw new ArgumentException(LocalizationManager.Instance["Error_ImportedClipExceeds64MB"]);
            if (clip.ContentType == ClipContentType.Image)
            {
                if (clip.BlobContent is not { Length: > 0 }) throw new ArgumentException(LocalizationManager.Instance["Error_MissingImage"]);
                ImagePayload.Validate(clip.BlobContent);
            }
            else if (clip.TextContent == null && clip.HtmlContent == null) throw new ArgumentException(LocalizationManager.Instance["Error_MissingClipContent"]);
            if (clip.BlobContent is { Length: > 0 } && clip.ContentType != ClipContentType.Image) ImagePayload.Validate(clip.BlobContent);
            // Thumbnails are derived locally; never trust an imported unbounded preview BLOB.
            clip.ThumbnailContent = clip.BlobContent is { Length: > 0 }
                ? ImagePayload.Encode(ImagePayload.Decode(clip.BlobContent, 96), 96) : null;
            if (clip.ContentType == ClipContentType.File)
            {
                var files = ContentIdentity.GetFiles(clip);
                if (files.Length == 0 || files.Any(string.IsNullOrWhiteSpace)) throw new ArgumentException(LocalizationManager.Instance["Error_InvalidFileList"]);
                clip.FilePathsJson = JsonSerializer.Serialize(files);
            }
            if (clip.CreatedAt == default) clip.CreatedAt = DateTime.UtcNow;
            if (clip.LastCapturedAt == default) clip.LastCapturedAt = clip.CreatedAt;
            if (clip.LastActivityAt == default) clip.LastActivityAt = clip.LastUsedAt ?? clip.LastCapturedAt;
            clip.ContentHash = ContentIdentity.Compute(clip);
        }
        using var db = factory.Create(); using var transaction = db.Database.BeginTransaction();
        var groups = db.Groups.ToList(); var groupIds = new Dictionary<int, int>();
        foreach (var group in data.Groups)
        {
            if (groupIds.ContainsKey(group.Id)) throw new ArgumentException(LocalizationManager.Instance["Error_DuplicateGroupId"]);
            var existing = groups.FirstOrDefault(g => string.Equals(g.Name, group.Name.Trim(), StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = new ClipGroup { Name = group.Name.Trim(), SortOrder = group.SortOrder };
                db.Groups.Add(existing); db.SaveChanges(); groups.Add(existing);
            }
            groupIds[group.Id] = existing.Id;
        }
        var hashes = db.Clips.Where(c => c.ContentHash != null).Select(c => c.ContentHash!).ToHashSet(StringComparer.Ordinal);
        var hotkeys = db.Clips.Where(c => c.Hotkey != null).Select(c => c.Hotkey!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int imported = 0, skipped = 0, conflicts = 0;
        for (int index = 0; index < prepared.Count; index++)
        {
            var clip = prepared[index];
            var ordinaryHash = clip.ContentHash!;
            var sensitiveHash = db.SensitiveHash(ordinaryHash);
            if (hashes.Contains(ordinaryHash) || hashes.Contains(sensitiveHash))
            {
                // An incoming protected duplicate upgrades a local plaintext copy rather than leaving it exposed.
                if (clip.IsPassword && hashes.Contains(ordinaryHash))
                {
                    var existing = db.Clips.Local.FirstOrDefault(c => c.ContentHash == ordinaryHash) ?? db.Clips.First(c => c.ContentHash == ordinaryHash);
                    existing.IsPassword = true; ContentProtectionService.Protect(existing, db);
                    hashes.Remove(ordinaryHash); hashes.Add(sensitiveHash);
                }
                skipped++; continue;
            }
            hashes.Add(clip.IsPassword ? sensitiveHash : ordinaryHash);
            var originalGroup = clip.GroupId;
            clip.Id = 0; clip.Group = null; clip.GroupId = null;
            if (originalGroup.HasValue)
            {
                if (groupIds.TryGetValue(originalGroup.Value, out var mapped)) clip.GroupId = mapped;
                else if (data.Clips[index].Group?.Name is { } legacyName)
                    clip.GroupId = groups.FirstOrDefault(g => string.Equals(g.Name, legacyName, StringComparison.OrdinalIgnoreCase))?.Id;
                else throw new ArgumentException(LocalizationManager.Instance["Error_ClipReferencesMissingGroup"]);
            }
            if (clip.Hotkey != null && !hotkeys.Add(clip.Hotkey)) { clip.Hotkey = null; conflicts++; }
            if (clip.IsTemp && !clip.NeverDelete) clip.ExpiresAt ??= DateTime.UtcNow.AddHours(24);
            ContentProtectionService.Protect(clip, db); clip.SizeBytes = ContentIdentity.Size(clip);
            db.Clips.Add(clip); imported++;
            if (imported % 50 == 0) { db.SaveChanges(); db.ChangeTracker.Clear(); }
        }
        db.SaveChanges(); transaction.Commit();
        return new() { Success = true, ImportedCount = imported, SkippedCount = skipped,
            Message = LocalizationManager.Instance.Format("Import_Result", imported, skipped, conflicts) };
    }

    public void ExportDatabaseFile(string destinationPath) { using var db = factory.Create(); db.BackupTo(destinationPath); }
    public Task<ImportResult> RestoreDatabaseAsync(string path) => Task.Run(() =>
    {
        if (string.Equals(Path.GetFullPath(path), factory.DbPath, StringComparison.OrdinalIgnoreCase)) throw new ArgumentException(LocalizationManager.Instance["Error_SelectBackupDifferentFromActive"]);
        // Upgrade a private, consistent copy; the selected backup is never modified.
        var temp = Path.Combine(Path.GetTempPath(), "ClipboardRestore_" + Guid.NewGuid().ToString("N") + ".db");
        try
        {
            using var selected = new ClipboardDbContext(path); selected.BackupTo(temp);
            using var copy = new ClipboardDbContext(temp); copy.Initialize();
            return Import(new ExportImportService(copy).Snapshot(true));
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" }) if (File.Exists(temp + suffix)) File.Delete(temp + suffix);
            // Initialize also creates a recovery copy when the selected archive has an old schema.
            // These copies belong only to this randomly named private restore file.
            foreach (var recovery in Directory.EnumerateFiles(Path.GetDirectoryName(temp)!, Path.GetFileName(temp) + ".pre-v3-*.db"))
                File.Delete(recovery);
        }
    });
    private static async Task WriteAtomicAsync(string path, Func<Stream, Task> write)
    {
        path = Path.GetFullPath(path); Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true)) await write(stream); File.Move(temp, path, true); }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}

public class ExportData
{
    public DateTime ExportedAt { get; set; }
    public string Version { get; set; } = "2.0";
    public List<ExportGroup> Groups { get; set; } = [];
    public List<ExportClip> Clips { get; set; } = [];
}
public class ExportGroup { public int Id { get; set; } public string Name { get; set; } = ""; public int SortOrder { get; set; } }
public class ExportClip
{
    public ClipContentType ContentType { get; set; }
    public string? TextContent { get; set; }
    public string? HtmlContent { get; set; }
    public string? RtfContent { get; set; }
    public string? FilePathsJson { get; set; }
    public byte[]? BlobContent { get; set; }
    public byte[]? ThumbnailContent { get; set; }
    public string? SourceApplication { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime LastCapturedAt { get; set; }
    public DateTime LastActivityAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int PasteCount { get; set; }
    public long SizeBytes { get; set; }
    public string? ContentHash { get; set; }
    public int? GroupId { get; set; }
    public ExportGroup? Group { get; set; } // compatibility with legacy v1 files
    public string? Description { get; set; }
    public string? Tags { get; set; }
    public string? OcrText { get; set; }
    public string? Hotkey { get; set; }
    public bool IsPinned { get; set; }
    public bool IsFavorite { get; set; }
    public bool IsImportant { get; set; }
    public bool IsTemp { get; set; }
    public bool IsPassword { get; set; }
    public bool NeverDelete { get; set; }
    public bool IsSnippet { get; set; }
    public static ExportClip From(ClipEntry c) => new()
    {
        ContentType = c.ContentType, TextContent = c.TextContent, HtmlContent = c.HtmlContent, RtfContent = c.RtfContent,
        FilePathsJson = c.FilePathsJson, BlobContent = c.BlobContent, ThumbnailContent = c.ThumbnailContent,
        SourceApplication = c.SourceApplication, CreatedAt = c.CreatedAt, LastCapturedAt = c.LastCapturedAt,
        LastActivityAt = c.LastActivityAt, LastUsedAt = c.LastUsedAt, ExpiresAt = c.ExpiresAt, PasteCount = c.PasteCount,
        SizeBytes = c.SizeBytes, ContentHash = c.ContentHash, GroupId = c.GroupId, Description = c.Description, Tags = c.Tags,
        OcrText = c.OcrText, Hotkey = c.Hotkey, IsPinned = c.IsPinned, IsFavorite = c.IsFavorite,
        IsImportant = c.IsImportant, IsTemp = c.IsTemp, IsPassword = c.IsPassword, NeverDelete = c.NeverDelete, IsSnippet = c.IsSnippet
    };
    public ClipEntry ToClip() => new()
    {
        ContentType = ContentType, TextContent = TextContent, HtmlContent = HtmlContent, RtfContent = RtfContent,
        FilePathsJson = FilePathsJson, BlobContent = BlobContent, ThumbnailContent = ThumbnailContent,
        SourceApplication = SourceApplication, CreatedAt = CreatedAt, LastCapturedAt = LastCapturedAt,
        LastActivityAt = LastActivityAt, LastUsedAt = LastUsedAt, ExpiresAt = ExpiresAt, PasteCount = PasteCount,
        SizeBytes = SizeBytes, ContentHash = ContentHash, GroupId = GroupId, Description = Description, Tags = Tags,
        OcrText = OcrText, Hotkey = Hotkey, IsPinned = IsPinned, IsFavorite = IsFavorite,
        IsImportant = IsImportant, IsTemp = IsTemp, IsPassword = IsPassword, NeverDelete = NeverDelete, IsSnippet = IsSnippet
    };
}
public class ImportResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public int ImportedCount { get; set; }
    public int SkippedCount { get; set; }
}
