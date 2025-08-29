namespace BackupTool.Models;

/// <summary>
/// Information about a snapshot for display purposes
/// </summary>
public class SnapshotInfo
{
    /// <summary>
    /// Snapshot ID
    /// </summary>
    public int Id { get; set; }
    
    /// <summary>
    /// When the snapshot was created
    /// </summary>
    public DateTime CreatedAt { get; set; }
    
    /// <summary>
    /// Target directory that was backed up
    /// </summary>
    public string TargetDirectory { get; set; } = string.Empty;
    
    /// <summary>
    /// Total size of all files in the snapshot
    /// </summary>
    public long TotalSize { get; set; }
    
    /// <summary>
    /// Size of unique file content for this snapshot
    /// </summary>
    public long DistinctSize { get; set; }
    
    /// <summary>
    /// Number of files in the snapshot
    /// </summary>
    public int FileCount { get; set; }
    
    /// <summary>
    /// Formatted total size string
    /// </summary>
    public string FormattedTotalSize => FormatBytes(TotalSize);
    
    /// <summary>
    /// Formatted distinct size string
    /// </summary>
    public string FormattedDistinctSize => FormatBytes(DistinctSize);
    
    private static string FormatBytes(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len = len / 1024;
        }
        
        return $"{len:0.##} {sizes[order]}";
    }
}
