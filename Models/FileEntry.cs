using System.ComponentModel.DataAnnotations;

namespace BackupTool.Models;

/// <summary>
/// Represents a file entry in a backup snapshot
/// </summary>
public class FileEntry
{
    /// <summary>
    /// Unique identifier for the file entry
    /// </summary>
    public int Id { get; set; }
    
    /// <summary>
    /// Relative file path within the snapshot
    /// </summary>
    [Required]
    [StringLength(2000)]
    public string FilePath { get; set; } = string.Empty;
    
    /// <summary>
    /// SHA-256 hash of the file content
    /// </summary>
    [Required]
    [StringLength(64)]
    public string ContentHash { get; set; } = string.Empty;
    
    /// <summary>
    /// File size in bytes
    /// </summary>
    [Range(0, long.MaxValue)]
    public long FileSize { get; set; }
    
    /// <summary>
    /// When the file entry was created
    /// </summary>
    public DateTime CreatedAt { get; set; }
    
    /// <summary>
    /// ID of the snapshot this file belongs to
    /// </summary>
    public int SnapshotId { get; set; }
}
