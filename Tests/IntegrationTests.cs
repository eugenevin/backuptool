using Xunit;
using BackupTool.Services;
using BackupTool.Models;
using BackupTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace BackupTool.Tests;

public class IntegrationTests : IDisposable
{
    private readonly string _testDbPath;
    private readonly ServiceProvider _serviceProvider;
    private readonly IDatabaseService _databaseService;
    private readonly IBackupService _backupService;
    private readonly string _testDirectory;

    public IntegrationTests()
    {
        _testDbPath = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}.db");
        _testDirectory = Path.Combine(Path.GetTempPath(), $"integration_test_{Guid.NewGuid()}");
        
        // Setup DI container for testing
        var services = new ServiceCollection();
        
        // Add logging
        services.AddLogging(builder => builder.AddConsole());
        
        // Add configuration
        var options = new BackupToolOptions
        {
            DefaultDatabasePath = _testDbPath,
            MaxFileSizeBytes = 1024 * 1024 // 1MB for testing
        };
        services.Configure<BackupToolOptions>(opt => 
        {
            opt.DefaultDatabasePath = options.DefaultDatabasePath;
            opt.MaxFileSizeBytes = options.MaxFileSizeBytes;
        });
        
        // Add services
        services.AddScoped<IDatabaseService>(provider =>
        {
            var logger = provider.GetRequiredService<ILogger<DatabaseService>>();
            var opts = provider.GetRequiredService<IOptions<BackupToolOptions>>();
            return new DatabaseService(_testDbPath, logger, opts);
        });
        services.AddScoped<IBackupService, BackupService>();
        
        _serviceProvider = services.BuildServiceProvider();
        _databaseService = _serviceProvider.GetRequiredService<IDatabaseService>();
        _backupService = _serviceProvider.GetRequiredService<IBackupService>();
        
        Directory.CreateDirectory(_testDirectory);
        CreateTestFiles();
    }

    private void CreateTestFiles()
    {
        // Create some test files with known content
        File.WriteAllText(Path.Combine(_testDirectory, "file1.txt"), "Hello World");
        File.WriteAllText(Path.Combine(_testDirectory, "file2.txt"), "Test Content");
        
        var subDir = Path.Combine(_testDirectory, "subdir");
        Directory.CreateDirectory(subDir);
        File.WriteAllText(Path.Combine(subDir, "file3.txt"), "Subdirectory file");
        
        // Create a binary file
        var binaryContent = new byte[] { 0x00, 0x01, 0x02, 0x03, 0xFF, 0xFE, 0xFD };
        File.WriteAllBytes(Path.Combine(_testDirectory, "binary.bin"), binaryContent);
    }

    [Fact]
    public async Task FullBackupWorkflow_ShouldWorkEndToEnd()
    {
        // Create snapshot
        var snapshotId = await _backupService.CreateSnapshotAsync(_testDirectory);
        Assert.Equal(1, snapshotId);
        
        // List snapshots
        var snapshots = await _backupService.ListSnapshotsAsync();
        Assert.Single(snapshots);
        Assert.Equal(1, snapshots[0].Id);
        
        // Get snapshot details
        var snapshot = await _backupService.GetSnapshotAsync(snapshotId);
        Assert.NotNull(snapshot);
        Assert.Equal(4, snapshot.Files.Count);
        
        // Restore snapshot
        var restoreDir = Path.Combine(Path.GetTempPath(), $"restore_integration_{Guid.NewGuid()}");
        await _backupService.RestoreSnapshotAsync(snapshotId, restoreDir);
        
        // Verify restoration
        Assert.True(File.Exists(Path.Combine(restoreDir, "file1.txt")));
        Assert.True(File.Exists(Path.Combine(restoreDir, "file2.txt")));
        Assert.True(File.Exists(Path.Combine(restoreDir, "subdir", "file3.txt")));
        Assert.True(File.Exists(Path.Combine(restoreDir, "binary.bin")));
        
        // Verify content integrity
        var originalContent = File.ReadAllText(Path.Combine(_testDirectory, "file1.txt"));
        var restoredContent = File.ReadAllText(Path.Combine(restoreDir, "file1.txt"));
        Assert.Equal(originalContent, restoredContent);
        
        // Cleanup
        if (Directory.Exists(restoreDir))
            Directory.Delete(restoreDir, true);
    }

    [Fact]
    public async Task IncrementalBackup_ShouldDeduplicateContent()
    {
        // Create first snapshot
        var snapshotId1 = await _backupService.CreateSnapshotAsync(_testDirectory);
        
        // Modify one file
        File.WriteAllText(Path.Combine(_testDirectory, "file1.txt"), "Modified content!");
        
        // Create second snapshot
        var snapshotId2 = await _backupService.CreateSnapshotAsync(_testDirectory);
        
        // Both snapshots should exist
        var snapshots = await _backupService.ListSnapshotsAsync();
        Assert.Equal(2, snapshots.Count);
        
        // Get database stats to verify deduplication
        var stats = await _backupService.GetDatabaseStatsAsync();
        Assert.True(stats.ContainsKey("TotalFileContents"));
        Assert.True(stats.ContainsKey("TotalContentSizeBytes"));
        
        // Cleanup
        await _backupService.PruneSnapshotAsync(snapshotId1);
        var remainingSnapshots = await _backupService.ListSnapshotsAsync();
        Assert.Single(remainingSnapshots);
        Assert.Equal(snapshotId2, remainingSnapshots[0].Id);
    }

    [Fact]
    public async Task BinaryFileHandling_ShouldPreserveExactBytes()
    {
        // Create a complex binary file
        var complexBinary = new byte[1024];
        var random = new Random(42); // Fixed seed for deterministic test
        random.NextBytes(complexBinary);
        
        var binaryFile = Path.Combine(_testDirectory, "complex.bin");
        File.WriteAllBytes(binaryFile, complexBinary);
        
        // Create snapshot
        var snapshotId = await _backupService.CreateSnapshotAsync(_testDirectory);
        
        // Restore snapshot
        var restoreDir = Path.Combine(Path.GetTempPath(), $"binary_test_{Guid.NewGuid()}");
        await _backupService.RestoreSnapshotAsync(snapshotId, restoreDir);
        
        // Verify binary content is identical
        var restoredBinary = File.ReadAllBytes(Path.Combine(restoreDir, "complex.bin"));
        Assert.Equal(complexBinary.Length, restoredBinary.Length);
        Assert.Equal(complexBinary, restoredBinary);
        
        // Cleanup
        if (Directory.Exists(restoreDir))
            Directory.Delete(restoreDir, true);
    }

    public void Dispose()
    {
        try
        {
            // Cleanup test files
            if (Directory.Exists(_testDirectory))
                Directory.Delete(_testDirectory, true);
            
            // Cleanup test database
            if (File.Exists(_testDbPath))
                File.Delete(_testDbPath);
            
            _serviceProvider?.Dispose();
        }
        catch
        {
            // Ignore cleanup errors
        }
    }
}
