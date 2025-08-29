# Backup Tool PowerShell Build Script
# This script builds, tests, and demonstrates the backup tool

param(
    [string]$Command = "all",
    [switch]$Clean,
    [switch]$Verbose
)

$ErrorActionPreference = "Stop"

Write-Host "=== Backup Tool PowerShell Build Script ===" -ForegroundColor Green
Write-Host ""

# Check if .NET is installed
try {
    $dotnetVersion = dotnet --version
    Write-Host "[INFO] Found .NET version: $dotnetVersion" -ForegroundColor Cyan
} catch {
    Write-Host "[ERROR] .NET 8.0 SDK is not installed or not in PATH" -ForegroundColor Red
    Write-Host "Please install .NET 8.0 SDK from: https://dotnet.microsoft.com/download" -ForegroundColor Yellow
    exit 1
}

# Function to clean previous builds
function Clean-Build {
    Write-Host "[INFO] Cleaning previous builds..." -ForegroundColor Yellow
    dotnet clean
    if (Test-Path "bin") { Remove-Item -Recurse -Force "bin" }
    if (Test-Path "obj") { Remove-Item -Recurse -Force "obj" }
    Write-Host "[INFO] Clean completed" -ForegroundColor Green
}

# Function to restore dependencies
function Restore-Dependencies {
    Write-Host "[INFO] Restoring NuGet dependencies..." -ForegroundColor Yellow
    dotnet restore
    Write-Host "[INFO] Dependencies restored" -ForegroundColor Green
}

# Function to build the project
function Build-Project {
    Write-Host "[INFO] Building project..." -ForegroundColor Yellow
    $buildArgs = @("build", "--configuration", "Release")
    if ($Verbose) { $buildArgs += "--verbosity", "detailed" }
    
    dotnet $buildArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] Build failed" -ForegroundColor Red
        exit 1
    }
    Write-Host "[INFO] Build completed successfully" -ForegroundColor Green
}

# Function to run tests
function Run-Tests {
    Write-Host "[INFO] Running tests..." -ForegroundColor Yellow
    $testArgs = @("test", "--configuration", "Release", "--no-build")
    if ($Verbose) { $testArgs += "--verbosity", "normal" }
    
    dotnet $testArgs
    if ($LASTEXITCODE -ne 0) {
        Write-Host "[ERROR] Tests failed" -ForegroundColor Red
        exit 1
    }
    Write-Host "[INFO] All tests passed!" -ForegroundColor Green
}

