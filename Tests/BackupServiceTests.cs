using Xunit;
using BackupTool.Services;
using BackupTool.Models;
using BackupTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Security.Cryptography;

namespace BackupTool.Tests;

public class BackupServiceTests : IDisposable
{
    private readonly string _testDbPath;
    private readonly ServiceProvider _serviceProvider;
    private readonly IBackupService _backupService;
    private readonly string _testDirectory;

    public BackupServiceTests()
    {
        _testDbPath = Path.Combine(Path.GetTempPath(), $"test_backup_{Guid.NewGuid()}.db");
        _testDirectory = Path.Combine(Path.GetTempPath(), $"backup_test_{Guid.NewGuid()}");
        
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
    public async Task CreateSnapshot_ShouldCreateSnapshotWithAllFiles()
    {
        // Act
        var snapshotId = await _backupService.CreateSnapshotAsync(_testDirectory);

        // Assert
        Assert.Equal(1, snapshotId);
        
        var snapshot = await _backupService.GetSnapshotAsync(snapshotId);
        Assert.NotNull(snapshot);
        Assert.Equal(Path.GetFullPath(_testDirectory), snapshot.TargetDirectory);
        Assert.Equal(4, snapshot.Files.Count); // 4 files total
        
        // Verify all files are present
        var filePaths = snapshot.Files.Select(f => f.FilePath).ToList();
        Assert.Contains("file1.txt", filePaths);
        Assert.Contains("file2.txt", filePaths);
        Assert.Contains("subdir/file3.txt", filePaths);
        Assert.Contains("binary.bin", filePaths);
    }

    [Fact]
    public async Task CreateSnapshot_ShouldHandleDuplicateContent()
    {
        // Create first snapshot
        var snapshotId1 = await _backupService.CreateSnapshotAsync(_testDirectory);
        
        // Create second snapshot of the same directory
        var snapshotId2 = await _backupService.CreateSnapshotAsync(_testDirectory);
        
        // Both snapshots should exist
        Assert.Equal(1, snapshotId1);
        Assert.Equal(2, snapshotId2);
        
        var snapshot1 = await _backupService.GetSnapshotAsync(snapshotId1);
        var snapshot2 = await _backupService.GetSnapshotAsync(snapshotId2);
        
        Assert.NotNull(snapshot1);
        Assert.NotNull(snapshot2);
        Assert.Equal(snapshot1.Files.Count, snapshot2.Files.Count);
    }

    [Fact]
    public async Task RestoreSnapshot_ShouldRestoreExactContent()
    {
        // Create snapshot
        var snapshotId = await _backupService.CreateSnapshotAsync(_testDirectory);
        
        // Restore to new directory
        var restoreDir = Path.Combine(Path.GetTempPath(), $"restore_test_{Guid.NewGuid()}");
        await _backupService.RestoreSnapshotAsync(snapshotId, restoreDir);
        
        // Verify files were restored correctly
        Assert.True(File.Exists(Path.Combine(restoreDir, "file1.txt")));
        Assert.True(File.Exists(Path.Combine(restoreDir, "file2.txt")));
        Assert.True(File.Exists(Path.Combine(restoreDir, "subdir", "file3.txt")));
        Assert.True(File.Exists(Path.Combine(restoreDir, "binary.bin")));
        
        // Verify content is identical
        var originalContent = File.ReadAllText(Path.Combine(_testDirectory, "file1.txt"));
        var restoredContent = File.ReadAllText(Path.Combine(restoreDir, "file1.txt"));
        Assert.Equal(originalContent, restoredContent);
        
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
