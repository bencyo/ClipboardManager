using System.IO;
using ClipboardManager.Models;
using ClipboardManager.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using System.Security.Cryptography;
using System.Text;

namespace ClipboardManager.Data;

public class ClipboardDbContext : DbContext
{
    public DbSet<ClipEntry> Clips => Set<ClipEntry>();
    public DbSet<ClipGroup> Groups => Set<ClipGroup>();
    public string DbPath { get; }
    public ClipboardDbContext() : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClipboardManager", "clipboard.db")) { }
    public ClipboardDbContext(string dbPath) => DbPath = Path.GetFullPath(dbPath);
    public ClipboardDbContext Create() => new(DbPath);
    private byte[]? _sensitiveHashKey;
    private static readonly byte[] HashEntropy = "ClipboardManager.identity.v1"u8.ToArray();

    public string SensitiveHash(string contentHash)
    {
        if (_sensitiveHashKey == null)
        {
            var opened = Database.GetDbConnection().State != System.Data.ConnectionState.Open;
            if (opened) Database.OpenConnection();
            try
            {
                using var command = Database.GetDbConnection().CreateCommand();
                command.Transaction = Database.CurrentTransaction?.GetDbTransaction();
                command.CommandText = "SELECT Value FROM ArchiveMetadata WHERE Key='SensitiveHashKey'";
                var protectedKey = command.ExecuteScalar() as byte[] ?? throw new InvalidOperationException("Chiave dell'archivio mancante: inizializzare il database.");
                _sensitiveHashKey = ProtectedData.Unprotect(protectedKey, HashEntropy, DataProtectionScope.CurrentUser);
            }
            finally { if (opened) Database.CloseConnection(); }
        }
        return Convert.ToHexString(HMACSHA256.HashData(_sensitiveHashKey, Encoding.ASCII.GetBytes(contentHash)));
    }

    public override void Dispose()
    {
        if (_sensitiveHashKey != null) CryptographicOperations.ZeroMemory(_sensitiveHashKey);
        _sensitiveHashKey = null; base.Dispose();
    }
    public override async ValueTask DisposeAsync()
    {
        if (_sensitiveHashKey != null) CryptographicOperations.ZeroMemory(_sensitiveHashKey);
        _sensitiveHashKey = null; await base.DisposeAsync();
    }

    protected override void OnConfiguring(DbContextOptionsBuilder builder) => builder.UseSqlite(
        new SqliteConnectionStringBuilder { DataSource = DbPath, DefaultTimeout = 10, ForeignKeys = true }.ToString())
        .AddInterceptors(SecurityPragmas.Instance);

