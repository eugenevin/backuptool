using System.ComponentModel.DataAnnotations;

namespace BackupTool.Models;

/// <summary>
/// Represents a backup snapshot
/// </summary>
public class Snapshot
{
    /// <summary>
    /// Unique identifier for the snapshot
    /// </summary>
    public int Id { get; set; }
    
    /// <summary>
    /// When the snapshot was created
    /// </summary>
    public DateTime CreatedAt { get; set; }
    
    /// <summary>
    /// Target directory that was backed up
    /// </summary>
    [Required]
    [StringLength(2000)]
    public string TargetDirectory { get; set; } = string.Empty;
    
    /// <summary>
    /// Files included in this snapshot
    /// </summary>
    public List<FileEntry> Files { get; set; } = new();
    
    /// <summary>
    /// Total size of all files in this snapshot
    /// </summary>
    public long TotalSize => Files.Sum(f => f.FileSize);
    
    /// <summary>
    /// Number of files in this snapshot
    /// </summary>
    public int FileCount => Files.Count;
}
