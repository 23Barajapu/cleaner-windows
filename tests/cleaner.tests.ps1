<#
.SYNOPSIS
    Unit Tests for Windows Deep Uninstaller (cleaner.ps1)
#>

$global:testCount = 0
$global:passCount = 0
$global:failCount = 0

function Assert-True([bool]$condition, [string]$testName) {
    $global:testCount++
    if ($condition) {
        $global:passCount++
        Write-Host "  [PASS] $testName" -ForegroundColor Green
    } else {
        $global:failCount++
        Write-Host "  [FAIL] $testName" -ForegroundColor Red
    }
}

function Assert-Equal($actual, $expected, [string]$testName) {
    $global:testCount++
    if ($actual -eq $expected) {
        $global:passCount++
        Write-Host "  [PASS] $testName" -ForegroundColor Green
    } else {
        $global:failCount++
        Write-Host "  [FAIL] $testName (Expected: '$expected', Got: '$actual')" -ForegroundColor Red
    }
}

Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " RUNNING UNIT TESTS FOR CLEANER.PS1" -ForegroundColor White
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host ""

# 1. Source script functions
. "$PSScriptRoot\..\cleaner.ps1"

# Test 1: Get-InstalledApps returns valid list
Write-Host "Suite 1: Scanner Registry & Apps" -ForegroundColor Yellow
$apps = Get-InstalledApps
Assert-True ($apps.Count -gt 0) "Get-InstalledApps should find installed applications on system"
Assert-True ($null -ne $apps[0].DisplayName) "Installed app must have non-null DisplayName"
Assert-True ($apps[0].DisplayName.Trim().Length -gt 0) "Installed app DisplayName must not be empty"

# Test 2: Safety Check on System Folders
Write-Host "`nSuite 2: Safety & Blacklist Guard" -ForegroundColor Yellow
$fakeDangerousApp = [PSCustomObject]@{
    DisplayName     = "Microsoft Windows System"
    Publisher       = "Microsoft Corporation"
    InstallLocation = "C:\Windows"
    UninstallString = "cmd.exe"
}
$residuals = Find-Residuals -App $fakeDangerousApp
Assert-True ($residuals.Folders -notcontains "C:\Windows") "Must NEVER include C:\Windows as residual folder"
Assert-True ($residuals.Folders -notcontains "C:\Program Files") "Must NEVER include C:\Program Files as residual folder"
Assert-True ($residuals.Folders -notcontains "C:\") "Must NEVER include root drive as residual folder"

# Test 3: Path Normalization
Write-Host "`nSuite 3: Path Normalization & Residual Matching" -ForegroundColor Yellow
$testApp = $apps | Where-Object { $_.DisplayName -match '\w+' } | Select-Object -First 1
if ($testApp) {
    $res = Find-Residuals -App $testApp
    $hasTrailingSlash = ($res.Folders | Where-Object { $_ -match '[\\/]$' }).Count -gt 0
    Assert-True (-not $hasTrailingSlash) "Residual folder paths must be normalized without trailing slashes"
}

# Test 4: Deduplication in Get-InstalledApps
Write-Host "`nSuite 4: Deduplication" -ForegroundColor Yellow
$appKeys = $apps | ForEach-Object { "$($_.DisplayName)|$($_.DisplayVersion)" }
$uniqueKeys = $appKeys | Select-Object -Unique
Assert-Equal $appKeys.Count $uniqueKeys.Count "All discovered apps must be unique (no duplicates)"

# Summary
Write-Host ""
Write-Host "============================================================" -ForegroundColor Cyan
Write-Host " TEST SUMMARY: Total: $testCount | Passed: $passCount | Failed: $failCount" -ForegroundColor $(if ($failCount -eq 0) { "Green" } else { "Red" })
Write-Host "============================================================" -ForegroundColor Cyan

if ($failCount -gt 0) {
    Exit 1
} else {
    Exit 0
}
