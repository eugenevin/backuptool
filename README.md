# Backup Tool - .NET 8 Backup Solution

A command-line file backup tool built with .NET 8 that creates incremental snapshots of directories, stores them in a SQLite database, and supports restoration and pruning operations with full async/await support.

## 🚀 Features

- **Built with .NET 8**: Uses the latest .NET 8 features and patterns
- **Incremental Snapshots**: Only stores unique file content using SHA-256 hashing
- **Storage**: Deduplicates file content across snapshots with reference counting
- **Complete Restoration**: Restores exact directory state from any snapshot
- **Safe Pruning**: Removes old snapshots without affecting remaining ones
- **Binary File Support**: Handles arbitrary binary content with bit-for-bit accuracy
- **Cross-Platform**: Works on Windows, macOS, and Linux
- **Testing/Logging**: Comprehensive test coverage, logging, and error handling
- **Dependency Injection**: DI container support with Microsoft.Extensions.DependencyInjection
- **Configuration Management**: JSON-based configuration with environment variable support
- **Structured Logging**: Serilog integration with console and file sinks
- **Health Checks**: Health monitoring for database connectivity
- **Async/Await**: Async support throughout the application
- **Cancellation Support**: Cancellation token support for long-running operations

## 🎯 Stretch Goals Implemented

The backup tool includes several advanced features beyond the core requirements:

- **Enhanced Disk Usage Metrics**: The `list` command shows both total size and distinct content size
- **Database Integrity Checking**: The `check` command scans for corrupted content, hash mismatches, and orphaned entries

## 🛠️ Requirements

- **.NET 8.0 SDK** or Runtime
- **Windows, macOS, or Linux**
- **SQLite** (included via NuGet package)

**For Demo and Build Script (Windows):**
- **PowerShell 5.1+** or **PowerShell Core 6.0+**
- **Write permissions** to current directory (for demo file creation)

## 📦 Installation

### Prerequisites

