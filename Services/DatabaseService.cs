using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BackupTool.Models;
using BackupTool.Services.Interfaces;


namespace BackupTool.Services;

/// <summary>
/// SQLite-based database service for backup operations
/// </summary>
public class DatabaseService : IDatabaseService
{
    private readonly SqliteConnection _connection;
    private readonly string _dbPath;
    private readonly ILogger<DatabaseService> _logger;
    private readonly BackupToolOptions _options;
    private bool _disposed;

    public DatabaseService(
        string dbPath, 
        ILogger<DatabaseService> logger,
        IOptions<BackupToolOptions> options)
    {
        _dbPath = dbPath;
        _logger = logger;
        _options = options.Value;
        
        _logger.LogInformation("Initializing database service with path: {DbPath}", _dbPath);
        
        var connectionString = $"Data Source={_dbPath};Mode=ReadWriteCreate;Cache=Shared;Foreign Keys=True";
        _connection = new SqliteConnection(connectionString);
        
        // Initialize database asynchronously
        _ = InitializeDatabaseAsync();
    }

    public async Task InitializeDatabaseAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await _connection.OpenAsync(cancellationToken);
            
            using var command = _connection.CreateCommand();
            command.CommandText = @"
                PRAGMA foreign_keys = ON;
                PRAGMA journal_mode = WAL;
                PRAGMA synchronous = NORMAL;
                PRAGMA cache_size = 10000;
                PRAGMA temp_store = MEMORY;
                
