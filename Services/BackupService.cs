using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BackupTool.Models;
using BackupTool.Services.Interfaces;

namespace BackupTool.Services;

/// <summary>
/// Service for managing backup operations
/// </summary>
public class BackupService : IBackupService
{
    private readonly IDatabaseService _databaseService;
    private readonly ILogger<BackupService> _logger;
    private readonly BackupToolOptions _options;

    public BackupService(
        IDatabaseService databaseService,
        ILogger<BackupService> logger,
        IOptions<BackupToolOptions> options)
    {
        _databaseService = databaseService;
        _logger = logger;
        _options = options.Value;
    }

    public async Task<int> CreateSnapshotAsync(string targetDirectory, CancellationToken cancellationToken = default)
    {
        try
        {
            if (!Directory.Exists(targetDirectory))
            {
                throw new DirectoryNotFoundException($"Target directory '{targetDirectory}' does not exist.");
            }

            var fullPath = Path.GetFullPath(targetDirectory);
            _logger.LogInformation("Creating snapshot for directory: {TargetDirectory}", fullPath);

            var snapshotId = await _databaseService.CreateSnapshotAsync(fullPath, cancellationToken);
            var files = await GetAllFilesAsync(targetDirectory, cancellationToken);

            _logger.LogInformation("Found {FileCount} files to backup", files.Count);

            var processedFiles = 0;
            var totalSize = 0L;
            var distinctHashes = new HashSet<string>();

            foreach (var file in files)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning("Snapshot creation cancelled after processing {ProcessedFiles} files", processedFiles);
                    break;
                }

                try
                {
                    var fullFilePath = Path.Combine(targetDirectory, file);
                    var fileInfo = new FileInfo(fullFilePath);
                    
                    if (fileInfo.Length > _options.MaxFileSizeBytes)
                    {
                        _logger.LogWarning("Skipping large file {FilePath} (size: {FileSize} bytes)", 
                            file, fileInfo.Length);
                        continue;
                    }

                    var contentHash = await CalculateFileHashAsync(fullFilePath, cancellationToken);
                    var fileContent = await File.ReadAllBytesAsync(fullFilePath, cancellationToken);
                    
                    await _databaseService.AddFileEntryAsync(file, contentHash, fileInfo.Length, snapshotId, fileContent, cancellationToken);
                    
                    totalSize += fileInfo.Length;
                    distinctHashes.Add(contentHash);
                    processedFiles++;
                    
                    if (processedFiles % 100 == 0)
                    {
                        _logger.LogDebug("Processed {ProcessedFiles} files...", processedFiles);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to process file: {FilePath}", file);
                    // Continue with other files
                }
            }

            _logger.LogInformation("Snapshot {SnapshotId} created successfully with {FileCount} files (total size: {TotalSize} bytes, distinct content: {DistinctCount})", 
                snapshotId, processedFiles, totalSize, distinctHashes.Count);

            return snapshotId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create snapshot for directory: {TargetDirectory}", targetDirectory);
            throw;
        }
    }

    public async Task RestoreSnapshotAsync(int snapshotId, string outputDirectory, CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshot = await _databaseService.GetSnapshotAsync(snapshotId, cancellationToken);
            if (snapshot == null)
            {
                throw new ArgumentException($"Snapshot {snapshotId} not found.");
            }

            _logger.LogInformation("Restoring snapshot {SnapshotId} to directory: {OutputDirectory}", 
                snapshotId, outputDirectory);

            if (Directory.Exists(outputDirectory))
            {
                _logger.LogInformation("Removing existing output directory: {OutputDirectory}", outputDirectory);
                Directory.Delete(outputDirectory, true);
            }

            Directory.CreateDirectory(outputDirectory);

            var restoredFiles = 0;
            foreach (var fileEntry in snapshot.Files)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    _logger.LogWarning("Snapshot restoration cancelled after restoring {RestoredFiles} files", restoredFiles);
                    break;
                }

                try
                {
                    var content = await _databaseService.GetFileContentAsync(fileEntry.ContentHash, cancellationToken);
                    var outputPath = Path.Combine(outputDirectory, fileEntry.FilePath);
                    var outputDir = Path.GetDirectoryName(outputPath);
                    
                    if (!string.IsNullOrEmpty(outputDir))
                    {
                        Directory.CreateDirectory(outputDir);
                    }

                    await File.WriteAllBytesAsync(outputPath, content, cancellationToken);
                    restoredFiles++;
                    
                    if (restoredFiles % 100 == 0)
                    {
                        _logger.LogDebug("Restored {RestoredFiles} files...", restoredFiles);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to restore file: {FilePath}", fileEntry.FilePath);
                    // Continue with other files
                }
            }

            _logger.LogInformation("Snapshot {SnapshotId} restored successfully to {OutputDirectory} ({RestoredFiles} files)", 
                snapshotId, outputDirectory, restoredFiles);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to restore snapshot {SnapshotId} to {OutputDirectory}", 
                snapshotId, outputDirectory);
            throw;
        }
    }

    public async Task PruneSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshot = await _databaseService.GetSnapshotAsync(snapshotId, cancellationToken);
            if (snapshot == null)
            {
                throw new ArgumentException($"Snapshot {snapshotId} not found.");
            }

            _logger.LogInformation("Pruning snapshot {SnapshotId} with {FileCount} files", 
                snapshotId, snapshot.Files.Count);

            await _databaseService.DeleteSnapshotAsync(snapshotId, cancellationToken);
            
            _logger.LogInformation("Snapshot {SnapshotId} pruned successfully", snapshotId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to prune snapshot {SnapshotId}", snapshotId);
            throw;
        }
    }

    public async Task<List<SnapshotInfo>> ListSnapshotsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshots = await _databaseService.GetSnapshotsAsync(cancellationToken);
            var snapshotInfos = new List<SnapshotInfo>();

            foreach (var snapshot in snapshots)
            {
                var fullSnapshot = await _databaseService.GetSnapshotAsync(snapshot.Id, cancellationToken);
                if (fullSnapshot != null)
                {
                    var totalSize = fullSnapshot.TotalSize;
                    var distinctSize = await CalculateDistinctSizeAsync(fullSnapshot, cancellationToken);
                    
                    snapshotInfos.Add(new SnapshotInfo
                    {
                        Id = snapshot.Id,
                        CreatedAt = snapshot.CreatedAt,
                        TargetDirectory = snapshot.TargetDirectory,
                        TotalSize = totalSize,
                        DistinctSize = distinctSize,
                        FileCount = fullSnapshot.FileCount
                    });
                }
            }

            _logger.LogDebug("Retrieved {Count} snapshots", snapshotInfos.Count);
            return snapshotInfos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list snapshots");
            throw;
        }
    }

    public async Task<Dictionary<string, object>> GetDatabaseStatsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var stats = await _databaseService.GetDatabaseStatsAsync(cancellationToken);
            _logger.LogDebug("Retrieved database statistics");
            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get database statistics");
            throw;
        }
    }

    public async Task<Snapshot?> GetSnapshotAsync(int snapshotId, CancellationToken cancellationToken = default)
    {
        try
        {
            var snapshot = await _databaseService.GetSnapshotAsync(snapshotId, cancellationToken);
            if (snapshot != null)
            {
                _logger.LogDebug("Retrieved snapshot {SnapshotId} with {FileCount} files", 
                    snapshotId, snapshot.Files.Count);
            }
            return snapshot;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get snapshot {SnapshotId}", snapshotId);
            throw;
        }
    }

    private async Task<List<string>> GetAllFilesAsync(string directory, CancellationToken cancellationToken)
    {
        var files = new List<string>();
        
        try
        {
            foreach (var file in Directory.GetFiles(directory))
            {
                if (cancellationToken.IsCancellationRequested) break;
                
                var relativePath = Path.GetRelativePath(directory, file);
                // Normalize to forward slashes for consistency across platforms
                files.Add(relativePath.Replace('\\', '/'));
            }

            foreach (var subDir in Directory.GetDirectories(directory))
            {
                if (cancellationToken.IsCancellationRequested) break;
                
                var subDirRelativePath = Path.GetRelativePath(directory, subDir);
                var subDirFiles = await GetAllFilesAsync(subDir, cancellationToken);
                foreach (var subFile in subDirFiles)
                {
                    var combinedPath = Path.Combine(subDirRelativePath, subFile);
                    // Normalize to forward slashes for consistency across platforms
                    files.Add(combinedPath.Replace('\\', '/'));
                }
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(ex, "Skipping directory due to access restrictions: {Directory}", directory);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scanning directory: {Directory}", directory);
        }

        return files;
    }

    private async Task<string> CalculateFileHashAsync(string filePath, CancellationToken cancellationToken)
    {
        try
        {
            using var sha256 = SHA256.Create();
            using var stream = File.OpenRead(filePath);
            var hash = await sha256.ComputeHashAsync(stream, cancellationToken);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to calculate hash for file: {FilePath}", filePath);
            throw;
        }
    }

    private async Task<long> CalculateDistinctSizeAsync(Snapshot snapshot, CancellationToken cancellationToken)
    {
        var distinctHashes = snapshot.Files.Select(f => f.ContentHash).Distinct();
        var totalSize = 0L;

        foreach (var hash in distinctHashes)
        {
            if (cancellationToken.IsCancellationRequested) break;
            
            try
            {
                var content = await _databaseService.GetFileContentAsync(hash, cancellationToken);
                totalSize += content.Length;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to get content for hash: {Hash}", hash);
            }
        }

        return totalSize;
    }

    public async Task<DatabaseIntegrityResult> CheckDatabaseIntegrityAsync(CancellationToken cancellationToken = default)
    {
        var result = new DatabaseIntegrityResult();
        
        try
        {
            _logger.LogInformation("Starting database integrity check");
            
            // Get all file entries from the database
            var allFileEntries = await _databaseService.GetAllFileEntriesAsync(cancellationToken);
            result.TotalFiles = allFileEntries.Count;
            
            var totalContentSize = 0L;
            var corruptedFiles = 0;
            var orphanedEntries = 0;
            var missingContent = 0;
            
            foreach (var entry in allFileEntries)
            {
                if (cancellationToken.IsCancellationRequested) break;
                
                try
                {
                    // Check if file content exists
                    var content = await _databaseService.GetFileContentAsync(entry.ContentHash, cancellationToken);
                    
                    // Verify content hash matches
                    using var sha256 = SHA256.Create();
                    var computedHash = Convert.ToHexString(await sha256.ComputeHashAsync(new MemoryStream(content), cancellationToken)).ToLowerInvariant();
                    
                    if (computedHash != entry.ContentHash)
                    {
                        result.Errors.Add($"Hash mismatch for file {entry.FilePath}: expected {entry.ContentHash}, got {computedHash}");
                        corruptedFiles++;
                    }
                    
                    // Verify file size matches
                    if (content.Length != entry.FileSize)
                    {
                        result.Errors.Add($"Size mismatch for file {entry.FilePath}: expected {entry.FileSize}, got {content.Length}");
                        corruptedFiles++;
                    }
                    
                    totalContentSize += content.Length;
                }
                catch (Exception ex)
                {
                    result.Errors.Add($"Missing content for file {entry.FilePath}: {ex.Message}");
                    missingContent++;
                }
            }
            
            // Check for orphaned file entries (entries without corresponding snapshots)
            var orphanedCount = await _databaseService.GetOrphanedFileEntriesCountAsync(cancellationToken);
            if (orphanedCount > 0)
            {
                result.Warnings.Add($"Found {orphanedCount} orphaned file entries");
                orphanedEntries = orphanedCount;
            }
            
            // Set result properties
            result.TotalContentSize = totalContentSize;
            result.CorruptedFiles = corruptedFiles;
            result.OrphanedEntries = orphanedEntries;
            result.MissingContent = missingContent;
            result.IsValid = result.Errors.Count == 0;
            
            _logger.LogInformation("Database integrity check completed. Valid: {IsValid}, Files: {TotalFiles}, Errors: {ErrorCount}", 
                result.IsValid, result.TotalFiles, result.Errors.Count);
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to perform database integrity check");
            result.Errors.Add($"Integrity check failed: {ex.Message}");
            result.IsValid = false;
            return result;
        }
    }
}
