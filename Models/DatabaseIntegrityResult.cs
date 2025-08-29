namespace BackupTool.Models;

/// <summary>
/// Result of a database integrity check
/// </summary>
public class DatabaseIntegrityResult
{
    /// <summary>
    /// Whether the database integrity check passed
    /// </summary>
    public bool IsValid { get; set; }

    /// <summary>
    /// Total number of files checked
    /// </summary>
    public int TotalFiles { get; set; }

    /// <summary>
    /// Total size of all file content in bytes
    /// </summary>
    public long TotalContentSize { get; set; }

    /// <summary>
    /// List of errors found during the check
    /// </summary>
    public List<string> Errors { get; set; } = new();

    /// <summary>
    /// List of warnings found during the check
    /// </summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>
    /// Number of corrupted files found
    /// </summary>
    public int CorruptedFiles { get; set; }

    /// <summary>
    /// Number of orphaned file entries found
    /// </summary>
    public int OrphanedEntries { get; set; }

    /// <summary>
    /// Number of missing file content found
    /// </summary>
    public int MissingContent { get; set; }
}