    private sealed class SecurityPragmas : DbConnectionInterceptor
    {
        public static SecurityPragmas Instance { get; } = new();
        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        { using var command = connection.CreateCommand(); command.CommandText = "PRAGMA secure_delete=ON"; command.ExecuteNonQuery(); }
        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        { using var command = connection.CreateCommand(); command.CommandText = "PRAGMA secure_delete=ON"; await command.ExecuteNonQueryAsync(cancellationToken); }
    }

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<ClipEntry>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.ContentType).HasConversion<string>();
            entity.HasIndex(c => c.CreatedAt);
            entity.HasIndex(c => c.ContentHash);
            entity.HasIndex(c => new { c.IsPinned, c.LastActivityAt, c.Id });
            entity.HasIndex(c => c.ExpiresAt);
            entity.HasOne(c => c.Group).WithMany(g => g.Clips).HasForeignKey(c => c.GroupId).OnDelete(DeleteBehavior.SetNull);
        });
        model.Entity<ClipGroup>().Property(g => g.Name).IsRequired().HasMaxLength(200);
    }

    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DbPath)!);
        Database.EnsureCreated();
        Database.OpenConnection();
        try
        {
            using var command = Database.GetDbConnection().CreateCommand();
            command.CommandText = "PRAGMA user_version";
            var version = Convert.ToInt32(command.ExecuteScalar());
            if (version > 4) throw new InvalidOperationException("Questo archivio richiede una versione più recente di Clipboard Manager.");
            if (version == 4) return;

            if (version < 3)
            {
                command.CommandText = "SELECT COUNT(*) FROM Clips";
                if (Convert.ToInt64(command.ExecuteScalar()) > 0)
                    BackupTo(DbPath + $".pre-v3-{DateTime.UtcNow:yyyyMMddHHmmssfff}.db");
                using var transaction = Database.BeginTransaction();
                Database.ExecuteSqlRaw("CREATE TABLE IF NOT EXISTS ArchiveMetadata (Key TEXT PRIMARY KEY, Value BLOB NOT NULL)");
                using (var keyCommand = Database.GetDbConnection().CreateCommand())
                {
                    keyCommand.Transaction = transaction.GetDbTransaction();
                    keyCommand.CommandText = "SELECT COUNT(*) FROM ArchiveMetadata WHERE Key='SensitiveHashKey'";
                    if (Convert.ToInt32(keyCommand.ExecuteScalar()) == 0)
                    {
                        var keyBytes = RandomNumberGenerator.GetBytes(32);
                        try
                        {
                            var value = keyCommand.CreateParameter(); value.ParameterName = "$value";
                            value.Value = ProtectedData.Protect(keyBytes, HashEntropy, DataProtectionScope.CurrentUser);
                            keyCommand.Parameters.Add(value);
                            keyCommand.CommandText = "INSERT INTO ArchiveMetadata(Key,Value) VALUES('SensitiveHashKey',$value)"; keyCommand.ExecuteNonQuery();
                        }
                        finally { CryptographicOperations.ZeroMemory(keyBytes); }
                    }
                }
                var columns = new Dictionary<string, string>
                {
                    ["Description"] = "TEXT NULL", ["IsPassword"] = "INTEGER NOT NULL DEFAULT 0",
                    ["NeverDelete"] = "INTEGER NOT NULL DEFAULT 0", ["Hotkey"] = "TEXT NULL",
                    ["PasteCount"] = "INTEGER NOT NULL DEFAULT 0", ["LastUsedAt"] = "TEXT NULL",
                    ["IsImportant"] = "INTEGER NOT NULL DEFAULT 0", ["IsTemp"] = "INTEGER NOT NULL DEFAULT 0",
                    ["LastCapturedAt"] = "TEXT NOT NULL DEFAULT '0001-01-01 00:00:00'",
                    ["LastActivityAt"] = "TEXT NOT NULL DEFAULT '0001-01-01 00:00:00'",
                    ["ExpiresAt"] = "TEXT NULL", ["RtfContent"] = "TEXT NULL", ["FilePathsJson"] = "TEXT NULL",
                    ["OcrText"] = "TEXT NULL", ["Tags"] = "TEXT NULL", ["IsSnippet"] = "INTEGER NOT NULL DEFAULT 0",
                    ["ThumbnailContent"] = "BLOB NULL", ["ProtectedContent"] = "BLOB NULL"
                };
                foreach (var column in columns)
                {
                    using var probe = Database.GetDbConnection().CreateCommand();
                    probe.Transaction = transaction.GetDbTransaction();
                    probe.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Clips') WHERE name=$name";
                    var name = probe.CreateParameter(); name.ParameterName = "$name"; name.Value = column.Key; probe.Parameters.Add(name);
                    if (Convert.ToInt32(probe.ExecuteScalar()) == 0)
                    {
                        // Identifiers and types come exclusively from the fixed schema dictionary above.
                        using var alter = Database.GetDbConnection().CreateCommand();
                        alter.Transaction = transaction.GetDbTransaction();
                        alter.CommandText = $"ALTER TABLE Clips ADD COLUMN {column.Key} {column.Value}";
                        alter.ExecuteNonQuery();
                    }
                }
                Database.ExecuteSqlRaw("UPDATE Clips SET LastCapturedAt=CreatedAt WHERE LastCapturedAt='0001-01-01 00:00:00'");
                Database.ExecuteSqlRaw("UPDATE Clips SET LastActivityAt=CASE WHEN LastUsedAt > CreatedAt THEN LastUsedAt ELSE CreatedAt END WHERE LastActivityAt='0001-01-01 00:00:00'");
                Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_Clips_IsPinned_LastActivityAt_Id ON Clips(IsPinned,LastActivityAt,Id)");
                Database.ExecuteSqlRaw("CREATE INDEX IF NOT EXISTS IX_Clips_ExpiresAt ON Clips(ExpiresAt)");
                var lastId = 0;
                while (true)
                {
                    var batch = Clips.Where(c => c.Id > lastId).OrderBy(c => c.Id).Take(50).ToList();
                    if (batch.Count == 0) break;
                    foreach (var clip in batch)
                    {
                        lastId = clip.Id;
                        ContentProtectionService.Reveal(clip);
                        clip.ContentHash = ContentIdentity.Compute(clip);
                        if (!clip.IsPassword && clip.ContentType == ClipContentType.Image && clip.BlobContent is { Length: > 0 })
                        {
                            try { ImagePayload.Validate(clip.BlobContent); clip.ThumbnailContent = ImagePayload.Encode(ImagePayload.Decode(clip.BlobContent, 96), 96); }
                            catch { LogService.Warn("Anteprima non generata per un'immagine preesistente non leggibile."); }
                        }
                        if (clip.IsTemp && !clip.NeverDelete) clip.ExpiresAt ??= DateTime.UtcNow.AddHours(24);
                        ContentProtectionService.Protect(clip, this);
                        clip.SizeBytes = ContentIdentity.Size(clip);
                    }
                    SaveChanges(); ChangeTracker.Clear();
                }
                Database.ExecuteSqlRaw("PRAGMA user_version=3");
                transaction.Commit();
                transaction.Dispose();
                Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE)");
                Database.ExecuteSqlRaw("VACUUM");
                Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE)");
            }

            if (version < 4)
            {
                using var transaction = Database.BeginTransaction();
                using var probe = Database.GetDbConnection().CreateCommand();
                probe.Transaction = transaction.GetDbTransaction();
                probe.CommandText = "SELECT COUNT(*) FROM pragma_table_info('Clips') WHERE name='ContextFilter'";
                if (Convert.ToInt32(probe.ExecuteScalar()) == 0)
                {
                    using var alter = Database.GetDbConnection().CreateCommand();
                    alter.Transaction = transaction.GetDbTransaction();
                    alter.CommandText = "ALTER TABLE Clips ADD COLUMN ContextFilter TEXT NULL";
                    alter.ExecuteNonQuery();
                }
                Database.ExecuteSqlRaw("PRAGMA user_version=4");
                transaction.Commit();
            }
        }
        finally { Database.CloseConnection(); }
    }

    public void BackupTo(string destination)
    {
        destination = Path.GetFullPath(destination);
        if (string.Equals(destination, DbPath, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Il backup deve avere un percorso diverso dall'archivio attivo.");
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using var source = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = DbPath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
            using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Pooling = false }.ToString());
            source.Open(); target.Open(); source.BackupDatabase(target);
            using var check = target.CreateCommand(); check.CommandText = "PRAGMA integrity_check";
            if (!string.Equals(check.ExecuteScalar()?.ToString(), "ok", StringComparison.OrdinalIgnoreCase))
                throw new IOException("Verifica di integrità del backup fallita.");
            target.Close(); source.Close(); File.Move(temp, destination, true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
