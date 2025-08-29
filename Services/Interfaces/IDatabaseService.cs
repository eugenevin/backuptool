using BackupTool.Models;

namespace BackupTool.Services.Interfaces;

/// <summary>
/// Interface for database operations
/// </summary>
public interface IDatabaseService : IDisposable
{
    /// <summary>
    /// Creates a new snapshot in the database
    /// </summary>
    /// <param name="targetDirectory">Target directory path</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Snapshot ID</returns>
    Task<int> CreateSnapshotAsync(string targetDirectory, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Adds a file entry to the database
    /// </summary>
    /// <param name="relativeFilePath">Relative file path</param>
    /// <param name="contentHash">Content hash</param>
    /// <param name="fileSize">File size in bytes</param>
    /// <param name="snapshotId">Snapshot ID</param>
    /// <param name="fileContent">File content bytes</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task AddFileEntryAsync(string relativeFilePath, string contentHash, long fileSize, int snapshotId, byte[] fileContent, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets all snapshots
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of snapshots</returns>
    Task<List<Snapshot>> GetSnapshotsAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets a specific snapshot by ID
    /// </summary>
    /// <param name="snapshotId">Snapshot ID</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Snapshot or null if not found</returns>
    Task<Snapshot?> GetSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets file content by hash
    /// </summary>
    /// <param name="contentHash">Content hash</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>File content bytes</returns>
    Task<byte[]> GetFileContentAsync(string contentHash, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Deletes a snapshot and cleans up unreferenced data
    /// </summary>
    /// <param name="snapshotId">Snapshot ID to delete</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task DeleteSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets database statistics
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Database statistics</returns>
    Task<Dictionary<string, object>> GetDatabaseStatsAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Initializes the database schema
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    Task InitializeDatabaseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets all file entries from the database
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of all file entries</returns>
    Task<List<FileEntry>> GetAllFileEntriesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets count of orphaned file entries (entries without corresponding snapshots)
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Count of orphaned entries</returns>
    Task<int> GetOrphanedFileEntriesCountAsync(CancellationToken cancellationToken = default);
}