                CREATE TABLE IF NOT EXISTS snapshots (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    created_at TEXT NOT NULL,
                    target_directory TEXT NOT NULL,
                    created_at_utc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS file_contents (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    content_hash TEXT UNIQUE NOT NULL,
                    content BLOB NOT NULL,
                    created_at TEXT NOT NULL,
                    created_at_utc TEXT NOT NULL,
                    reference_count INTEGER DEFAULT 1
                );

                CREATE TABLE IF NOT EXISTS file_entries (
                    id INTEGER PRIMARY KEY AUTOINCREMENT,
                    file_path TEXT NOT NULL,
                    content_hash TEXT NOT NULL,
                    file_size INTEGER NOT NULL,
                    created_at TEXT NOT NULL,
                    created_at_utc TEXT NOT NULL,
                    snapshot_id INTEGER NOT NULL,
                    FOREIGN KEY (snapshot_id) REFERENCES snapshots (id) ON DELETE CASCADE,
                    FOREIGN KEY (content_hash) REFERENCES file_contents (content_hash) ON DELETE CASCADE
                );

                CREATE INDEX IF NOT EXISTS idx_file_entries_snapshot_id ON file_entries (snapshot_id);
                CREATE INDEX IF NOT EXISTS idx_file_contents_hash ON file_contents (content_hash);
                CREATE INDEX IF NOT EXISTS idx_snapshots_created_at ON snapshots (created_at);
                CREATE INDEX IF NOT EXISTS idx_file_entries_path ON file_entries (file_path);
            ";
            
            await command.ExecuteNonQueryAsync(cancellationToken);
            _logger.LogInformation("Database initialized successfully");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize database");
            throw;
        }
    }

    public async Task<int> CreateSnapshotAsync(string targetDirectory, CancellationToken cancellationToken = default)
    {
        try
        {
            using var cmd = _connection.CreateCommand();
            cmd.CommandText = @"
                INSERT INTO snapshots (created_at, target_directory, created_at_utc) 
                VALUES (@created_at, @target_directory, @created_at_utc);
                SELECT last_insert_rowid();
            ";
            
            var now = DateTime.UtcNow;
            cmd.Parameters.AddWithValue("@created_at", now.ToString("O"));
            cmd.Parameters.AddWithValue("@target_directory", Path.GetFullPath(targetDirectory));
            cmd.Parameters.AddWithValue("@created_at_utc", now.ToString("O"));
            
            var result = await cmd.ExecuteScalarAsync(cancellationToken);
            var snapshotId = Convert.ToInt32(result);
            
            _logger.LogInformation("Created snapshot {SnapshotId} for directory: {TargetDirectory}", 
                snapshotId, targetDirectory);
            
            return snapshotId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create snapshot for directory: {TargetDirectory}", targetDirectory);
            throw;
        }
    }

    public async Task AddFileEntryAsync(string relativeFilePath, string contentHash, long fileSize, int snapshotId, byte[] fileContent, CancellationToken cancellationToken = default)
    {
        try
        {
            if (fileSize > _options.MaxFileSizeBytes)
            {
                throw new ArgumentException($"File size {fileSize} bytes exceeds maximum allowed size {_options.MaxFileSizeBytes} bytes");
            }
            
            // First, try to insert or update file content
            using var contentCommand = _connection.CreateCommand();
            contentCommand.CommandText = @"
                INSERT INTO file_contents (content_hash, content, created_at, created_at_utc, reference_count)
                VALUES (@content_hash, @content, @created_at, @created_at_utc, 1)
                ON CONFLICT(content_hash) DO UPDATE SET
                    reference_count = reference_count + 1
            ";
            
            var now = DateTime.UtcNow;
            contentCommand.Parameters.AddWithValue("@content_hash", contentHash);
            contentCommand.Parameters.AddWithValue("@content", fileContent);
            contentCommand.Parameters.AddWithValue("@created_at", now.ToString("O"));
            contentCommand.Parameters.AddWithValue("@created_at_utc", now.ToString("O"));
            await contentCommand.ExecuteNonQueryAsync(cancellationToken);

            // Then add the file entry
            using var entryCommand = _connection.CreateCommand();
            entryCommand.CommandText = @"
                INSERT INTO file_entries (file_path, content_hash, file_size, created_at, created_at_utc, snapshot_id)
                VALUES (@file_path, @content_hash, @file_size, @created_at, @created_at_utc, @snapshot_id)
            ";
            
            entryCommand.Parameters.AddWithValue("@file_path", relativeFilePath);
            entryCommand.Parameters.AddWithValue("@content_hash", contentHash);
            entryCommand.Parameters.AddWithValue("@file_size", fileSize);
            entryCommand.Parameters.AddWithValue("@created_at", now.ToString("O"));
            entryCommand.Parameters.AddWithValue("@created_at_utc", now.ToString("O"));
            entryCommand.Parameters.AddWithValue("@snapshot_id", snapshotId);
            await entryCommand.ExecuteNonQueryAsync(cancellationToken);
            
            _logger.LogDebug("Added file entry: {FilePath} (size: {FileSize}, hash: {ContentHash})", 
                relativeFilePath, fileSize, contentHash);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add file entry: {FilePath}", relativeFilePath);
            throw;
        }
    }

    public async Task<List<Snapshot>> GetSnapshotsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshots = new List<Snapshot>();
            
            using var command = _connection.CreateCommand();
            command.CommandText = @"
                SELECT id, created_at, target_directory 
                FROM snapshots 
                ORDER BY id
            ";
            
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                snapshots.Add(new Snapshot
                {
                    Id = reader.GetInt32(0),
                    CreatedAt = DateTime.Parse(reader.GetString(1)),
                    TargetDirectory = reader.GetString(2)
                });
            }
            
            _logger.LogDebug("Retrieved {Count} snapshots", snapshots.Count);
            return snapshots;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve snapshots");
            throw;
        }
    }

    public async Task<Snapshot?> GetSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default)
    {
        try
        {
            using var command = _connection.CreateCommand();
            command.CommandText = @"
                SELECT s.id, s.created_at, s.target_directory,
                       fe.id, fe.file_path, fe.content_hash, fe.file_size, fe.created_at
                FROM snapshots s
                LEFT JOIN file_entries fe ON s.id = fe.snapshot_id
                WHERE s.id = @snapshot_id
                ORDER BY fe.file_path
            ";
            
            command.Parameters.AddWithValue("@snapshot_id", snapshotId);
            
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            Snapshot? snapshot = null;
            
            while (await reader.ReadAsync(cancellationToken))
            {
                if (snapshot == null)
                {
                    snapshot = new Snapshot
                    {
                        Id = reader.GetInt32(0),
                        CreatedAt = DateTime.Parse(reader.GetString(1)),
                        TargetDirectory = reader.GetString(2),
                        Files = new List<FileEntry>()
                    };
                }
                
                if (!reader.IsDBNull(3)) // File entry exists
                {
                    snapshot.Files.Add(new FileEntry
                    {
                        Id = reader.GetInt32(3),
                        FilePath = reader.GetString(4),
                        ContentHash = reader.GetString(5),
                        FileSize = reader.GetInt64(6),
                        CreatedAt = DateTime.Parse(reader.GetString(7)),
                        SnapshotId = snapshot.Id
                    });
                }
            }
            
            if (snapshot != null)
            {
                _logger.LogDebug("Retrieved snapshot {SnapshotId} with {FileCount} files", 
                    snapshotId, snapshot.Files.Count);
            }
            
            return snapshot;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve snapshot {SnapshotId}", snapshotId);
            throw;
        }
    }

    public async Task<byte[]> GetFileContentAsync(string contentHash, CancellationToken cancellationToken = default)
    {
        try
        {
            using var command = _connection.CreateCommand();
            command.CommandText = "SELECT content FROM file_contents WHERE content_hash = @content_hash";
            command.Parameters.AddWithValue("@content_hash", contentHash);
            
            var result = await command.ExecuteScalarAsync(cancellationToken);
            var content = result as byte[] ?? Array.Empty<byte>();
            
            _logger.LogDebug("Retrieved file content for hash {ContentHash} (size: {Size})", 
                contentHash, content.Length);
            
            return content;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve file content for hash {ContentHash}", contentHash);
            throw;
        }
    }

    public async Task DeleteSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default)
    {
        try
        {
            // Get snapshot info for logging
            var snapshot = await GetSnapshotAsync(snapshotId, cancellationToken);
            if (snapshot == null)
            {
                _logger.LogWarning("Attempted to delete non-existent snapshot {SnapshotId}", snapshotId);
                return;
            }
            
            _logger.LogInformation("Deleting snapshot {SnapshotId} with {FileCount} files", 
                snapshotId, snapshot.Files.Count);
            
            // Delete file entries (this will cascade to file_contents if no more references)
            using var deleteEntriesCommand = _connection.CreateCommand();
            deleteEntriesCommand.CommandText = "DELETE FROM file_entries WHERE snapshot_id = @snapshot_id";
            deleteEntriesCommand.Parameters.AddWithValue("@snapshot_id", snapshotId);
            await deleteEntriesCommand.ExecuteNonQueryAsync(cancellationToken);
            
            // Delete the snapshot
            using var deleteSnapshotCommand = _connection.CreateCommand();
            deleteSnapshotCommand.CommandText = "DELETE FROM snapshots WHERE id = @snapshot_id";
            deleteSnapshotCommand.Parameters.AddWithValue("@snapshot_id", snapshotId);
            await deleteSnapshotCommand.ExecuteNonQueryAsync(cancellationToken);
            
            // Clean up unreferenced content
            using var cleanupCommand = _connection.CreateCommand();
            cleanupCommand.CommandText = @"
                DELETE FROM file_contents 
                WHERE reference_count <= 0
            ";
            await cleanupCommand.ExecuteNonQueryAsync(cancellationToken);
            
            _logger.LogInformation("Successfully deleted snapshot {SnapshotId}", snapshotId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete snapshot {SnapshotId}", snapshotId);
            throw;
        }
    }

    public async Task<Dictionary<string, object>> GetDatabaseStatsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var stats = new Dictionary<string, object>();
            
            // Total snapshots
            using var snapshotCommand = _connection.CreateCommand();
            snapshotCommand.CommandText = "SELECT COUNT(*) FROM snapshots";
            stats["TotalSnapshots"] = Convert.ToInt32(await snapshotCommand.ExecuteScalarAsync(cancellationToken));
            
            // Total file contents
            using var contentCommand = _connection.CreateCommand();
            contentCommand.CommandText = "SELECT COUNT(*) FROM file_contents";
            stats["TotalFileContents"] = Convert.ToInt32(await contentCommand.ExecuteScalarAsync(cancellationToken));
            
            // Total file entries
            using var entryCommand = _connection.CreateCommand();
            entryCommand.CommandText = "SELECT COUNT(*) FROM file_entries";
            stats["TotalFileEntries"] = Convert.ToInt32(await entryCommand.ExecuteScalarAsync(cancellationToken));
            
            // Database size
            var fileInfo = new FileInfo(_dbPath);
            stats["DatabaseSizeBytes"] = fileInfo.Exists ? fileInfo.Length : 0;
            
            // Total content size
            using var sizeCommand = _connection.CreateCommand();
            sizeCommand.CommandText = "SELECT SUM(LENGTH(content)) FROM file_contents";
            var totalSize = await sizeCommand.ExecuteScalarAsync(cancellationToken);
            stats["TotalContentSizeBytes"] = totalSize == DBNull.Value ? 0L : Convert.ToInt64(totalSize);
            
            _logger.LogDebug("Retrieved database statistics: {Stats}", 
                string.Join(", ", stats.Select(kvp => $"{kvp.Key}={kvp.Value}")));
            
            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve database statistics");
            throw;
        }
    }

    public async Task<List<FileEntry>> GetAllFileEntriesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var entries = new List<FileEntry>();
            
            using var command = _connection.CreateCommand();
            command.CommandText = @"
                SELECT fe.id, fe.file_path, fe.content_hash, fe.file_size, fe.created_at, fe.snapshot_id
                FROM file_entries fe
                ORDER BY fe.snapshot_id, fe.file_path
            ";
            
            using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                entries.Add(new FileEntry
                {
                    Id = reader.GetInt32(0),
                    FilePath = reader.GetString(1),
                    ContentHash = reader.GetString(2),
                    FileSize = reader.GetInt64(3),
                    CreatedAt = DateTime.Parse(reader.GetString(4)),
                    SnapshotId = reader.GetInt32(5)
                });
            }
            
            _logger.LogDebug("Retrieved {Count} file entries", entries.Count);
            return entries;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to retrieve all file entries");
            throw;
        }
    }

    public async Task<int> GetOrphanedFileEntriesCountAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using var command = _connection.CreateCommand();
            command.CommandText = @"
                SELECT COUNT(*) FROM file_entries fe
                LEFT JOIN snapshots s ON fe.snapshot_id = s.id
                WHERE s.id IS NULL
            ";
            
            var count = Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken));
            
            if (count > 0)
            {
                _logger.LogWarning("Found {Count} orphaned file entries", count);
            }
            
            return count;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to count orphaned file entries");
            throw;
        }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            try
            {
                if (_connection != null)
                {
                    if (_connection.State == System.Data.ConnectionState.Open)
                    {
                        _connection.Close();
                    }
                    _connection.Dispose();
                }
                _logger.LogInformation("Database service disposed");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during disposal");
            }
            finally
            {
                _disposed = true;
            }
        }
    }
}
