using System.CommandLine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using BackupTool.Services;
using BackupTool.Services.Interfaces;
using BackupTool.Models;

namespace BackupTool;

/// <summary>
/// Main program class for the backup tool
/// </summary>
public class Program
{
    /// <summary>
    /// Main entry point
    /// </summary>
    /// <param name="args">Command line arguments</param>
    /// <returns>Exit code</returns>
    public static async Task<int> Main(string[] args)
    {
        try
        {
            var host = CreateHostBuilder(args).Build();           
            return await RunApplicationAsync(host, args);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Fatal error: {ex.Message}");
            return 1;
        }
    }

    private static IHostBuilder CreateHostBuilder(string[] args)
    {
        return Host.CreateDefaultBuilder(args)
            .ConfigureServices((context, services) =>
            {
                services.AddBackupToolServices(context.Configuration);
                services.AddSingleton<CommandHandler>();
            })
            .UseSerilog((context, services, configuration) =>
            {
                configuration
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext()
                    .WriteTo.Console()
                    .WriteTo.File(
                        "logs/backup-tool-.log", 
                        rollingInterval: Serilog.RollingInterval.Day,
                        retainedFileCountLimit: 7);
            });
    }

    private static async Task<int> RunApplicationAsync(IHost host, string[] args)
    {
        using var scope = host.Services.CreateScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        var commandHandler = scope.ServiceProvider.GetRequiredService<CommandHandler>();
        
        try
        {
            logger.LogInformation("Starting Backup Tool...");
            return await commandHandler.HandleAsync(args);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Application error");
            return 1;
        }
    }
}

/// <summary>
/// Handles command line operations
/// </summary>
public class CommandHandler
{
    private readonly ILogger<CommandHandler> _logger;
    private readonly IBackupService _backupService;
    private readonly IOptions<BackupToolOptions> _options;

    public CommandHandler(
        ILogger<CommandHandler> logger,
        IBackupService backupService,
        IOptions<BackupToolOptions> options)
    {
        _logger = logger;
        _backupService = backupService;
        _options = options;
    }

    public async Task<int> HandleAsync(string[] args)
    {
        var rootCommand = CreateRootCommand();
        
        // Add all commands
        AddCommandsToRoot(rootCommand);
        
        // Parse and run
        return await rootCommand.InvokeAsync(args);
    }

    private RootCommand CreateRootCommand()
    {
        var rootCommand = new RootCommand("Backup Tool - command line file backup tool with incremental snapshots");
        
        // Global options
        var dbPathOption = new Option<string>(
            "--db-path",
            getDefaultValue: () => _options.Value.DefaultDatabasePath ?? "backup.db",
            "Path to the SQLite database file"
        );

        // Add global option to root command
        rootCommand.AddGlobalOption(dbPathOption);
        
        return rootCommand;
    }

    private void AddCommandsToRoot(RootCommand rootCommand)
    {
        rootCommand.AddCommand(CreateSnapshotCommand());
        rootCommand.AddCommand(CreateListCommand());
        rootCommand.AddCommand(CreateRestoreCommand());
        rootCommand.AddCommand(CreatePruneCommand());
        rootCommand.AddCommand(CreateInfoCommand());
        rootCommand.AddCommand(CreateCheckCommand());
    }

    private Command CreateSnapshotCommand()
    {
        var snapshotCommand = new Command("snapshot", "Take a snapshot of a directory");
        var targetDirectoryOption = new Option<string>(
            "--target-directory",
            "Directory to snapshot"
        ) { IsRequired = true };

        snapshotCommand.AddOption(targetDirectoryOption);
        snapshotCommand.AddOption(GetDbPathOption());

        snapshotCommand.SetHandler(async (targetDirectory, dbPath) =>
        {
            try
            {
                _logger.LogInformation("Creating snapshot for directory: {TargetDirectory}", targetDirectory);
                
                var snapshotId = await _backupService.CreateSnapshotAsync(targetDirectory);
                Console.WriteLine($"Snapshot {snapshotId} created successfully for directory: {targetDirectory}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating snapshot");
                Console.WriteLine($"Error creating snapshot: {ex.Message}");
                Environment.Exit(1);
            }
        }, targetDirectoryOption, GetDbPathOption());

        return snapshotCommand;
    }

