using Microsoft.Extensions.Diagnostics.HealthChecks;
using BackupTool.Services.Interfaces;

namespace BackupTool.Services.HealthChecks;

/// <summary>
/// Health check for database connectivity and performance
/// </summary>
public class DatabaseHealthCheck : IHealthCheck
{
    private readonly IDatabaseService _databaseService;
    private readonly ILogger<DatabaseHealthCheck> _logger;

    public DatabaseHealthCheck(IDatabaseService databaseService, ILogger<DatabaseHealthCheck> logger)
    {
        _databaseService = databaseService;
        _logger = logger;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogDebug("Performing database health check");
            
            // Check if we can get database stats (basic connectivity test)
            var stats = await _databaseService.GetDatabaseStatsAsync(cancellationToken);
            
            if (stats.ContainsKey("TotalSnapshots"))
            {
                _logger.LogDebug("Database health check completed successfully");
                return HealthCheckResult.Healthy("Database is accessible and responding");
            }
            
            return HealthCheckResult.Degraded("Database is accessible but may have issues");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Database health check failed");
            return HealthCheckResult.Unhealthy("Database health check failed", ex);
        }
    }
}
