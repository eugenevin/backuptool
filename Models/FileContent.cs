using System.ComponentModel.DataAnnotations;

namespace BackupTool.Models;

/// <summary>
/// Represents file content stored in the database
/// </summary>
public class FileContent
{
    /// <summary>
    /// Unique identifier for the file content
    /// </summary>
    public int Id { get; set; }
    
    /// <summary>
    /// SHA-256 hash of the content
    /// </summary>
    [Required]
    [StringLength(64)]
    public string ContentHash { get; set; } = string.Empty;
    
    /// <summary>
    /// Raw file content bytes
    /// </summary>
    [Required]
    public byte[] Content { get; set; } = Array.Empty<byte>();
    
    /// <summary>
    /// When the content was first stored
    /// </summary>
    public DateTime CreatedAt { get; set; }
    
    /// <summary>
    /// Number of snapshots referencing this content
    /// </summary>
    [Range(0, int.MaxValue)]
    public int ReferenceCount { get; set; }
}