# Function to create demo
function Create-Demo {
    Write-Host "[INFO] Creating demo directory structure..." -ForegroundColor Yellow
    
    if (Test-Path "demo_files") { Remove-Item -Recurse -Force "demo_files" }
    New-Item -ItemType Directory -Name "demo_files" | Out-Null
    
    # Create some sample files
    "Hello, this is a sample text file!" | Out-File -FilePath "demo_files\sample.txt" -Encoding UTF8
    "This is another file with different content." | Out-File -FilePath "demo_files\another.txt" -Encoding UTF8
    
    # Create a subdirectory
    New-Item -ItemType Directory -Name "demo_files\subdir" | Out-Null
    "File in subdirectory" | Out-File -FilePath "demo_files\subdir\subfile.txt" -Encoding UTF8
    
    # Create a binary file
    [byte[]]$binaryContent = @(0x00, 0x01, 0x02, 0x03, 0xFF, 0xFE, 0xFD)
    [System.IO.File]::WriteAllBytes("demo_files\binary.bin", $binaryContent)
    
    Write-Host "[INFO] Demo directory created: demo_files" -ForegroundColor Green
    
    # Run demo
    Write-Host "[INFO] Running backup tool demo..." -ForegroundColor Yellow
    
    $DEMO_DIR = "demo_files"
    $DB_FILE = "demo_backup.db"
    
    # Remove previous demo database
    if (Test-Path $DB_FILE) { Remove-Item $DB_FILE }
    
    Write-Host ""
    Write-Host "=== Demo: Creating Snapshot ===" -ForegroundColor Cyan
    dotnet run -- --db-path $DB_FILE snapshot --target-directory $DEMO_DIR
    
    Write-Host ""
    Write-Host "=== Demo: Listing Snapshots ===" -ForegroundColor Cyan
    dotnet run -- --db-path $DB_FILE list
    
    Write-Host ""
    Write-Host "=== Demo: Modifying Files and Creating Second Snapshot ===" -ForegroundColor Cyan
    "Modified content!" | Out-File -FilePath "$DEMO_DIR\sample.txt" -Encoding UTF8
    "New file!" | Out-File -FilePath "$DEMO_DIR\newfile.txt" -Encoding UTF8
    dotnet run -- --db-path $DB_FILE snapshot --target-directory $DEMO_DIR
    
    Write-Host ""
    Write-Host "=== Demo: Listing Snapshots (showing incremental storage) ===" -ForegroundColor Cyan
    dotnet run -- --db-path $DB_FILE list
    
    Write-Host ""
    Write-Host "=== Demo: Restoring First Snapshot ===" -ForegroundColor Cyan
    dotnet run -- --db-path $DB_FILE restore --snapshot-number 1 --output-directory restored_snapshot1
    
    Write-Host ""
    Write-Host "=== Demo: Restoring Second Snapshot ===" -ForegroundColor Cyan
    dotnet run -- --db-path $DB_FILE restore --snapshot-number 2 --output-directory restored_snapshot2
    
    Write-Host ""
    Write-Host "=== Demo: Comparing Restored Files ===" -ForegroundColor Cyan
    Write-Host "Original sample.txt:"
    Get-Content "$DEMO_DIR\sample.txt"
    Write-Host ""
    Write-Host "Restored snapshot 1 sample.txt:"
    Get-Content "restored_snapshot1\sample.txt"
    Write-Host ""
    Write-Host "Restored snapshot 2 sample.txt:"
    Get-Content "restored_snapshot2\sample.txt"
    Write-Host ""
    
    Write-Host "=== Demo: Pruning First Snapshot ===" -ForegroundColor Cyan
    dotnet run -- --db-path=$DB_FILE prune --snapshot=1
    
    Write-Host ""
    Write-Host "=== Demo: Final Snapshot List ===" -ForegroundColor Cyan
    dotnet run -- --db-path=$DB_FILE list
    
    Write-Host "[INFO] Demo completed successfully!" -ForegroundColor Green
    Write-Host ""
    Write-Host "Demo files created:" -ForegroundColor Yellow
    Write-Host "  - $DEMO_DIR (original files)" -ForegroundColor White
    Write-Host "  - restored_snapshot1 (first snapshot)" -ForegroundColor White
    Write-Host "  - restored_snapshot2 (second snapshot)" -ForegroundColor White
    Write-Host "  - $DB_FILE (backup database)" -ForegroundColor White
}

# Function to show help
function Show-Help {
    Write-Host "Usage: .\build.ps1 [COMMAND] [OPTIONS]" -ForegroundColor Yellow
    Write-Host ""
    Write-Host "Commands:" -ForegroundColor Cyan
    Write-Host "  clean     - Clean previous builds" -ForegroundColor White
    Write-Host "  restore   - Restore NuGet dependencies" -ForegroundColor White
    Write-Host "  build     - Build the project" -ForegroundColor White
    Write-Host "  test      - Run all tests" -ForegroundColor White
    Write-Host "  demo      - Create demo files and run backup tool demo" -ForegroundColor White
    Write-Host "  all       - Run clean, restore, build, test, and demo" -ForegroundColor White
    Write-Host "  help      - Show this help message" -ForegroundColor White
    Write-Host ""
    Write-Host "Options:" -ForegroundColor Cyan
    Write-Host "  -Clean    - Clean before building" -ForegroundColor White
    Write-Host "  -Verbose  - Verbose output" -ForegroundColor White
    Write-Host ""
    Write-Host "Examples:" -ForegroundColor Yellow
    Write-Host "  .\build.ps1 build     # Build the project" -ForegroundColor White
    Write-Host "  .\build.ps1 test      # Run tests only" -ForegroundColor White
    Write-Host "  .\build.ps1 demo      # Run demo only" -ForegroundColor White
    Write-Host "  .\build.ps1 all       # Full build and demo" -ForegroundColor White
}

# Main script logic
switch ($Command.ToLower()) {
    "clean" { Clean-Build }
    "restore" { Restore-Dependencies }
    "build" { 
        if ($Clean) { Clean-Build }
        Restore-Dependencies
        Build-Project
    }
    "test" { 
        if ($Clean) { Clean-Build }
        Restore-Dependencies
        Build-Project
        Run-Tests
    }
    "demo" { 
        if ($Clean) { Clean-Build }
        Restore-Dependencies
        Build-Project
        Run-Tests
        Create-Demo
    }
    "all" { 
        Clean-Build
        Restore-Dependencies
        Build-Project
        Run-Tests
        Create-Demo
    }
    "help" { Show-Help }
    default { 
        Write-Host "[ERROR] Unknown command: $Command" -ForegroundColor Red
        Show-Help
        exit 1
    }
}

Write-Host ""
Write-Host "Build script completed." -ForegroundColor Green
