using BackupTool.Models;

namespace BackupTool.Services.Interfaces;

/// <summary>
/// Interface for backup operations
/// </summary>
public interface IBackupService
{
    /// <summary>
    /// Creates a snapshot of the specified directory
    /// </summary>
    /// <param name="targetDirectory">Directory to snapshot</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Snapshot ID</returns>
    Task<int> CreateSnapshotAsync(string targetDirectory, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Restores a snapshot to the specified directory
    /// </summary>
    /// <param name="snapshotId">Snapshot ID to restore</param>
    /// <param name="outputDirectory">Directory to restore to</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task RestoreSnapshotAsync(int snapshotId, string outputDirectory, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Removes a snapshot and cleans up unreferenced data
    /// </summary>
    /// <param name="snapshotId">Snapshot ID to prune</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task PruneSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Lists all snapshots with detailed information
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>List of snapshot information</returns>
    Task<List<SnapshotInfo>> ListSnapshotsAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets database statistics
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Database statistics</returns>
    Task<Dictionary<string, object>> GetDatabaseStatsAsync(CancellationToken cancellationToken = default);
    
    /// <summary>
    /// Gets a specific snapshot by ID
    /// </summary>
    /// <param name="snapshotId">Snapshot ID</param>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Snapshot or null if not found</returns>
    Task<Snapshot?> GetSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks database integrity for corrupted file content
    /// </summary>
    /// <param name="cancellationToken">Cancellation token</param>
    /// <returns>Database integrity check result</returns>
    Task<DatabaseIntegrityResult> CheckDatabaseIntegrityAsync(CancellationToken cancellationToken = default);
}
