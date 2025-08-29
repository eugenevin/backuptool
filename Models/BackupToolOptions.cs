namespace BackupTool.Models;

/// <summary>
/// Configuration options for the backup tool
/// </summary>
public class BackupToolOptions
{
    public const string SectionName = "BackupTool";
    
    /// <summary>
    /// Default database path
    /// </summary>
    public string DefaultDatabasePath { get; set; } = "backup.db";
    
    /// <summary>
    /// Maximum file size in bytes (1GB default)
    /// </summary>
    public long MaxFileSizeBytes { get; set; } = 1073741824;
    
    /// <summary>
    /// Hash algorithm to use for file content
    /// </summary>
    public string HashAlgorithm { get; set; } = "SHA256";
    
    /// <summary>
    /// Whether compression is enabled
    /// </summary>
    public bool CompressionEnabled { get; set; } = false;
    
    /// <summary>
    /// Whether encryption is enabled
    /// </summary>
    public bool EncryptionEnabled { get; set; } = false;
    
    /// <summary>
    /// Retention policy settings
    /// </summary>
    public RetentionPolicyOptions RetentionPolicy { get; set; } = new();
    
    /// <summary>
    /// Performance tuning options
    /// </summary>
    public PerformanceOptions Performance { get; set; } = new();
}
