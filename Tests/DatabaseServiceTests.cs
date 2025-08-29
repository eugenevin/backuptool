using Xunit;
using BackupTool.Services;
using BackupTool.Models;
using BackupTool.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace BackupTool.Tests;

public class DatabaseServiceTests : IDisposable
{
    private readonly string _testDbPath;
    private readonly ServiceProvider _serviceProvider;
    private readonly IDatabaseService _databaseService;

    public DatabaseServiceTests()
    {
        _testDbPath = Path.Combine(Path.GetTempPath(), $"test_db_{Guid.NewGuid()}.db");
        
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
        
        _serviceProvider = services.BuildServiceProvider();
        _databaseService = _serviceProvider.GetRequiredService<IDatabaseService>();
    }

    [Fact]
    public async Task InitializeDatabase_ShouldCreateAllTables()
    {
        // Act - Database is initialized in constructor
        
        // Assert - Verify tables exist by checking if we can insert data
        var snapshotId = await _databaseService.CreateSnapshotAsync("test_dir");
        Assert.Equal(1, snapshotId);
        
        var testContent = System.Text.Encoding.UTF8.GetBytes("test content");
        var testHash = "a94a8fe5ccb19ba61c4c0873d391e987982fbbd3"; // SHA1 of "test content"
        
        await _databaseService.AddFileEntryAsync("test.txt", testHash, testContent.Length, snapshotId, testContent);
        
        var snapshot = await _databaseService.GetSnapshotAsync(snapshotId);
        Assert.NotNull(snapshot);
        Assert.Single(snapshot.Files);
    }

    [Fact]
    public async Task CreateSnapshot_ShouldReturnSequentialIds()
    {
        var snapshotId1 = await _databaseService.CreateSnapshotAsync("dir1");
        var snapshotId2 = await _databaseService.CreateSnapshotAsync("dir2");
        
        Assert.Equal(1, snapshotId1);
        Assert.Equal(2, snapshotId2);
    }

    [Fact]
    public async Task GetSnapshots_ShouldReturnAllSnapshots()
    {
        await _databaseService.CreateSnapshotAsync("dir1");
        await _databaseService.CreateSnapshotAsync("dir2");
        
        var snapshots = await _databaseService.GetSnapshotsAsync();
        Assert.Equal(2, snapshots.Count);
        Assert.Equal(Path.GetFullPath("dir1"), snapshots[0].TargetDirectory);
        Assert.Equal(Path.GetFullPath("dir2"), snapshots[1].TargetDirectory);
    }

    [Fact]
    public async Task AddFileEntry_ShouldHandleDuplicateContent()
    {
        var snapshotId1 = await _databaseService.CreateSnapshotAsync("dir1");
        var snapshotId2 = await _databaseService.CreateSnapshotAsync("dir2");
        
        var content = System.Text.Encoding.UTF8.GetBytes("same content");
        var hash = "hash123";
        
        await _databaseService.AddFileEntryAsync("file1.txt", hash, content.Length, snapshotId1, content);
        await _databaseService.AddFileEntryAsync("file2.txt", hash, content.Length, snapshotId2, content);
        
        // Both snapshots should have the file
        var snapshot1 = await _databaseService.GetSnapshotAsync(snapshotId1);
        var snapshot2 = await _databaseService.GetSnapshotAsync(snapshotId2);
        
        Assert.NotNull(snapshot1);
        Assert.NotNull(snapshot2);
        Assert.Single(snapshot1.Files);
        Assert.Single(snapshot2.Files);
        Assert.Equal(hash, snapshot1.Files[0].ContentHash);
        Assert.Equal(hash, snapshot2.Files[0].ContentHash);
    }

    public void Dispose()
    {
        try
        {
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