1. Install [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
2. Verify installation: `dotnet --version`

### Build and Run

```bash
# Clone or download the project
cd BackupTool

# Restore dependencies
dotnet restore

# Build the project
dotnet build

# Run tests to verify everything works
dotnet test

# Run the application
dotnet run -- --help
```

**Alternative: Use the PowerShell Build Script (Windows)**

```powershell
# Run the full setup and demo
.\build.ps1 all

# Or step by step
.\build.ps1 build
.\build.ps1 test
.\build.ps1 demo
```

## 🚀 Quick Start

### 1. Basic Usage

```bash
# Take a snapshot of a directory
dotnet run -- snapshot --target-directory=~/my_important_files

# List all snapshots
dotnet run -- list

# Restore a snapshot
dotnet run -- restore --snapshot-number=1 --output-directory=./restored_files

# Remove an old snapshot
dotnet run -- prune --snapshot=1

# Get detailed info about a snapshot
dotnet run -- info --snapshot-number=1
```

### 2. Demo and Testing

The project includes a comprehensive PowerShell build script that makes it easy to test all functionality:

```powershell
# Run the full demo (build, test, and demonstrate)
.\build.ps1 demo

# Or run individual steps
.\build.ps1 build    # Build the project
.\build.ps1 test     # Run all tests
.\build.ps1 clean    # Clean previous builds
.\build.ps1 all      # Full build, test, and demo
```

The demo will:
1. Create sample files and directories
2. Take snapshots with incremental storage
3. Demonstrate file deduplication
4. Show restoration functionality
5. Test pruning operations
6. Verify bit-for-bit file integrity

### 3. Configuration

The tool automatically loads configuration from:
- `appsettings.json` (default settings)
- `appsettings.Development.json` (development overrides)
- Environment variables
- Command line arguments

Key configuration options:
```json
{
  "BackupTool": {
    "DefaultDatabasePath": "backup.db",
    "MaxFileSizeBytes": 1073741824,
    "HashAlgorithm": "SHA256",
    "CompressionEnabled": false,
    "EncryptionEnabled": false,
    "RetentionPolicy": {
      "MaxSnapshots": 100,
      "MaxAgeDays": 365,
      "AutoPruneEnabled": false
    },
    "Performance": {
      "MaxConcurrentOperations": 4,
      "BufferSizeBytes": 8192,
      "UseMemoryMapping": false
    }
  }
}
```

## 📋 Commands

### Snapshot Command

Creates a snapshot of all files in the specified directory.

```bash
dotnet run -- snapshot --target-directory=<directory_path>
```

**Options:**
- `--target-directory`: Directory to snapshot (required)
- `--db-path`: Path to SQLite database file (optional, defaults to configured value)

**Features:**
- Automatic file deduplication
- Progress logging
- Cancellation support
- File size validation
- Error handling for individual files

### List Command

Lists all snapshots with detailed information including disk usage metrics.

```bash
dotnet run -- list [--db-path=<database_path>]
```

**Output Format:**
```
SNAPSHOT  TIMESTAMP            FILES  SIZE        DISTINCT_SIZE
--------- -------------------- ------ ----------- -------------
1         2024-01-15 14:35:22     4  1.25 KB     512 B
2         2024-01-16 09:10:45     5  2.5 KB      1.25 KB
3         2024-01-17 16:22:10     6  3.75 KB     1.5 KB
total                             15  7.5 KB      3.25 KB

Database size: 8.5 KB
Total content size: 3.25 KB
```

**Columns:**
- `SNAPSHOT`: Sequential snapshot number
- `TIMESTAMP`: When the snapshot was created
- `FILES`: Number of files in the snapshot
- `SIZE`: Total size of files in the snapshot (formatted)
- `DISTINCT_SIZE`: Size of unique file content for this snapshot (formatted)

### Restore Command

Restores a complete directory state from a specific snapshot.

```bash
dotnet run -- restore --snapshot-number=<id> --output-directory=<path>
```

**Options:**
- `--snapshot-number`: ID of the snapshot to restore (required)
- `--output-directory`: Directory to restore the snapshot to (required)
- `--db-path`: Path to SQLite database file (optional)

**Features:**
- Progress logging
- Cancellation support
- Automatic directory creation
- Error handling for individual files
- Overwrites existing directories

### Prune Command

Removes a snapshot and cleans up unreferenced file content.

```bash
dotnet run -- prune --snapshot=<id> [--db-path=<database_path>]
```

**Options:**
- `--snapshot`: ID of the snapshot to prune (required)
- `--db-path`: Path to SQLite database file (optional)

**Features:**
- Safe deletion with reference counting
- Automatic cleanup of unreferenced content
- Transaction safety
- Detailed logging

### Info Command

Shows detailed information about a specific snapshot.

```bash
dotnet run -- info --snapshot-number=<id> [--db-path=<database_path>]
```

**Options:**
- `--snapshot-number`: ID of the snapshot to show info for (required)
- `--db-path`: Path to SQLite database file (optional)

**Output:**
```
Snapshot 1
Created: 2024-01-15 14:35:22 UTC
Target Directory: /path/to/directory
Files: 4
Total Size: 1.25 KB

Files:
  file1.txt (256 B)
  file2.txt (512 B)
  subdir/file3.txt (256 B)
  binary.bin (256 B)
```

### Check Command

Scans the database for corrupted file content and integrity issues.

```bash
dotnet run -- check [--db-path=<database_path>]
```

**Options:**
- `--db-path`: Path to SQLite database file (optional)

**Features:**
- Content hash verification
- File size validation
- Orphaned entry detection
- Comprehensive integrity reporting

**Output:**
```
Database Integrity Check Results:
================================
✅ Database integrity check passed
   Total files checked: 5
   Total content size: 105 B
```

**What it checks:**
- **Hash Integrity**: Verifies SHA-256 hashes match stored content
- **Size Validation**: Ensures file sizes match stored metadata
- **Content Existence**: Confirms all referenced content is available
- **Orphaned Entries**: Detects file entries without corresponding snapshots
- **Database Consistency**: Validates referential integrity

### Database Schema

The SQLite database uses a normalized design:

- **`snapshots`**: Snapshot metadata (ID, timestamp, target directory)
- **`file_contents`**: Unique file content with SHA-256 hashes and reference counting
- **`file_entries`**: Links files to snapshots with metadata
- **Indexes**: Optimized for common query patterns
- **Foreign Keys**: Referential integrity with cascade deletes

### Performance Features

- **WAL Mode**: Write-Ahead Logging for better concurrency
- **Indexed Queries**: Optimized database queries
- **Reference Counting**: Efficient content deduplication
- **Async I/O**: Non-blocking file operations
- **Cancellation Support**: Responsive long-running operations

## 🧪 Testing

### Test Coverage

The project includes comprehensive testing:

- **Unit Tests**: Individual service testing
- **Integration Tests**: End-to-end workflow testing
- **Mock Testing**: Dependency isolation with Moq
- **Test Utilities**: Helper classes and test data

### Running Tests

```bash
# Run all tests
dotnet test

# Run tests with verbose output
dotnet test --verbosity normal

# Run specific test class
dotnet test --filter "FullyQualifiedName~BackupServiceTests"

# Run tests with coverage
dotnet test --collect:"XPlat Code Coverage"

# Run tests in parallel
dotnet test --maxcpucount:4
```

### Test Structure

```
Tests/
├── BackupServiceTests.cs      # Core backup operations
├── DatabaseServiceTests.cs    # Database operations
└── IntegrationTests.cs        # End-to-end workflows
```

### Interactive Demo

The project includes a comprehensive demo that showcases all functionality:

```powershell
# Run the complete demo
.\build.ps1 demo
```

**Demo Features:**
- **Sample Data Creation**: Automatically generates test files and directories
- **Incremental Backup**: Shows how multiple snapshots share common content
- **File Deduplication**: Demonstrates storage efficiency with duplicate content
- **Restoration**: Verifies bit-for-bit file integrity
- **Pruning**: Shows safe snapshot removal without data loss
- **Binary File Support**: Tests handling of various file types

**Demo Output:**
- Creates `demo_files/` directory with sample content
- Generates `demo_backup.db` database
- Creates restored snapshots for comparison
- Shows detailed metrics and storage information

### Build Script

The project includes a comprehensive PowerShell build script (`build.ps1`) that automates common development tasks:

- **`build.ps1 clean`**: Removes build artifacts and temporary files
- **`build.ps1 restore`**: Restores NuGet dependencies
- **`build.ps1 build`**: Builds the project in Release configuration
- **`build.ps1 test`**: Runs all tests with proper setup
- **`build.ps1 demo`**: Creates sample files and demonstrates all functionality
- **`build.ps1 all`**: Complete workflow from clean build to demo
- **`build.ps1 help`**: Shows usage information and examples

The build script ensures consistent testing and demonstration of the backup tool's capabilities.

## 🐛 Troubleshooting

### Common Issues

1. **"Directory not found"**: Ensure the target directory exists and is accessible
2. **"Snapshot not found"**: Verify the snapshot ID exists using the `list` command
3. **Permission errors**: Check file/directory permissions
4. **Database corruption**: Delete the `.db` file to start fresh
5. **Large file errors**: Check `MaxFileSizeBytes` configuration

### Debug Mode

For detailed error information, check the log files:

```bash
# Logs are written to logs/backup-tool-YYYY-MM-DD.log
# Console output shows basic information
# File logs contain detailed debug information
```

### Health Checks

Monitor system health:

```bash
# Database connectivity is automatically monitored
# Health check results are logged
# Failed operations are logged with full details
```

### Demo Troubleshooting

If you encounter issues with the demo:

1. **PowerShell Execution Policy**: Ensure PowerShell can run scripts:
   ```powershell
   Set-ExecutionPolicy -ExecutionPolicy RemoteSigned -Scope CurrentUser
   ```

2. **Demo Database Issues**: The demo creates temporary files. If it fails:
   ```powershell
   # Clean up and try again
   .\build.ps1 clean
   .\build.ps1 demo
   ```

3. **File Permission Issues**: Ensure you have write access to the current directory

4. **Demo File Conflicts**: If `demo_files/` already exists:
   ```powershell
   # Remove existing demo files
   Remove-Item -Recurse -Force demo_files
   .\build.ps1 demo
   ```