    private Command CreateListCommand()
    {
        var listCommand = new Command("list", "List all snapshots");
        listCommand.AddOption(GetDbPathOption());

        listCommand.SetHandler(async (dbPath) =>
        {
            try
            {
                _logger.LogInformation("Listing snapshots");
                
                var snapshots = await _backupService.ListSnapshotsAsync();
                var stats = await _backupService.GetDatabaseStatsAsync();
                
                DisplaySnapshotsList(snapshots, stats);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing snapshots");
                Console.WriteLine($"Error listing snapshots: {ex.Message}");
                Environment.Exit(1);
            }
        }, GetDbPathOption());

        return listCommand;
    }

    private Command CreateRestoreCommand()
    {
        var restoreCommand = new Command("restore", "Restore a snapshot to a directory");
        var snapshotNumberOption = new Option<int>(
            "--snapshot-number",
            "Snapshot number to restore"
        ) { IsRequired = true };

        var outputDirectoryOption = new Option<string>(
            "--output-directory",
            "Directory to restore the snapshot to"
        ) { IsRequired = true };

        restoreCommand.AddOption(snapshotNumberOption);
        restoreCommand.AddOption(outputDirectoryOption);
        restoreCommand.AddOption(GetDbPathOption());

        restoreCommand.SetHandler(async (snapshotNumber, outputDirectory, dbPath) =>
        {
            try
            {
                _logger.LogInformation("Restoring snapshot {SnapshotId} to {OutputDirectory}", snapshotNumber, outputDirectory);
                
                await _backupService.RestoreSnapshotAsync(snapshotNumber, outputDirectory);
                Console.WriteLine($"Snapshot {snapshotNumber} restored successfully to: {outputDirectory}");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error restoring snapshot");
                Console.WriteLine($"Error restoring snapshot: {ex.Message}");
                Environment.Exit(1);
            }
        }, snapshotNumberOption, outputDirectoryOption, GetDbPathOption());

        return restoreCommand;
    }

    private Command CreatePruneCommand()
    {
        var pruneCommand = new Command("prune", "Remove a snapshot and clean up unreferenced data");
        var pruneSnapshotOption = new Option<int>(
            "--snapshot",
            "Snapshot number to prune"
        ) { IsRequired = true };

        pruneCommand.AddOption(pruneSnapshotOption);
        pruneCommand.AddOption(GetDbPathOption());

        pruneCommand.SetHandler(async (snapshotNumber, dbPath) =>
        {
            try
            {
                _logger.LogInformation("Pruning snapshot {SnapshotId}", snapshotNumber);
                
                await _backupService.PruneSnapshotAsync(snapshotNumber);
                Console.WriteLine($"Snapshot {snapshotNumber} pruned successfully");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error pruning snapshot");
                Console.WriteLine($"Error pruning snapshot: {ex.Message}");
                Environment.Exit(1);
            }
        }, pruneSnapshotOption, GetDbPathOption());

        return pruneCommand;
    }

    private Command CreateInfoCommand()
    {
        var infoCommand = new Command("info", "Show detailed information about a snapshot");
        var infoSnapshotOption = new Option<int>(
            "--snapshot-number",
            "Snapshot number to show info for"
        ) { IsRequired = true };

        infoCommand.AddOption(infoSnapshotOption);
        infoCommand.AddOption(GetDbPathOption());

        infoCommand.SetHandler(async (snapshotNumber, dbPath) =>
        {
            try
            {
                _logger.LogInformation("Getting info for snapshot {SnapshotId}", snapshotNumber);
                
                var snapshot = await _backupService.GetSnapshotAsync(snapshotNumber);
                if (snapshot == null)
                {
                    Console.WriteLine($"Snapshot {snapshotNumber} not found");
                    return;
                }
                
                DisplaySnapshotInfo(snapshot);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting snapshot info");
                Console.WriteLine($"Error getting snapshot info: {ex.Message}");
                Environment.Exit(1);
            }
        }, infoSnapshotOption, GetDbPathOption());

        return infoCommand;
    }

