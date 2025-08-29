namespace BackupTool.Models;

/// <summary>
/// Retention policy configuration
/// </summary>
public class RetentionPolicyOptions
{
    /// <summary>
    /// Maximum number of snapshots to keep
    /// </summary>
    public int MaxSnapshots { get; set; } = 100;
    
    /// <summary>
    /// Maximum age of snapshots in days
    /// </summary>
    public int MaxAgeDays { get; set; } = 365;
    
    /// <summary>
    /// Whether automatic pruning is enabled
    /// </summary>
    public bool AutoPruneEnabled { get; set; } = false;
}
