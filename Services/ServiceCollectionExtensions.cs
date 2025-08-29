using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using BackupTool.Models;
using BackupTool.Services.HealthChecks;
using BackupTool.Services.Interfaces;

namespace BackupTool.Services;

/// <summary>
/// Extension methods for configuring services
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Adds backup tool services to the service collection
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="configuration">Configuration</param>
    /// <returns>Service collection</returns>
    public static IServiceCollection AddBackupToolServices(this IServiceCollection services, IConfiguration configuration)
    {
        // Configuration
        services.Configure<BackupToolOptions>(
            configuration.GetSection(BackupToolOptions.SectionName));
        
        // Services
        services.AddScoped<IDatabaseService>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<BackupToolOptions>>();
            var logger = provider.GetRequiredService<ILogger<DatabaseService>>();
            var dbPath = options.Value.DefaultDatabasePath ?? "backup.db";
            return new DatabaseService(dbPath, logger, options);
        });
        services.AddScoped<IBackupService, BackupService>();
        
        // Health checks
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "database", "backup" });
        

        
        // Logging is configured in Program.cs
        
        return services;
    }
    
    /// <summary>
    /// Adds backup tool services with custom configuration
    /// </summary>
    /// <param name="services">Service collection</param>
    /// <param name="configureOptions">Action to configure options</param>
    /// <returns>Service collection</returns>
    public static IServiceCollection AddBackupToolServices(this IServiceCollection services, Action<BackupToolOptions> configureOptions)
    {
        services.Configure(configureOptions);
        
        // Services
        services.AddScoped<IDatabaseService>(provider =>
        {
            var options = provider.GetRequiredService<IOptions<BackupToolOptions>>();
            var logger = provider.GetRequiredService<ILogger<DatabaseService>>();
            var dbPath = options.Value.DefaultDatabasePath ?? "backup.db";
            return new DatabaseService(dbPath, logger, options);
        });
        services.AddScoped<IBackupService, BackupService>();
        
        // Health checks
        services.AddHealthChecks()
            .AddCheck<DatabaseHealthCheck>("database", tags: new[] { "database", "backup" });
        
        return services;
    }
}