    private Command CreateCheckCommand()
    {
        var checkCommand = new Command("check", "Check database for corrupted file content");
        checkCommand.AddOption(GetDbPathOption());

        checkCommand.SetHandler(async (dbPath) =>
        {
            try
            {
                _logger.LogInformation("Checking database for corrupted file content");
                
                var checkResult = await _backupService.CheckDatabaseIntegrityAsync();
                
                DisplayDatabaseIntegrityResults(checkResult);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking database integrity");
                Console.WriteLine($"Error checking database integrity: {ex.Message}");
                Environment.Exit(1);
            }
        }, GetDbPathOption());

        return checkCommand;
    }

    private Option<string> GetDbPathOption()
    {
        return new Option<string>(
            "--db-path",
            getDefaultValue: () => _options.Value.DefaultDatabasePath ?? "backup.db",
            "Path to the SQLite database file"
        );
    }

    private void DisplaySnapshotsList(List<SnapshotInfo> snapshots, Dictionary<string, object> stats)
    {
        Console.WriteLine("SNAPSHOT  TIMESTAMP            FILES  SIZE        DISTINCT_SIZE");
        Console.WriteLine("--------- -------------------- ------ ----------- -------------");
        
        foreach (var snapshot in snapshots)
        {
            Console.WriteLine($"{snapshot.Id,-9} {snapshot.CreatedAt:yyyy-MM-dd HH:mm:ss,-8} {snapshot.FileCount,-6} {FormatBytes(snapshot.TotalSize),-12} {FormatBytes(snapshot.DistinctSize),-13}");
        }
        
        var totalSize = snapshots.Sum(s => s.TotalSize);
        var totalDistinctSize = snapshots.Sum(s => s.DistinctSize);
        var totalFiles = snapshots.Sum(s => s.FileCount);
        
        Console.WriteLine($"total                           {totalFiles,-6} {FormatBytes(totalSize),-12} {FormatBytes(totalDistinctSize),-13}");
        
        Console.WriteLine($"\nDatabase size: {FormatBytes((long)stats["DatabaseSizeBytes"])}");
        Console.WriteLine($"Total content size: {FormatBytes((long)stats["TotalContentSizeBytes"])}");
    }

    private void DisplaySnapshotInfo(Snapshot snapshot)
    {
        Console.WriteLine($"Snapshot {snapshot.Id}");
        Console.WriteLine($"Created: {snapshot.CreatedAt:yyyy-MM-dd HH:mm:ss UTC}");
        Console.WriteLine($"Target Directory: {snapshot.TargetDirectory}");
        Console.WriteLine($"Files: {snapshot.FileCount}");
        Console.WriteLine($"Total Size: {FormatBytes(snapshot.TotalSize)}");
        Console.WriteLine();
        
        if (snapshot.Files.Any())
        {
            Console.WriteLine("Files:");
            foreach (var file in snapshot.Files.OrderBy(f => f.FilePath))
            {
                Console.WriteLine($"  {file.FilePath} ({FormatBytes(file.FileSize)})");
            }
        }
    }

    private void DisplayDatabaseIntegrityResults(DatabaseIntegrityResult checkResult)
    {
        Console.WriteLine("Database Integrity Check Results:");
        Console.WriteLine("================================");
        
        if (checkResult.IsValid)
        {
            Console.WriteLine("✅ Database integrity check passed");
            Console.WriteLine($"   Total files checked: {checkResult.TotalFiles}");
            Console.WriteLine($"   Total content size: {FormatBytes(checkResult.TotalContentSize)}");
        }
        else
        {
            Console.WriteLine("❌ Database integrity check failed");
            Console.WriteLine($"   Errors found: {checkResult.Errors.Count}");
            foreach (var error in checkResult.Errors)
            {
                Console.WriteLine($"   - {error}");
            }
        }
        
        if (checkResult.Warnings.Any())
        {
            Console.WriteLine($"\n⚠️  Warnings: {checkResult.Warnings.Count}");
            foreach (var warning in checkResult.Warnings)
            {
                Console.WriteLine($"   - {warning}");
            }
        }
    }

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
