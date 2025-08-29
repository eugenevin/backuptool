namespace BackupTool.Models;

/// <summary>
/// Performance tuning options
/// </summary>
public class PerformanceOptions
{
    /// <summary>
    /// Maximum concurrent operations
    /// </summary>
    public int MaxConcurrentOperations { get; set; } = 4;
    
    /// <summary>
    /// Buffer size for file operations in bytes
    /// </summary>
    public int BufferSizeBytes { get; set; } = 8192;
    
    /// <summary>
    /// Whether to use memory mapping for large files
    /// </summary>
    public bool UseMemoryMapping { get; set; } = false;
}
